using System;
using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Structure.Generators;
using UnityEngine;

namespace RandomMap.Runtime
{
    public class StructurePreviewRuntime : MonoBehaviour
    {
        public StructureTemplate Template;
        public TileAtlasConfig Atlas;
        public int Seed = 123456;
        public Vector2Int Origin = new Vector2Int(-17,-1);
        public WorldData Data { get; private set; }
        public StructureObjectViewManager Objects { get; private set; }
        readonly List<Mesh> meshes = new List<Mesh>();
        Material material;
        WorldSettings settings;
        WorldSettings previousSettings;
        GameObject generated;
        bool[] previousCollisionMask;
        void Start() { if(Application.isPlaying) Build(); }
        public void Build()
        {
            Cleanup();
            if(Template==null||Atlas==null)return;
            if(Application.isPlaying)
            {
                previousCollisionMask=new bool[31];
                for(int i=0;i<31;i++){previousCollisionMask[i]=Physics2D.GetIgnoreLayerCollision(31,i);Physics2D.IgnoreLayerCollision(31,i,true);}
            }
            settings=ScriptableObject.CreateInstance<WorldSettings>();settings.SetCenterWorld(true);
            previousSettings=WorldSettings.SwapCurrent(settings);
            Data=new WorldData(settings);
            var snapshot=Template.Snapshot();
            var instance=new StructureInstance(Template.Type,new StructureBoundingBox(Origin.x,Origin.y,Origin.x+Template.Width,Origin.y+Template.Height),Seed,0,snapshot);
            Data.StructureManifest=new StructureManifest();Data.StructureManifest.Add(instance);
            generated=new GameObject("Preview Content");generated.transform.SetParent(transform,false);
            generated.hideFlags=HideFlags.DontSave;
            generated.layer=gameObject.layer;
            material=WorldRenderMaterial.Create(Atlas.atlasTexture,"Preview Atlas");
            var min=StructureSpace.ChunkAt((Vector2)Origin+snapshot.VisualMin-Vector2.one*2);
            var max=StructureSpace.ChunkAt((Vector2)Origin+snapshot.VisualMax+Vector2.one*2);
            var generator=new TemplateStructureGenerator(Template);
            var catalog=WorldContentCatalog.Load();
            WorldDatabase.ApplyCatalog(catalog);
            for(int y=min.y;y<=max.y;y++)for(int x=min.x;x<=max.x;x++)
            {
                var chunk=new ChunkData(new ChunkCoordinate(x,y));
                var ctx=new ChunkGenerationContext{ChunkData=chunk,Chunk=chunk.Position,Settings=settings,WorldSeed=new WorldSeed(Seed)};
                generator.Generate(ref ctx,instance);Data.InsertChunk(chunk);
            }
            foreach(var chunk in Data.LoadedChunks)
            {
                var mesh=ChunkRenderer.BuildMesh(chunk,1,Atlas,new WorldDataNeighborLookup(Data,chunk));
                var go=new GameObject("Preview Chunk "+chunk.Position);go.transform.SetParent(generated.transform,false);
                go.layer=gameObject.layer;
                go.transform.localPosition=new Vector3(chunk.Bounds.BlockMinX,chunk.Bounds.BlockMinY,0);
                if(mesh!=null){go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;meshes.Add(mesh);}
                ChunkSupplementRenderer.Add(go,chunk,1,Atlas,material,catalog);
                foreach(var mf in go.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh!=mesh)meshes.Add(mf.sharedMesh);
            }
            Objects=generated.AddComponent<StructureObjectViewManager>();
            Objects.Initialize(Data,"preview."+Template.TemplateId+"."+Seed+"."+snapshot.ContentHash);Objects.Sync();
            if(previousSettings!=null)WorldSettings.SwapCurrent(previousSettings);
        }
        void OnGUI()
        {
            if(!Application.isPlaying||Objects==null)return;
            GUILayout.BeginArea(new Rect(10,10,360,Screen.height-20),GUI.skin.box);
            GUILayout.Label("结构预览："+Template.name+" / seed "+Seed);
            GUILayout.Label("物件 "+Objects.ViewCount+" / 已加载区块 "+Data.LoadedChunkCount);
            foreach(var v in generated.GetComponentsInChildren<StructureObjectView>())
            {
                if(v.Definition.Kind==StructureObjectKind.Door&&GUILayout.Button("开关 "+v.Definition.DisplayName))v.Interact();
                if(v.Definition.Kind==StructureObjectKind.Chest&&GUILayout.Button("取出宝箱物品（"+v.State.Items.Length+"）"))v.TakeAllItems();
                if(v.Definition.Kind==StructureObjectKind.Furniture&&GUILayout.Button("破坏 "+v.Definition.DisplayName))v.Break();
                if(v.Definition.Kind==StructureObjectKind.BossSpawn&&GUILayout.Button("记录 Boss 已击败"))v.MarkDefeated();
            }
            GUILayout.EndArea();
        }
        void Cleanup()
        {
            if(previousCollisionMask!=null){for(int i=0;i<31;i++)Physics2D.IgnoreLayerCollision(31,i,previousCollisionMask[i]);previousCollisionMask=null;}
            if(generated!=null) {if(Application.isPlaying)Destroy(generated);else DestroyImmediate(generated);}
            foreach(var m in meshes)if(m!=null){if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}meshes.Clear();
            if(material!=null){if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);}
            if(settings!=null){if(WorldSettings.CurrentOrNull==settings)WorldSettings.SwapCurrent(previousSettings);if(Application.isPlaying)Destroy(settings);else DestroyImmediate(settings);}
        }
        void OnDestroy(){Cleanup();}
    }
}
