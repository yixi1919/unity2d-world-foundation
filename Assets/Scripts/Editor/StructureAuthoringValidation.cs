#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Editor
{
    public class StructureAuthoringIssue
    {
        public string Message;
        public Vector2 Position;
        public int ObjectIndex = -1;
        public bool Error;
    }
    public static class StructureAuthoringValidation
    {
        public static List<StructureAuthoringIssue> Issues(StructureTemplate t, WorldContentCatalog catalog)
        {
            var result = new List<StructureAuthoringIssue>();
            if (!t.TryValidate(out var error)) { result.Add(new StructureAuthoringIssue { Message=error, Error=true }); return result; }
            if(catalog==null) { result.Add(new StructureAuthoringIssue { Message="素材库未配置", Error=true }); return result; }
            var ids = new HashSet<string>();
            for(int index=0;index<t.Objects.Length;index++)
            {
                var o=t.Objects[index];
                Action<string,bool> add=(message,isError)=>result.Add(new StructureAuthoringIssue{Message=message,Position=o.Position,ObjectIndex=index,Error=isError});
                if(string.IsNullOrEmpty(o.LocalId)||!ids.Add(o.LocalId))add("物件 ID 缺失或重复",true);
                var d=catalog.Object(o.DefinitionId); if(d==null){add("缺少物件定义: "+o.DefinitionId,true);continue;}
                if(d.Sprite==null&&d.Prefab==null)add("缺少素材: "+d.DisplayName,true);
                if(d.Size.x<=0||d.Size.y<=0)add("物件尺寸无效: "+d.DisplayName,true);
                if(d.Collision==ObjectCollision.Polygon&&(d.Polygon==null||d.Polygon.Length<3))add("多边形碰撞至少需要 3 个点",true);
                if(o.OffsetRange.x<0||o.OffsetRange.y<0)add("随机偏移不能为负",true);
                if(o.Probability<0||o.Probability>1)add("出现概率必须在 0 到 1 之间",true);
                if(o.Choices!=null)foreach(var c in o.Choices)
                {
                    if(c==null){add("随机候选为空",true);continue;}
                    var candidate=catalog.Object(c.DefinitionId);
                    if(candidate==null)add("缺少候选: "+c.DefinitionId,true);
                    else if(candidate.Size!=d.Size||candidate.Pivot!=d.Pivot||candidate.Support!=d.Support)add("候选占地或支撑不一致: "+c.DefinitionId,true);
                    if(c.Weight<0)add("候选权重不能为负",true);
                }
                var b=StructureSpace.ObjectBounds(o.Position,d.Size,d.Pivot,o.FlipX,o.FlipY,o.Rotation);
                if(b.xMin<0||b.yMin<0||b.xMax>t.Width||b.yMax>t.Height)add(d.DisplayName+" 超出格子范围，将扩展预留范围",false);
                if(d.Kind==StructureObjectKind.Door)
                {
                    bool blocked=false;
                    for(int y=Mathf.Max(0,Mathf.FloorToInt(b.yMin));y<Mathf.Min(t.Height,Mathf.CeilToInt(b.yMax));y++)
                    for(int x=Mathf.Max(0,Mathf.FloorToInt(b.xMin));x<Mathf.Min(t.Width,Mathf.CeilToInt(b.xMax));x++)
                    {var cell=t.GetCell(x,y);if(cell.Mode==StructureCellMode.Replace&&cell.Block.typeId!=0)blocked=true;}
                    if(blocked)add("门的占地与前景方块重叠，打开后仍可能阻挡",false);
                }
                for(int j=0;j<index;j++)
                {
                    var other=t.Objects[j];var def=catalog.Object(other.DefinitionId);if(def==null)continue;
                    if(b.Overlaps(StructureSpace.ObjectBounds(other.Position,def.Size,def.Pivot,other.FlipX,other.FlipY,other.Rotation)))add(d.DisplayName+" 与 "+def.DisplayName+" 的占地重叠",false);
                }
            }
            var checkedBlocks=new HashSet<ushort>();var checkedWalls=new HashSet<byte>();
            for(int i=0;i<t.Cells.Length;i++)
            {
                var c=t.Cells[i];var p=new Vector2(i%t.Width,i/t.Width);
                if(c.Mode==StructureCellMode.Replace&&c.Block.typeId!=0&&checkedBlocks.Add(c.Block.typeId)&&catalog.Block((BlockType)c.Block.typeId)?.Sprite==null)
                    result.Add(new StructureAuthoringIssue{Message="方块缺少 Sprite: "+c.Block.typeId,Position=p,Error=true});
                if(t.WallModes[i]==StructureCellMode.Replace&&c.Block.wallId!=0&&checkedWalls.Add(c.Block.wallId)&&catalog.Wall((WallType)c.Block.wallId)?.Sprite==null)
                    result.Add(new StructureAuthoringIssue{Message="墙缺少 Sprite: "+c.Block.wallId,Position=p,Error=true});
            }
            return result;
        }
        public static string Check(StructureTemplate t,WorldContentCatalog catalog)
        {
            var issues=Issues(t,catalog);
            return issues.Count==0?"校验通过":string.Join("；",issues.ConvertAll(i=>i.Message));
        }
    }
}
#endif
