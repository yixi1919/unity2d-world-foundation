using System;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Structure;
using RandomMap.Generation.Structure.Generators;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>Owns one active runtime world and its save/view lifecycle.</summary>
    public class RuntimeBootstrap : MonoBehaviour
    {
        [SerializeField] WorldRuntimeConfig configuration;
        [SerializeField] Transform followTarget;
        [SerializeField] bool openOnAwake=true;
        [SerializeField] int testSeed=123456;
        [SerializeField] string worldId="sandbox-default";
        [SerializeField,Range(2,32)] int loadRadius=8;
        [SerializeField,Range(1,16)] int activeRadius=4;
        [SerializeField,Range(1,8)] int maxGenerationsPerFrame=2;
        [SerializeField] bool debugGeneration;
        [SerializeField,Tooltip("Explicitly import legacy seed-only saves once.")] bool migrateLegacySaves;
        [SerializeField,Min(0)] float autosaveSeconds=60;
        public string WorldId=>worldId;
        public bool OpenOnAwake {get=>openOnAwake;set=>openOnAwake=value;}
        public WorldData Data {get;private set;}
        public WorldSettings Settings {get;private set;}
        public GenerationPipeline Pipeline {get;private set;}
        public WorldStreamingSystem Streaming {get;private set;}
        public WorldSeed WorldSeed {get;private set;}
        public bool IsOpen {get;private set;}
        public string LastError {get;private set;}
        public event Action WorldOpened,WorldClosed;
        public event Action<Exception> WorldFailed;
        WorldRecipe recipe;
        WorldSettings previousSettings;
        static RuntimeBootstrap activeWorld;
        float nextSave;
        void Awake(){if(openOnAwake)OpenWorld();}
        public void OpenWorld(WorldRuntimeConfig config,string id,int seed,Transform target=null)
        {
            if(IsOpen)throw new InvalidOperationException("Close the current world first.");
            configuration=config;worldId=id;testSeed=seed;followTarget=target;OpenWorld();
        }
        public void OpenWorld()
        {
            if(IsOpen)throw new InvalidOperationException("World already open.");
            if(activeWorld!=null&&activeWorld!=this)throw new InvalidOperationException("Only one runtime world is supported.");
            if(string.IsNullOrWhiteSpace(worldId))throw new ArgumentException("WorldId must not be empty.");
            activeWorld=this;LastError=null;
            try
            {
                WorldDatabase.ApplyCatalog(WorldContentCatalog.Load());
                Settings=configuration!=null&&configuration.Settings!=null?Instantiate(configuration.Settings):ScriptableObject.CreateInstance<WorldSettings>();
                if(configuration==null||configuration.Settings==null)Settings.SetCenterWorld(true);
                if(Settings.ChunkSizeX<1||Settings.ChunkSizeY<1||Settings.WorldWidthInChunks<1||Settings.WorldHeightInChunks<1||Settings.TileSize<=0)throw new ArgumentException("World dimensions must be positive.");
                if(Settings.CenterWorld&&((Settings.WorldWidthInChunks&1)!=0||(Settings.WorldHeightInChunks&1)!=0))throw new ArgumentException("Centered worlds require even chunk dimensions.");
                previousSettings=WorldSettings.SwapCurrent(Settings);
                recipe=WorldSessionInfo.Resolve(worldId,testSeed,Settings,configuration!=null?configuration.Recipe:new WorldRecipe());recipe.Validate();
                if(configuration!=null){loadRadius=configuration.LoadRadius;activeRadius=configuration.ActiveRadius;maxGenerationsPerFrame=configuration.GenerationsPerFrame;}
                loadRadius=Mathf.Clamp(loadRadius,2,32);activeRadius=Mathf.Clamp(activeRadius,1,loadRadius);maxGenerationsPerFrame=Mathf.Clamp(maxGenerationsPerFrame,1,8);
                ChunkGenerationDebugger.Enabled=debugGeneration;
                ChunkGenerationDebugger.Log=debugGeneration?(Action<string>)(msg=>Debug.Log(msg)):null;
                Data=new WorldData(Settings,(2*loadRadius+1)*(2*loadRadius+1));
                WorldEditStore.Load(Data,testSeed,worldId,migrateLegacySaves);WorldSeed=new WorldSeed(testSeed);
                StructureRegistry.Clear();
                if(configuration==null||configuration.IncludeBuiltinSamples)
                {
                    StructureRegistry.Register(StructurePlacementConfig.SmallCabin,new SmallCabinGenerator());
                    StructureRegistry.Register(StructurePlacementConfig.Ruin,new RuinGenerator());
                    StructureRegistry.Register(StructurePlacementConfig.DungeonEntrance,new DungeonEntranceGenerator());
                }
                if(configuration==null)StructureTemplateLibrary.RegisterSamples();else StructureTemplateLibrary.RegisterConfigured(configuration.Templates);
                var layout=CreateLayout(recipe);Data.Layout=layout;
                if(WorldManifestStore.TryLoad(testSeed,Settings,out var manifest,worldId,migrateLegacySaves))Data.StructureManifest=manifest;
                else Data.StructureManifest=StructureReservePass.Execute(WorldSeed,Settings,layout,WorldGenerationProfile.TerrainNoise(testSeed,recipe));
                Pipeline=new GenerationPipeline(Settings,Data,WorldSeed);ConfigurePipeline(layout,recipe);
                Streaming=new WorldStreamingSystem(Data,Pipeline,loadRadius,activeRadius,maxGenerationsPerFrame);
                var objects=GetComponent<StructureObjectViewManager>()??gameObject.AddComponent<StructureObjectViewManager>();objects.Initialize(Data,worldId);
                var views=GetComponent<ChunkViewManager>();if(views!=null)views.Initialize(Data,views.Atlas);
                IsOpen=true;nextSave=Time.unscaledTime+autosaveSeconds;SaveWorld();WorldOpened?.Invoke();
            }
            catch(Exception ex){LastError=ex.Message;CloseWorld(false);WorldFailed?.Invoke(ex);Debug.LogException(ex,this);}
        }
        protected virtual WorldLayout CreateLayout(WorldRecipe inputs)=>WorldLayoutGenerator.Generate(WorldSeed,Settings,inputs.Layout);
        protected virtual void ConfigurePipeline(WorldLayout layout,WorldRecipe inputs)=>WorldGenerationProfile.Register(Pipeline,Data,WorldSeed,layout,inputs);
        void Update()
        {
            if(!IsOpen)return;
            var target=followTarget!=null?followTarget:RuntimeAnchor.Instance!=null?RuntimeAnchor.Instance.transform:transform;
            Streaming.Update(target.position);Pipeline.GenerateNextBatch(maxGenerationsPerFrame);
            if(autosaveSeconds>0&&Time.unscaledTime>=nextSave){TrySave();nextSave=Time.unscaledTime+autosaveSeconds;}
        }
        public void SaveWorld()
        {
            if(!IsOpen)throw new InvalidOperationException("No open world.");
            WorldManifestStore.Save(testSeed,Settings,Data.StructureManifest,worldId);
            WorldSessionInfo.Save(worldId,testSeed,Settings,recipe,Data.StructureManifest.GenerationVersion);
            WorldEditStore.Save(Data,testSeed,worldId);GetComponent<StructureObjectViewManager>()?.States?.Save();LastError=null;
        }
        void TrySave(){try{SaveWorld();}catch(Exception ex){LastError=ex.Message;Debug.LogException(ex,this);WorldFailed?.Invoke(ex);}}
        public void CloseWorld(bool save=true)
        {
            if(save&&IsOpen)SaveWorld();
            bool wasOpen=IsOpen;IsOpen=false;
            GetComponent<StructureObjectViewManager>()?.Shutdown();GetComponent<ChunkViewManager>()?.Shutdown();
            Streaming=null;Pipeline=null;Data=null;
            if(Settings!=null){if(WorldSettings.CurrentOrNull==Settings)WorldSettings.SwapCurrent(previousSettings);if(Application.isPlaying)Destroy(Settings);else DestroyImmediate(Settings);}
            Settings=null;previousSettings=null;
            if(activeWorld==this){activeWorld=null;StructureRegistry.Clear();StructureTemplateLibrary.RegisterConfigured(null);ChunkGenerationDebugger.Reset();}
            if(wasOpen)WorldClosed?.Invoke();
        }
        void OnApplicationPause(bool paused){if(paused&&IsOpen)TrySave();}
        void OnApplicationQuit(){if(IsOpen)TrySave();}
        void OnDestroy(){if(IsOpen)TrySave();CloseWorld(false);}
    }
}
