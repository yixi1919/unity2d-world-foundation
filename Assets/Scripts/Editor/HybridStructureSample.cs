#if UNITY_EDITOR
using System;
using RandomMap.Core;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public static class HybridStructureSample
    {
        public const string Path="Assets/WorldContent/Structures/Templates/HybridCastle.asset";
        [MenuItem("Tools/RandomMap/Create Hybrid Castle Sample")]
        public static void Create()
        {
            WorldContentSetup.Setup();
            var t=AssetDatabase.LoadAssetAtPath<StructureTemplate>(Path);
            if(t==null)
            {
                t=ScriptableObject.CreateInstance<StructureTemplate>();t.Type=StructureType.Castle;t.TemplateId="sample.hybrid-castle";
                t.Resize(40,20);t.Upgrade();t.AnchorX=20;
                for(int y=0;y<t.Height;y++)for(int x=0;x<t.Width;x++)
                {
                    int i=y*t.Width+x;bool solid=y==0||y==8||y==16||x==0||x==39;
                    bool doorway=x==20&&y>=1&&y<=3;
                    t.Cells[i]=new StructureCell{Mode=StructureCellMode.Replace,Block=BlockData.CreateWithWall(solid&&!doorway?BlockType.StoneBrick:BlockType.Air,WallType.StoneWall)};
                    t.WallModes[i]=StructureCellMode.Replace;
                    if(y>16){t.Cells[i]=new StructureCell{Mode=StructureCellMode.Clear};t.WallModes[i]=StructureCellMode.Clear;}
                }
                t.Objects=new[] {
                    Place("roof-west","object.roof",3,17), Place("roof-east","object.roof",37,17),
                    Place("entrance","object.door",20.5f,1),Place("chest-main","object.chest",7,1),
                    Place("table-main","object.table",12,1),Place("boss","object.boss",30,9),
                    new StructureObjectPlacement {LocalId="random-vase",DefinitionId="object.vase",Position=new Vector2(14,3),Probability=0.65f,Choices=new[]{new WeightedObjectChoice{DefinitionId="object.vase",Weight=1}}},
                    Place("enemy","object.enemy",5,9)
                };
                AssetDatabase.CreateAsset(t,Path);
            }
            StructureAssetRegistry.Rebuild();
            var w=EditorWindow.GetWindow<StructureEditorWindow>("结构编辑器");w.SetTemplate(t);
            Debug.Log("[StructureEditor] 混合城堡示例就绪。");
        }
        static StructureObjectPlacement Place(string id,string def,float x,float y)
            =>new StructureObjectPlacement{LocalId=id,DefinitionId=def,Position=new Vector2(x,y)};
        [MenuItem("Tools/RandomMap/Preview Hybrid Castle")]
        public static void Preview(){Create();StructurePreviewBuilder.Show(AssetDatabase.LoadAssetAtPath<StructureTemplate>(Path),123456);}
    }
}
#endif
