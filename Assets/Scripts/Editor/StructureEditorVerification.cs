#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Structure.Generators;
using RandomMap.Runtime;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public static class StructureEditorVerification
    {
        static int checks;
        static void Assert(bool condition,string message){checks++;if(!condition)throw new InvalidOperationException("Verification failed: "+message);}
        [MenuItem("Tools/RandomMap/Verify Structure Data")]
        public static string Data()
        {
            checks=0;
            Assert(!StructureAssetRegistry.IsRuntimeTemplatePath("Assets/LocalContent/Structures/private.asset"),"local templates excluded from runtime registry");
            Assert(StructureAssetRegistry.IsRuntimeTemplatePath("Assets/WorldContent/Structures/Templates/HybridCastle.asset"),"public sample allowed in runtime registry");
            var catalog=WorldContentCatalog.Load();Assert(catalog!=null,"catalog");
            var ids=new HashSet<string>();foreach(var b in catalog.Blocks){Assert(ids.Add(b.Id),"block identity");Assert(b.Sprite!=null,"block sprite");}
            foreach(var d in catalog.Objects){Assert(ids.Add(d.Id),"object identity");Assert(d.Size.x>0&&d.Size.y>0,"object size");}
            var source=AssetDatabase.LoadAssetAtPath<StructureTemplate>(HybridStructureSample.Path);Assert(source!=null,"sample");
            var snapshot=source.Snapshot();string hash=snapshot.ContentHash;
            var clone=UnityEngine.Object.Instantiate(source);clone.Cells[0]=default;clone.Resize(20,10);
            Assert(snapshot.ContentHash==hash&&snapshot.Width==40,"snapshot independent of authoring edits");UnityEngine.Object.DestroyImmediate(clone);
            clone=UnityEngine.Object.Instantiate(source);
            var window=EditorWindow.GetWindow<StructureEditorWindow>();window.SetTemplate(clone);
            // The open window may retain the user's brush; tests must choose their own.
            var editorFlags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var brushLayer=typeof(StructureEditorWindow).GetField("layer",editorFlags);
            brushLayer.SetValue(window,Enum.Parse(brushLayer.FieldType,"Blocks"));
            typeof(StructureEditorWindow).GetField("block",editorFlags).SetValue(window,BlockType.StoneBrick);
            typeof(StructureEditorWindow).GetField("mode",editorFlags).SetValue(window,StructureCellMode.Replace);
            int painted=clone.Width+1;byte oldWall=clone.Cells[painted].Block.wallId;
            Undo.RecordObject(clone,"Verify paint undo");window.Paint(new Vector2Int(1,1));Undo.FlushUndoRecordObjects();
            Assert(clone.Cells[painted].Block.typeId==(ushort)BlockType.StoneBrick&&clone.Cells[painted].Block.wallId==oldWall,"foreground painting retains wall");
            Undo.PerformUndo();Assert(clone.Cells[painted].Block.typeId==0,"paint undo");
            Undo.PerformRedo();Assert(clone.Cells[painted].Block.typeId==(ushort)BlockType.StoneBrick,"paint redo");
            Undo.PerformUndo();Assert(clone.Cells[painted].Block.typeId==0,"repeated paint undo");
            VerifyEditingTools(window,clone);
            window.SetTemplate(source);Undo.ClearUndo(clone);UnityEngine.Object.DestroyImmediate(clone);
            var p=new StructureObjectPlacement{LocalId="stable-slot",Probability=1,DefinitionId="object.vase",Choices=new[]{new WeightedObjectChoice{DefinitionId="object.vase",Weight=3},new WeightedObjectChoice{DefinitionId="object.table",Weight=1}}};
            for(int seed=0;seed<100;seed++){string result=p.Resolve(seed);Array.Reverse(p.Choices);Assert(result==p.Resolve(seed),"choice order stable");}
            var settings=ScriptableObject.CreateInstance<WorldSettings>();settings.SetCenterWorld(true);var previous=WorldSettings.SwapCurrent(settings);
            try
            {
                Assert(StructureSpace.ChunkAt(new Vector2(-1,-33))==new Vector2Int(-1,-2),"negative coordinates");
                var bounds=new StructureBoundingBox(-17,-1,23,19);var instance=new StructureInstance(source.Type,bounds,7654321,0,snapshot);
                var manifest=new StructureManifest();manifest.Add(instance);
                string worldId="verification."+ContentIdentity.NewId();
                WorldManifestStore.Save(7654321,settings,manifest,worldId);
                Assert(WorldManifestStore.TryLoad(7654321,settings,out var loaded,worldId),"manifest load");
                Assert(loaded.AllStructures[0].Template.ContentHash==hash,"snapshot persistence");
                Assert(loaded.AllStructures[0].InstanceId==instance.InstanceId,"instance ID persistence");
                var gen=new TemplateStructureGenerator(null);
                var foundation=JsonUtility.FromJson<StructureTemplateSnapshot>(JsonUtility.ToJson(snapshot));
                foundation.FoundationDepth=4;foundation.FoundationBlock=BlockType.StoneBrick;foundation.ClearPadding=2;
                foundation.VisualMin=new Vector2(-2,-4);foundation.VisualMax=new Vector2(42,22);
                var foundationInstance=new StructureInstance(source.Type,new StructureBoundingBox(0,0,40,20),5,0,foundation);
                var foundationManifest=new StructureManifest();foundationManifest.Add(foundationInstance);
                Assert(foundationManifest.CountForChunk(new ChunkCoordinate(-1,-1))==1,"padding indexed across chunk boundary");
                var foundationChunk=new ChunkData(new ChunkCoordinate(0,-1));
                foundationChunk.Blocks.Raw[31*32+1]=BlockData.Create(BlockType.Dirt);
                foundationChunk.Blocks.Raw[27*32]=BlockData.Create(BlockType.Dirt);
                var foundationCtx=new ChunkGenerationContext{ChunkData=foundationChunk,Chunk=foundationChunk.Position,Settings=settings,WorldSeed=new WorldSeed(5)};
                gen.Generate(ref foundationCtx,foundationInstance);
                Assert(foundationChunk.Blocks.Raw[31*32].Type==BlockType.StoneBrick,"foundation fills empty cells");
                Assert(foundationChunk.Blocks.Raw[31*32+1].Type==BlockType.Dirt,"foundation preserves ground");
                Assert(foundationChunk.Blocks.Raw[27*32].Type==BlockType.Dirt,"foundation depth limit");
                var paddingChunk=new ChunkData(new ChunkCoordinate(-1,0));paddingChunk.Blocks.Raw[31]=BlockData.Create(BlockType.Dirt);
                var paddingCtx=new ChunkGenerationContext{ChunkData=paddingChunk,Chunk=paddingChunk.Position,Settings=settings,WorldSeed=new WorldSeed(5)};
                gen.Generate(ref paddingCtx,foundationInstance);Assert(paddingChunk.Blocks.Raw[31].IsAir,"clear padding");
                for(int cy=-1;cy<=0;cy++)for(int cx=-1;cx<=0;cx++)
                {
                    var chunk=new ChunkData(new ChunkCoordinate(cx,cy));var ctx=new ChunkGenerationContext{ChunkData=chunk,Chunk=chunk.Position,Settings=settings,WorldSeed=new WorldSeed(7654321)};
                    gen.Generate(ref ctx,instance);
                    for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                    {
                        int tx=cx*32+x-bounds.MinX,ty=cy*32+y-bounds.MinY;
                        if(tx<0||tx>=snapshot.Width||ty<0||ty>=snapshot.Height)continue;
                        var expected=snapshot.GetCell(tx,ty);var actual=chunk.Blocks.Raw[y*32+x];
                        Assert(actual.typeId==(expected.Mode==StructureCellMode.Replace?expected.Block.typeId:0),"cross-chunk cell");
                        Assert(actual.wallId==(snapshot.WallModes[ty*snapshot.Width+tx]==StructureCellMode.Replace?expected.Block.wallId:0),"independent wall");
                    }
                }
                var store=new StructureObjectStateStore(worldId);var chest=Array.Find(snapshot.Objects,o=>o.DefinitionId=="object.chest");
                var state=store.Get(instance,chest,catalog);state.Open=true;state.Items=Array.Empty<string>();store.Save();
                var reload=new StructureObjectStateStore(worldId).Get(instance,chest,catalog);
                Assert(reload.Open&&reload.Items.Length==0,"chest state persistence");
                var rotated=StructureSpace.ObjectBounds(Vector2.zero,new Vector2(6,3),new Vector2(0.5f,0),false,false,90);
                Assert(Mathf.Abs(rotated.width-3)<0.001f&&Mathf.Abs(rotated.height-6)<0.001f,"rotated bounds");
            }
            finally{WorldSettings.SwapCurrent(previous);UnityEngine.Object.DestroyImmediate(settings);}
            string report=checks+" data checks passed";Debug.Log("[StructureVerification] "+report);return report;
        }

        static void VerifyEditingTools(StructureEditorWindow window,StructureTemplate clone)
        {
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var layerField=typeof(StructureEditorWindow).GetField("layer",flags);
            var erase=typeof(StructureEditorWindow).GetMethod("EraseAt",flags);
            var clear=typeof(StructureEditorWindow).GetMethod("ClearLayer",flags);
            var oldLayer=layerField.GetValue(window);
            try
            {
                for(int row=0;row<3;row++)for(int col=0;col<3;col++)
                {
                    window.SetAnchorPreset(col,row);
                    Assert(clone.AnchorX==Mathf.RoundToInt((clone.Width-1)*col/2f)&&clone.AnchorY==Mathf.RoundToInt((clone.Height-1)*row/2f),"nine anchor presets");
                }
                var cell=clone.Cells[0];cell.Mode=StructureCellMode.Replace;cell.Block.typeId=(ushort)BlockType.Stone;
                cell.Block.wallId=(byte)WallType.WoodWall;clone.Cells[0]=cell;clone.WallModes[0]=StructureCellMode.Replace;
                layerField.SetValue(window,Enum.Parse(layerField.FieldType,"Blocks"));
                erase.Invoke(window,new object[]{Vector2Int.zero,Vector2.one*0.5f});
                Assert(clone.Cells[0].Mode==StructureCellMode.Clear&&clone.Cells[0].Block.typeId==0&&clone.Cells[0].Block.wallId==(byte)WallType.WoodWall,"block erase retains wall");
                layerField.SetValue(window,Enum.Parse(layerField.FieldType,"Walls"));
                erase.Invoke(window,new object[]{Vector2Int.zero,Vector2.one*0.5f});
                Assert(clone.WallModes[0]==StructureCellMode.Clear&&clone.Cells[0].Block.wallId==0,"wall erase");
                int objects=clone.Objects.Length;
                clear.Invoke(window,new[]{Enum.Parse(layerField.FieldType,"Blocks")});
                Assert(Array.TrueForAll(clone.Cells,c=>c.Mode==StructureCellMode.Clear&&c.Block.typeId==0)&&clone.Objects.Length==objects,"clear blocks preserves objects");
                clear.Invoke(window,new[]{Enum.Parse(layerField.FieldType,"Walls")});
                Assert(Array.TrueForAll(clone.WallModes,m=>m==StructureCellMode.Clear)&&clone.Objects.Length==objects,"clear walls preserves objects");
                Undo.FlushUndoRecordObjects();Undo.IncrementCurrentGroup();
                clear.Invoke(window,new[]{Enum.Parse(layerField.FieldType,"Objects")});Undo.FlushUndoRecordObjects();
                Assert(clone.Objects.Length==0,"clear objects");
                Undo.PerformUndo();Assert(clone.Objects.Length==objects,"clear objects undo");
                Undo.PerformRedo();Assert(clone.Objects.Length==0,"clear objects redo");
            }
            finally {layerField.SetValue(window,oldLayer);}
        }

        [MenuItem("Tools/RandomMap/Verify Structure Play Mode")]
        public static string Play()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Run in Play Mode with structure preview open.");
            checks=0;var preview=UnityEngine.Object.FindObjectOfType<StructurePreviewRuntime>();Assert(preview!=null,"preview");
            preview.Seed=unchecked((int)DateTime.UtcNow.Ticks);preview.Build();
            var list=new List<StructureObjectView>(preview.Objects.Views);
            var door=list.Find(v=>v.Definition.Kind==StructureObjectKind.Door);Assert(door!=null,"door");
            door.Interact();Assert(door.State.Open&&!door.GetComponent<Collider2D>().enabled,"door collision opens");
            var chest=list.Find(v=>v.Definition.Kind==StructureObjectKind.Chest);Assert(chest!=null,"chest");
            Assert(chest.TakeAllItems().Length>0&&chest.State.Items.Length==0,"take chest loot");
            var furniture=list.Find(v=>v.Definition.Kind==StructureObjectKind.Furniture);Assert(furniture!=null,"furniture");furniture.Break();Assert(furniture.State.Destroyed,"furniture destruction");
            int before=preview.Objects.ViewCount;preview.Objects.Sync();Assert(preview.Objects.ViewCount==before-1,"destroyed object removed");
            var chunks=new List<ChunkData>(preview.Data.LoadedChunks);foreach(var c in chunks)preview.Data.UnloadChunk(c.Position);
            preview.Objects.Sync();Assert(preview.Objects.ViewCount==0,"unload all object views");
            foreach(var c in chunks)preview.Data.RestoreUnloadedChunk(c.Position);preview.Objects.Sync();
            var restored=new List<StructureObjectView>(preview.Objects.Views);Assert(restored.Count==before-1,"reload without duplicates");
            Assert(restored.Find(v=>v.Definition.Kind==StructureObjectKind.Door).State.Open,"door state reload");
            Assert(restored.Find(v=>v.Definition.Kind==StructureObjectKind.Chest).State.Items.Length==0,"chest loot not regenerated");
            var boss=restored.Find(v=>v.Definition.Kind==StructureObjectKind.BossSpawn);Assert(boss!=null,"boss marker");
            var actor=new GameObject("Verification actor prefab");actor.SetActive(false);
            var point=boss.GetComponent<StructureSpawnPoint>();point.Initialize(boss.State,boss.Definition,actor,preview.Objects.States);
            Assert(point.TrySpawn(),"spawn configured actor");Assert(!point.TrySpawn(),"no duplicate actor");
            point.ReportDefeated();Assert(boss.State.Defeated&&!point.TrySpawn(),"boss defeat prevents respawn");UnityEngine.Object.Destroy(actor);
            preview.Seed=123456;preview.Build();
            string report=checks+" play checks passed";Debug.Log("[StructureVerification] "+report);return report;
        }
    }
}
#endif
