using System;
using System.IO;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Structure;
using RandomMap.Generation.Structure.Generators;
using RandomMap.Runtime;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RandomMap.Editor
{
    public static class FoundationReleaseTools
    {
        public const string DemoScene="Assets/Scenes/FoundationDemo.unity";
        [MenuItem("Tools/RandomMap/Release/Create Foundation Demo")]
        public static void CreateDemo()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play Mode first.");
            const string configPath="Assets/Config/FoundationDemo.asset";
            var config=AssetDatabase.LoadAssetAtPath<WorldRuntimeConfig>(configPath);
            if(config==null)
            {
                const string settingsPath="Assets/Config/FoundationWorldSettings.asset",templatesPath="Assets/Config/FoundationTemplates.asset";
                var settings=AssetDatabase.LoadAssetAtPath<WorldSettings>(settingsPath);
                if(settings==null){settings=ScriptableObject.CreateInstance<WorldSettings>();settings.SetCenterWorld(true);AssetDatabase.CreateAsset(settings,settingsPath);}
                var templates=AssetDatabase.LoadAssetAtPath<StructureTemplateSet>(templatesPath);
                if(templates==null){templates=ScriptableObject.CreateInstance<StructureTemplateSet>();templates.Templates=new[]{AssetDatabase.LoadAssetAtPath<StructureTemplate>(HybridStructureSample.Path)};AssetDatabase.CreateAsset(templates,templatesPath);}
                config=ScriptableObject.CreateInstance<WorldRuntimeConfig>();config.Settings=settings;config.Templates=templates;
                config.IncludeBuiltinSamples=false;config.LoadRadius=3;config.ActiveRadius=2;
                AssetDatabase.CreateAsset(config,configPath);
            }
            if(!File.Exists(DemoScene))
            {
                var previous=SceneManager.GetActiveScene();
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,Application.isBatchMode?NewSceneMode.Single:NewSceneMode.Additive);
                var cameraObject=new GameObject("DemoCamera");SceneManager.MoveGameObjectToScene(cameraObject,scene);
                var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=30;camera.transform.position=new Vector3(0,0,-10);camera.backgroundColor=new Color(.08f,.1f,.14f);camera.clearFlags=CameraClearFlags.SolidColor;cameraObject.tag="MainCamera";
                var root=new GameObject("FoundationWorld");SceneManager.MoveGameObjectToScene(root,scene);
                var bootstrap=root.AddComponent<RuntimeBootstrap>();var views=root.AddComponent<ChunkViewManager>();
                var b=new SerializedObject(bootstrap);b.FindProperty("configuration").objectReferenceValue=config;b.FindProperty("followTarget").objectReferenceValue=camera.transform;b.FindProperty("worldId").stringValue="foundation-demo-v1";b.ApplyModifiedPropertiesWithoutUndo();
                // In batch player smoke the harness opens its unique test world explicitly.
                var v=new SerializedObject(views);v.FindProperty("tileAtlasConfig").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TileAtlasConfig>("Assets/Config/TileAtlasConfig.asset");v.ApplyModifiedPropertiesWithoutUndo();
                var demo=root.AddComponent<FoundationDemo>();demo.World=bootstrap;demo.ViewCamera=camera;demo.Configuration=config;
                EditorSceneManager.SaveScene(scene,DemoScene);
                if(!Application.isBatchMode){EditorSceneManager.CloseScene(scene,true);if(previous.IsValid())SceneManager.SetActiveScene(previous);}
            }
            AssetDatabase.SaveAssets();
            var buildScenes=new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if(!buildScenes.Exists(s=>s.path==DemoScene))buildScenes.Add(new EditorBuildSettingsScene(DemoScene,true));
            EditorBuildSettings.scenes=buildScenes.ToArray();
            Debug.Log("[FoundationRelease] Demo ready: "+DemoScene);
        }

        [MenuItem("Tools/RandomMap/Release/Verify Foundation Lifecycle")]
        public static void VerifyLifecycle()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Run outside Play Mode.");
            string id="verification.foundation."+Guid.NewGuid().ToString("N");
            string directory=Path.GetDirectoryName(WorldSavePaths.PathFor(id,"session.dat"));
            var previous=WorldSettings.CurrentOrNull;
            var root=new GameObject("FoundationLifecycleVerification");
            var config=ScriptableObject.CreateInstance<WorldRuntimeConfig>();
            var settings=ScriptableObject.CreateInstance<WorldSettings>();settings.SetCenterWorld(true);config.Settings=settings;
            RuntimeBootstrap bootstrap=null;int checks=0;
            void Check(bool condition,string detail){checks++;if(!condition)throw new Exception("Foundation verification: "+detail);}
            try
            {
                var views=root.AddComponent<ChunkViewManager>();
                var visualConfig=new SerializedObject(views);visualConfig.FindProperty("tileAtlasConfig").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TileAtlasConfig>("Assets/Config/TileAtlasConfig.asset");visualConfig.ApplyModifiedPropertiesWithoutUndo();
                bootstrap=root.AddComponent<RuntimeBootstrap>();bootstrap.OpenWorld(config,id,29871);
                Check(bootstrap.IsOpen,"open");
                Check(views.IsInitialized,"views initialized");
                Check(StructureRegistry.RegisteredTypes.Count==0,"empty config has no forced samples");
                var c=new ChunkCoordinate(0,-1);bootstrap.Pipeline.GenerateSync(c);
                var pos=new BlockCoordinate(1,-1);bootstrap.Data.SetBlock(pos,BlockData.Create(BlockType.Brick));
                bootstrap.SaveWorld();bootstrap.CloseWorld();
                Check(!bootstrap.IsOpen&&bootstrap.Data==null&&bootstrap.Settings==null,"close clears owned data");
                Check(!views.IsInitialized&&views.ViewCount==0,"close releases views");
                Check(WorldSettings.CurrentOrNull==previous,"global settings restored");
                config.Recipe.EnableOres=false;
                bootstrap.OpenWorld(config,id,29871);Check(bootstrap.IsOpen,"reopen");
                Check(views.IsInitialized,"views reinitialized on reopen");
                bootstrap.Pipeline.GenerateSync(c);
                Check(bootstrap.Data.TryGetBlock(pos,out var restored)&&restored.Type==BlockType.Brick,"player edit survives restart");
                var frozen=WorldSessionInfo.Resolve(id,29871,bootstrap.Settings,config.Recipe);
                Check(frozen.EnableOres,"saved recipe ignores later config edits");
                bootstrap.Data.UnloadedCacheLimit=0;bootstrap.Data.UnloadChunk(c);
                Check(!bootstrap.Data.TryGetUnloadedChunk(c,out _),"generated cache eviction");
                bootstrap.Pipeline.GenerateSync(c);
                Check(bootstrap.Data.TryGetBlock(pos,out restored)&&restored.Type==BlockType.Brick,"regeneration reapplies edits after eviction");
                bool mismatch=false;try{WorldSessionInfo.Resolve(id,29872,bootstrap.Settings,config.Recipe);}catch(InvalidDataException){mismatch=true;}
                Check(mismatch,"identity mismatch rejected");
                StructureRegistry.Register(StructurePlacementConfig.SmallCabin,new SmallCabinGenerator());
                StructureRegistry.Register(StructurePlacementConfig.SmallCabin,new SmallCabinGenerator());
                Check(StructureRegistry.RegisteredTypes.Count==1,"registration replaces instead of duplicating");
                bootstrap.CloseWorld();Check(StructureRegistry.RegisteredTypes.Count==0,"registry cleared");
                Debug.Log("[FoundationRelease] PASS: "+checks+" lifecycle checks.");
            }
            finally
            {
                if(bootstrap!=null)bootstrap.CloseWorld(false);
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(config);UnityEngine.Object.DestroyImmediate(settings);
                // Only the unique test namespace created above is removed.
                if(Directory.Exists(directory))Directory.Delete(directory,true);
                WorldSettings.SwapCurrent(previous);
            }
        }

        [MenuItem("Tools/RandomMap/Release/Verify All")]
        public static void VerifyAll(){WorldGenerationVerification.Run();StructureEditorVerification.Data();VerifyLifecycle();Debug.Log("[FoundationRelease] ALL CHECKS PASSED");}

        public static void BatchVerifyAndBuild()
        {
            try
            {
                CreateDemo();VerifyAll();
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{DemoScene},locationPathName="Builds/FoundationDemo/FoundationDemo.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
                if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Player build failed: "+result.summary.result);
                Debug.Log("[FoundationRelease] BUILD PASSED: "+result.summary.totalSize+" bytes.");
                if(Application.isBatchMode)EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
    }
}
