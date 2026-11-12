#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RandomMap.Core;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace RandomMap.Editor
{
    public class StructureEditorWindow : EditorWindow
    {
        enum Layer { Blocks, Walls, Objects, Anchor }
        enum Tool { Pencil, Rectangle, Line, Fill, Eyedropper, Select }
        [SerializeField] StructureTemplate template;
        WorldContentCatalog catalog;
        Layer layer;
        Tool tool;
        StructureCellMode mode = StructureCellMode.Replace;
        BlockType block = BlockType.StoneBrick;
        WallType wall = WallType.StoneWall;
        string objectId = "object.roof", search = "";
        float zoom = 24, snap = 1;
        Vector2 pan = new Vector2(30,30), paletteScroll, inspectorScroll;
        Vector2Int start, end;
        bool dragging, showBlocks = true, showWalls = true, showObjects = true, showBounds = true, showChunks = true, resolved;
        bool locked, erasing, showKeepMarkers = true;
        int seed = 123456, selected = -1;
        RectInt selection;
        StructureCell[] copied;
        StructureCellMode[] copiedWalls;
        StructureObjectPlacement[] copiedObjects;
        int copiedWidth, copiedHeight;
        Vector2 moveStart;
        Vector2Int previewOrigin=new Vector2Int(-17,-1);
        List<StructureAuthoringIssue> issues=new List<StructureAuthoringIssue>();
        string status = "中键平移 / 滚轮缩放 / Ctrl+Z 撤销 / Ctrl+C、V 复制粘贴";

        [MenuItem("Tools/RandomMap/Structure Editor")]
        public static void Open() => GetWindow<StructureEditorWindow>("结构编辑器");
        [OnOpenAsset]
        static bool OpenAsset(int id, int line)
        {
            var t = EditorUtility.InstanceIDToObject(id) as StructureTemplate;
            if(t == null) return false;
            var w = GetWindow<StructureEditorWindow>("结构编辑器"); w.SetTemplate(t); return true;
        }
        public void SetTemplate(StructureTemplate t) { template=t; selected=-1; selection=default;issues.Clear(); Repaint(); }
        void OnEnable() { minSize = new Vector2(900,550); catalog = WorldContentCatalog.Load(); saveChangesMessage="结构模板尚未保存。保存后会更新运行时模板注册表。"; Undo.undoRedoPerformed += Changed; }
        readonly Queue<Action> pendingActions = new Queue<Action>();
        void OnDisable() { Undo.undoRedoPerformed -= Changed; EditorApplication.delayCall -= RunPendingActions; pendingActions.Clear(); }
        void Changed()
        {
            // Undo can replace arrays and dimensions. Never continue an old drag or
            // keep an index/region belonging to the previous serialized state.
            dragging=false; erasing=false; selected=-1; selection=default; issues.Clear();
            hasUnsavedChanges=template!=null&&EditorUtility.IsDirty(template);
            Repaint();
        }
        void Defer(Action action)
        {
            pendingActions.Enqueue(action);
            EditorApplication.delayCall -= RunPendingActions;
            EditorApplication.delayCall += RunPendingActions;
        }
        void RunPendingActions()
        {
            // Asset imports, previews and Undo may re-enter editor GUI processing.
            // Execute them only after all IMGUI layout groups have been closed.
            while(pendingActions.Count>0)
            {
                try { pendingActions.Dequeue()(); }
                catch(Exception ex) { status=ex.Message; Debug.LogException(ex); }
            }
            Repaint();
        }
        void Edit(string label) { Undo.RecordObject(template,label); EditorUtility.SetDirty(template); }

        void OnGUI()
        {
            hasUnsavedChanges=template!=null&&EditorUtility.IsDirty(template);
            if(catalog == null) catalog = WorldContentCatalog.Load();
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            var next=(StructureTemplate)EditorGUILayout.ObjectField(template,typeof(StructureTemplate),false,GUILayout.Width(220));
            if(next!=template) SetTemplate(next);
            if(GUILayout.Button("新建",EditorStyles.toolbarButton,GUILayout.Width(45))) Defer(()=>NewTemplate(false));
            if(GUILayout.Button("复制模板",EditorStyles.toolbarButton,GUILayout.Width(70))) Defer(()=>NewTemplate(true));
            if(GUILayout.Button("保存",EditorStyles.toolbarButton,GUILayout.Width(45))) Defer(Save);
            if(GUILayout.Button("撤销",EditorStyles.toolbarButton,GUILayout.Width(45))) Defer(Undo.PerformUndo);
            if(GUILayout.Button("重做",EditorStyles.toolbarButton,GUILayout.Width(45))) Defer(Undo.PerformRedo);
            if(GUILayout.Button("校验",EditorStyles.toolbarButton,GUILayout.Width(45))) Validate();
            GUILayout.FlexibleSpace();
            resolved=GUILayout.Toggle(resolved,"种子预览",EditorStyles.toolbarButton);
            seed=EditorGUILayout.IntField(seed,GUILayout.Width(85));
            if(GUILayout.Button("世界预览",EditorStyles.toolbarButton,GUILayout.Width(70))) Defer(Preview);
            GUILayout.EndHorizontal();
            if(template==null || catalog==null)
            { EditorGUILayout.HelpBox("选择或新建模板。若素材库为空，执行 Tools > RandomMap > Setup World Content。",MessageType.Info); return; }
            if(template.FormatVersion!=2)
            { if(GUILayout.Button("升级模板数据")) { Edit("Upgrade template"); template.Upgrade(); } return; }
            var left=new Rect(0,25,190,position.height-48);
            var canvas=new Rect(195,25,Mathf.Max(1,position.width-470),position.height-48);
            var right=new Rect(position.width-270,25,270,position.height-48);
            using(new GUILayout.AreaScope(left,GUIContent.none,EditorStyles.helpBox)) Palette();
            using(new GUILayout.AreaScope(right,GUIContent.none,EditorStyles.helpBox)) Inspector();
            Canvas(canvas);
            GUI.Label(new Rect(5,position.height-22,position.width-10,22),status,EditorStyles.miniLabel);
            Shortcuts();
        }

        void Palette()
        {
            layer=(Layer)GUILayout.Toolbar((int)layer,new[] {"方块","墙","物件","锚点"});
            tool=(Tool)EditorGUILayout.EnumPopup("工具",tool);
            mode=(StructureCellMode)EditorGUILayout.EnumPopup("写入模式",mode);
            locked=EditorGUILayout.Toggle("锁定当前层",locked);
            search=EditorGUILayout.TextField("搜索",search);
            paletteScroll=GUILayout.BeginScrollView(paletteScroll);
            if(layer==Layer.Blocks)
            {
                if(GUILayout.Button("Air / 空气")) block=BlockType.Air;
                foreach(var b in catalog.Blocks) if(Match(b.Type.ToString()))
                    if(GUILayout.Button(new GUIContent(b.Type.ToString(),b.Sprite!=null?AssetPreview.GetAssetPreview(b.Sprite):null),GUILayout.Height(32))) block=b.Type;
            }
            if(layer==Layer.Walls)
            {
                if(GUILayout.Button("None / 无墙")) wall=WallType.None;
                foreach(var w in catalog.Walls) if(Match(w.Type.ToString())) if(GUILayout.Button(w.Type.ToString())) wall=w.Type;
            }
            if(layer==Layer.Objects) foreach(var o in catalog.Objects) if(Match(o.DisplayName))
                if(GUILayout.Button(o.DisplayName+"  "+o.Size.x+"×"+o.Size.y)) {objectId=o.Id; tool=Tool.Pencil;}
            GUILayout.EndScrollView();
            GUILayout.Label("吸附（格）",EditorStyles.boldLabel);
            int choice=GUILayout.Toolbar(snap==1?0:snap==0.5f?1:2,new[]{"整格","半格","像素"});
            snap=choice==0?1:choice==1?0.5f:1f/StructureSpace.PixelsPerCell;
            showBlocks=GUILayout.Toggle(showBlocks,"显示前景"); showWalls=GUILayout.Toggle(showWalls,"显示背景墙");
            showObjects=GUILayout.Toggle(showObjects,"显示物件"); showBounds=GUILayout.Toggle(showBounds,"显示占地与碰撞");
            showChunks=GUILayout.Toggle(showChunks,"显示 32 格区块参考线");
            showKeepMarkers=GUILayout.Toggle(showKeepMarkers,"显示 Keep 保留标记");
            GUILayout.Label("左键绘制 / 右键擦除当前层",EditorStyles.wordWrappedMiniLabel);
            using(new EditorGUI.DisabledScope(locked))
            {
                if(GUILayout.Button("清空所有物块")) Defer(()=>ConfirmClear(Layer.Blocks));
                if(GUILayout.Button("清空所有墙体")) Defer(()=>ConfirmClear(Layer.Walls));
                if(GUILayout.Button("删除所有物件")) Defer(()=>ConfirmClear(Layer.Objects));
            }
            if(GUILayout.Button("适应画布")) {zoom=Mathf.Clamp((position.width-520)/template.Width,4,64); pan=new Vector2(25,25);}
        }
        bool Match(string s) => string.IsNullOrEmpty(search)||s.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;

        void Inspector()
        {
            inspectorScroll=GUILayout.BeginScrollView(inspectorScroll);
            GUILayout.Label(template.name,EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(template.TemplateId,EditorStyles.miniLabel,GUILayout.Height(20));
            EditorGUI.BeginChangeCheck();
            var type=(StructureType)EditorGUILayout.EnumPopup("类型",template.Type);
            int width=EditorGUILayout.DelayedIntField("宽度（格）",template.Width), height=EditorGUILayout.DelayedIntField("高度（格）",template.Height);
            if(EditorGUI.EndChangeCheck())
            {
                width=Mathf.Clamp(width,1,256); height=Mathf.Clamp(height,1,256);
                var target=template; int requestedWidth=width, requestedHeight=height;
                Defer(()=> {
                    if(template!=target)return;
                    if((requestedWidth>=template.Width && requestedHeight>=template.Height)||EditorUtility.DisplayDialog("缩小画布","右侧或顶部超出新范围的格子会被裁切，物件保留原位置。","调整","取消"))
                    { Edit("Resize structure"); template.Resize(requestedWidth,requestedHeight); template.Type=type; Changed(); }
                });
            }
            EditorGUI.BeginChangeCheck();
            int ax=EditorGUILayout.IntField("锚点 X",template.AnchorX), ay=EditorGUILayout.IntField("锚点 Y",template.AnchorY);
            var profile=(StructurePlacementProfile)EditorGUILayout.ObjectField("放置规则",template.Placement,typeof(StructurePlacementProfile),false);
            if(EditorGUI.EndChangeCheck()) {Edit("Edit template properties"); template.AnchorX=Mathf.Clamp(ax,0,template.Width-1); template.AnchorY=Mathf.Clamp(ay,0,template.Height-1); template.Placement=profile;}
            GUILayout.Label("锚点快捷定位",EditorStyles.boldLabel);
            string[] anchorNames={"左上","上","右上","左","中心","右","左下","下","右下"};
            for(int row=0;row<3;row++)
                using(new GUILayout.HorizontalScope())
                    for(int col=0;col<3;col++)
                        if(GUILayout.Button(anchorNames[row*3+col])) SetAnchorPreset(col,2-row);
            if(template.Placement!=null)
            {
                var so=new SerializedObject(template.Placement); so.Update();
                var iterator=so.GetIterator(); bool children=true;
                while(iterator.NextVisible(children)) {children=false; if(iterator.name!="m_Script") EditorGUILayout.PropertyField(iterator,true);}
                so.ApplyModifiedProperties();
            }
            previewOrigin=EditorGUILayout.Vector2IntField("预览世界原点（格）",previewOrigin);
            if(selected>=0 && selected<template.Objects.Length)
            {
                GUILayout.Space(10); GUILayout.Label("选中物件",EditorStyles.boldLabel);
                var so=new SerializedObject(template); so.Update();
                var entry=so.FindProperty("Objects").GetArrayElementAtIndex(selected);
                EditorGUILayout.SelectableLabel(template.Objects[selected].LocalId,EditorStyles.miniLabel,GUILayout.Height(18));
                var it=entry.Copy();var last=entry.GetEndProperty();bool descend=true;
                while(it.NextVisible(descend)&&!SerializedProperty.EqualContents(it,last))
                {
                    descend=false;
                    if(it.name=="DefinitionId")
                    {
                        int idx=Array.FindIndex(catalog.Objects,d=>d.Id==it.stringValue);
                        var names=Array.ConvertAll(catalog.Objects,d=>d.DisplayName);
                        EditorGUI.BeginChangeCheck();
                        int choice=EditorGUILayout.Popup("物件类型",Mathf.Max(0,idx),names);
                        if(EditorGUI.EndChangeCheck()&&choice>=0&&choice<catalog.Objects.Length)it.stringValue=catalog.Objects[choice].Id;
                    }
                    else if(it.name!="LocalId")EditorGUILayout.PropertyField(it,true);
                }
                so.ApplyModifiedProperties();
                var obj=template.Objects[selected]; var def=catalog.Object(obj.DefinitionId);
                if(def!=null) GUILayout.Label("占地 "+def.Size+" / "+def.Kind+" / "+def.Support,EditorStyles.wordWrappedMiniLabel);
                if(GUILayout.Button("复制所选物件")) {Edit("Duplicate object"); var list=new List<StructureObjectPlacement>(template.Objects); var copy=Clone(obj); copy.LocalId=ContentIdentity.NewId(); copy.Position+=Vector2.one; list.Add(copy); template.Objects=list.ToArray(); selected=list.Count-1;}
                if(GUILayout.Button("删除所选物件")) RemoveObject();
            }
            GUILayout.Space(10); GUILayout.Label("素材定义",EditorStyles.boldLabel);
            if(GUILayout.Button("打开素材库 Inspector")) Selection.activeObject=catalog;
            if(!template.TryValidate(out var error)) EditorGUILayout.HelpBox(error,MessageType.Error);
            if(issues.Count>0)
            {
                GUILayout.Label("校验结果（点击定位）",EditorStyles.boldLabel);
                foreach(var issue in issues)if(GUILayout.Button((issue.Error?"错误：":"提示：")+issue.Message,EditorStyles.wordWrappedMiniLabel))
                {selected=issue.ObjectIndex;pan=new Vector2((position.width-470)*0.5f-issue.Position.x*zoom,(position.height-48)*0.5f-(template.Height-issue.Position.y)*zoom);Repaint();}
            }
            GUILayout.EndScrollView();
        }

        Vector2 Local(Vector2 mouse,Rect canvas) => new Vector2((mouse.x-canvas.x-pan.x)/zoom,template.Height-(mouse.y-canvas.y-pan.y)/zoom);
        Rect CellRect(float x,float y,float w=1,float h=1) => new Rect(pan.x+x*zoom,pan.y+(template.Height-y-h)*zoom,w*zoom,h*zoom);
        public static void DrawSprite(Rect r,Sprite s,bool flipX=false,bool flipY=false)
        {
            if(s==null) {EditorGUI.DrawRect(r,Color.magenta);return;}
            Rect uv=new Rect(s.rect.x/s.texture.width,s.rect.y/s.texture.height,s.rect.width/s.texture.width,s.rect.height/s.texture.height);
            if(flipX) {uv.x+=uv.width;uv.width=-uv.width;} if(flipY) {uv.y+=uv.height;uv.height=-uv.height;}
            GUI.DrawTextureWithTexCoords(r,s.texture,uv,true);
        }
        void Canvas(Rect rect)
        {
            EditorGUI.DrawRect(rect,new Color(0.12f,0.14f,0.18f));
            GUI.BeginGroup(rect);
            Rect visible=new Rect(0,0,rect.width,rect.height);
            int minX=Mathf.Max(0,Mathf.FloorToInt(-pan.x/zoom)), maxX=Mathf.Min(template.Width,Mathf.CeilToInt((rect.width-pan.x)/zoom));
            int minY=Mathf.Max(0,template.Height-Mathf.CeilToInt((rect.height-pan.y)/zoom)), maxY=Mathf.Min(template.Height,template.Height-Mathf.FloorToInt(-pan.y/zoom));
            for(int y=minY;y<maxY;y++) for(int x=minX;x<maxX;x++)
            {
                int index=y*template.Width+x; var c=template.Cells[index]; var r=CellRect(x,y);
                if(showWalls && template.WallModes[index]==StructureCellMode.Replace && c.Block.wallId!=0)
                {DrawSprite(r,catalog.Wall((WallType)c.Block.wallId)?.Sprite);}
                if(showBlocks && c.Mode==StructureCellMode.Replace && c.Block.typeId!=0) DrawSprite(r,catalog.Block((BlockType)c.Block.typeId)?.Sprite);
                if(showKeepMarkers && (layer==Layer.Walls?template.WallModes[index]:c.Mode)==StructureCellMode.Keep) EditorGUI.DrawRect(new Rect(r.x+1,r.y+1,2,2),Color.gray);
                if(zoom>=12) {EditorGUI.DrawRect(new Rect(r.x,r.y,r.width,1),new Color(1,1,1,0.12f)); EditorGUI.DrawRect(new Rect(r.x,r.y,1,r.height),new Color(1,1,1,0.12f));}
            }
            if(showChunks)
            {
                for(int x=0;x<=template.Width;x+=32) EditorGUI.DrawRect(new Rect(pan.x+x*zoom,0,2,rect.height),new Color(0,0.8f,1,0.4f));
                for(int y=0;y<=template.Height;y+=32) EditorGUI.DrawRect(new Rect(0,CellRect(0,y,0,0).y,rect.width,2),new Color(0,0.8f,1,0.4f));
            }
            if(showObjects) for(int i=0;i<template.Objects.Length;i++)
            {
                var p=template.Objects[i]; string id=resolved?p.Resolve(seed):p.DefinitionId; if(id==null)continue;
                var d=catalog.Object(id); if(d==null)continue;
                var position=resolved?p.ResolvedPosition(seed):p.Position;
                var b=StructureSpace.ObjectBounds(position,d.Size,d.Pivot,p.FlipX,p.FlipY,p.Rotation); Rect r=CellRect(b.x,b.y,b.width,b.height);
                if(!r.Overlaps(visible))continue;
                var unrotated=StructureSpace.ObjectBounds(position,d.Size,d.Pivot,p.FlipX,p.FlipY);
                var visual=CellRect(unrotated.x,unrotated.y,unrotated.width,unrotated.height);
                var matrix=GUI.matrix;var pivot=CellRect(position.x,position.y,0,0);GUIUtility.RotateAroundPivot(-p.Rotation,new Vector2(pivot.x,pivot.y));
                if(d.TrianglePlaceholder)
                {
                    Handles.BeginGUI();Handles.color=d.Sprite!=null&&d.Sprite.texture.isReadable?d.Sprite.texture.GetPixel((int)d.Sprite.rect.center.x,(int)d.Sprite.rect.center.y):Color.gray;
                    Handles.DrawAAConvexPolygon(new Vector3(visual.x,p.FlipY?visual.y:visual.yMax),new Vector3(visual.xMax,p.FlipY?visual.y:visual.yMax),new Vector3(visual.center.x,p.FlipY?visual.yMax:visual.y));Handles.EndGUI();
                }
                else DrawSprite(visual,d.Sprite,p.FlipX,p.FlipY);
                GUI.matrix=matrix;
                if(showBounds||i==selected) Outline(r,i==selected?Color.yellow:Color.cyan);
                if(showBounds&&d.Collision==ObjectCollision.Polygon&&d.Polygon.Length>=3)
                {
                    Handles.BeginGUI(); Handles.color=Color.green;
                    var points=new Vector3[d.Polygon.Length+1];
                    for(int k=0;k<d.Polygon.Length;k++) {var v=position+(Vector2)(Quaternion.Euler(0,0,p.Rotation)*(Vector3)Vector2.Scale(d.Polygon[k],new Vector2(p.FlipX?-1:1,p.FlipY?-1:1))); var pr=CellRect(v.x,v.y,0,0);points[k]=new Vector3(pr.x,pr.y);}
                    points[points.Length-1]=points[0]; Handles.DrawAAPolyLine(points); Handles.EndGUI();
                }
                if(i==selected) GUI.Label(new Rect(r.x,r.y-18,150,18),d.DisplayName,EditorStyles.whiteMiniLabel);
            }
            var anchor=CellRect(template.AnchorX,template.AnchorY,0,0);
            EditorGUI.DrawRect(new Rect(anchor.x-8,anchor.y-1,16,2),Color.red); EditorGUI.DrawRect(new Rect(anchor.x-1,anchor.y-8,2,16),Color.red);
            if(selection.width>0) Outline(CellRect(selection.x,selection.y,selection.width,selection.height),Color.yellow);
            if(dragging&&(tool==Tool.Rectangle||tool==Tool.Line||tool==Tool.Select)&&layer!=Layer.Objects) Outline(CellRect(Mathf.Min(start.x,end.x),Mathf.Min(start.y,end.y),Mathf.Abs(start.x-end.x)+1,Mathf.Abs(start.y-end.y)+1),Color.yellow);
            GUI.EndGroup();
            HandleCanvas(rect);
        }
        static void Outline(Rect r,Color c)
        {EditorGUI.DrawRect(new Rect(r.x,r.y,r.width,2),c);EditorGUI.DrawRect(new Rect(r.x,r.yMax-2,r.width,2),c);EditorGUI.DrawRect(new Rect(r.x,r.y,2,r.height),c);EditorGUI.DrawRect(new Rect(r.xMax-2,r.y,2,r.height),c);}

        void HandleCanvas(Rect rect)
        {
            var e=Event.current;
            if(!rect.Contains(e.mousePosition) && !dragging && !erasing)return;
            Vector2 p=Local(e.mousePosition,rect); var cell=new Vector2Int(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
            if(e.type==EventType.MouseMove) {status=$"格 ({cell.x}, {cell.y}) / 1格=1单位 / 32×32格每区块 / 64像素每格";Repaint();}
            if(e.type==EventType.ScrollWheel) {var old=p;zoom=Mathf.Clamp(zoom*Mathf.Pow(1.1f,-e.delta.y),4,96);pan=new Vector2(e.mousePosition.x-rect.x-old.x*zoom,e.mousePosition.y-rect.y-(template.Height-old.y)*zoom);e.Use();Repaint();return;}
            if(e.type==EventType.MouseDrag && (e.button==2 || e.alt)) {pan+=e.delta;e.Use();Repaint();return;}
            if(locked)return;
            if(e.type==EventType.MouseDown&&e.button==1&&!e.alt)
            {
                GUI.FocusControl(null); dragging=false; erasing=true; start=end=cell;
                Edit("Erase structure stroke"); EraseAt(cell,p); e.Use(); Repaint(); return;
            }
            if(erasing&&e.button==1&&(e.type==EventType.MouseDrag||e.type==EventType.MouseUp))
            {
                int steps=Mathf.Max(Mathf.Abs(cell.x-end.x),Mathf.Abs(cell.y-end.y));
                for(int i=0;i<=steps;i++)
                {var c=Vector2Int.RoundToInt(Vector2.Lerp(end,cell,steps==0?0:i/(float)steps));EraseAt(c,layer==Layer.Objects?p:c+Vector2.one*0.5f);}
                end=cell;if(e.type==EventType.MouseUp)erasing=false;
                EditorUtility.SetDirty(template);e.Use();Repaint();return;
            }
            if(e.type==EventType.MouseDown&&e.button==0&&!e.alt)
            {
                GUI.FocusControl(null); start=end=cell; dragging=true;
                if(layer==Layer.Objects)
                {
                    selected=-1;
                    for(int i=template.Objects.Length-1;i>=0;i--) {var o=template.Objects[i];var d=catalog.Object(o.DefinitionId);if(d!=null&&StructureSpace.ObjectBounds(o.Position,d.Size,d.Pivot,o.FlipX,o.FlipY,o.Rotation).Contains(p)){selected=i;break;}}
                    if(selected>=0) {Edit("Move structure object");moveStart=template.Objects[selected].Position-StructureSpace.Snap(p,snap);}
                    else if(tool!=Tool.Select) {Edit("Place structure object");var list=new List<StructureObjectPlacement>(template.Objects);list.Add(new StructureObjectPlacement{LocalId=ContentIdentity.NewId(),DefinitionId=objectId,Position=StructureSpace.Snap(p,snap)});template.Objects=list.ToArray();selected=list.Count-1;moveStart=Vector2.zero;}
                }
                else if(layer==Layer.Anchor) {Edit("Move anchor");template.AnchorX=Mathf.Clamp(cell.x,0,template.Width-1);template.AnchorY=Mathf.Clamp(cell.y,0,template.Height-1);dragging=false;}
                else if(tool==Tool.Eyedropper) {var c=template.GetCell(cell.x,cell.y);block=(BlockType)c.Block.typeId;wall=(WallType)c.Block.wallId;dragging=false;}
                else if(tool==Tool.Fill) {Edit("Fill structure");Fill(cell);dragging=false;}
                else if(tool==Tool.Pencil) {Edit("Paint structure stroke");Paint(cell);}
                e.Use();Repaint();
            }
            if(e.type==EventType.MouseDrag&&e.button==0&&dragging)
            {
                if(layer==Layer.Objects&&selected>=0&&selected<template.Objects.Length) template.Objects[selected].Position=StructureSpace.Snap(p,snap)+moveStart;
                else if(tool==Tool.Pencil) DrawLine(end,cell);
                end=cell;EditorUtility.SetDirty(template);e.Use();Repaint();
            }
            if(e.type==EventType.MouseUp&&e.button==0&&dragging)
            {
                end=cell;
                if(layer!=Layer.Objects && layer!=Layer.Anchor)
                {
                    if(tool==Tool.Rectangle) {Edit("Paint rectangle");for(int y=Mathf.Min(start.y,end.y);y<=Mathf.Max(start.y,end.y);y++)for(int x=Mathf.Min(start.x,end.x);x<=Mathf.Max(start.x,end.x);x++)Paint(new Vector2Int(x,y));}
                    if(tool==Tool.Line) {Edit("Paint line");DrawLine(start,end);}
                    if(tool==Tool.Select) selection=new RectInt(Mathf.Clamp(Mathf.Min(start.x,end.x),0,template.Width-1),Mathf.Clamp(Mathf.Min(start.y,end.y),0,template.Height-1),Mathf.Abs(start.x-end.x)+1,Mathf.Abs(start.y-end.y)+1);
                }
                dragging=false;e.Use();Repaint();
            }
        }
        public void Paint(Vector2Int p)
        {
            if((uint)p.x>=(uint)template.Width||(uint)p.y>=(uint)template.Height)return;
            int i=p.y*template.Width+p.x;var c=template.Cells[i];
            if(layer==Layer.Walls) {template.WallModes[i]=mode;c.Block.wallId=mode==StructureCellMode.Replace?(byte)wall:(byte)0;}
            else {c.Mode=mode;c.Block.typeId=mode==StructureCellMode.Replace?(ushort)block:(ushort)0;}
            template.Cells[i]=c;
        }
        void EraseAt(Vector2Int cell,Vector2 point)
        {
            if(layer==Layer.Objects)
            {
                for(int i=template.Objects.Length-1;i>=0;i--)
                {
                    var obj=template.Objects[i];var def=catalog.Object(obj.DefinitionId);
                    if(def!=null&&StructureSpace.ObjectBounds(obj.Position,def.Size,def.Pivot,obj.FlipX,obj.FlipY,obj.Rotation).Contains(point))
                    {var list=new List<StructureObjectPlacement>(template.Objects);list.RemoveAt(i);template.Objects=list.ToArray();selected=-1;break;}
                }
            }
            else if(layer==Layer.Blocks||layer==Layer.Walls)
            {
                var previous=mode;mode=StructureCellMode.Clear;Paint(cell);mode=previous;
            }
        }
        void ConfirmClear(Layer target)
        {
            if(template==null||locked)return;
            string label=target==Layer.Blocks?"物块":target==Layer.Walls?"墙体":"物件";
            if(!EditorUtility.DisplayDialog("清空"+label,"仅清空当前模板的所有"+label+"，其他图层不变。可撤销。","清空","取消"))return;
            ClearLayer(target);
        }
        void ClearLayer(Layer target)
        {
            Edit("Clear structure layer");
            if(target==Layer.Objects)template.Objects=Array.Empty<StructureObjectPlacement>();
            else for(int i=0;i<template.Cells.Length;i++)
            {
                var c=template.Cells[i];
                if(target==Layer.Blocks){c.Mode=StructureCellMode.Clear;c.Block.typeId=0;}
                else {template.WallModes[i]=StructureCellMode.Clear;c.Block.wallId=0;}
                template.Cells[i]=c;
            }
            Changed();
        }
        public void SetAnchorPreset(int horizontal,int vertical)
        {
            Edit("Set structure anchor preset");
            template.AnchorX=Mathf.RoundToInt((template.Width-1)*Mathf.Clamp(horizontal,0,2)/2f);
            template.AnchorY=Mathf.RoundToInt((template.Height-1)*Mathf.Clamp(vertical,0,2)/2f);
            Repaint();
        }
        void DrawLine(Vector2Int a,Vector2Int b)
        {int steps=Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y));for(int i=0;i<=steps;i++)Paint(Vector2Int.RoundToInt(Vector2.Lerp(a,b,steps==0?0:i/(float)steps)));}
        void Fill(Vector2Int p)
        {
            if((uint)p.x>=(uint)template.Width||(uint)p.y>=(uint)template.Height)return;
            int index=p.y*template.Width+p.x;var source=template.Cells[index];var sourceWall=template.WallModes[index];
            var visited=new HashSet<Vector2Int>();var queue=new Queue<Vector2Int>();queue.Enqueue(p);
            while(queue.Count>0)
            {
                var c=queue.Dequeue();if((uint)c.x>=(uint)template.Width||(uint)c.y>=(uint)template.Height||!visited.Add(c))continue;
                int i=c.y*template.Width+c.x;var current=template.Cells[i];
                if(layer==Layer.Walls ? template.WallModes[i]!=sourceWall||current.Block.wallId!=source.Block.wallId : current.Mode!=source.Mode||current.Block.typeId!=source.Block.typeId)continue;
                Paint(c);queue.Enqueue(c+Vector2Int.left);queue.Enqueue(c+Vector2Int.right);queue.Enqueue(c+Vector2Int.up);queue.Enqueue(c+Vector2Int.down);
            }
        }
        static StructureObjectPlacement Clone(StructureObjectPlacement p) => JsonUtility.FromJson<StructureObjectPlacement>(JsonUtility.ToJson(p));
        void Copy()
        {
            if(selection.width<=0)return;
            copiedWidth=Mathf.Min(selection.width,template.Width-selection.x);copiedHeight=Mathf.Min(selection.height,template.Height-selection.y);
            copied=new StructureCell[copiedWidth*copiedHeight];copiedWalls=new StructureCellMode[copied.Length];
            for(int y=0;y<copiedHeight;y++)for(int x=0;x<copiedWidth;x++) {int src=(selection.y+y)*template.Width+selection.x+x;copied[y*copiedWidth+x]=template.Cells[src];copiedWalls[y*copiedWidth+x]=template.WallModes[src];}
            var objects=new List<StructureObjectPlacement>();foreach(var o in template.Objects)if(selection.Contains(Vector2Int.FloorToInt(o.Position))){var c=Clone(o);c.Position-=new Vector2(selection.x,selection.y);objects.Add(c);}copiedObjects=objects.ToArray();status="已复制格子与区域内物件";
        }
        void Paste()
        {
            if(copied==null)return;Edit("Paste structure region");int ox=selection.x,oy=selection.y;
            for(int y=0;y<copiedHeight;y++)for(int x=0;x<copiedWidth;x++)if(ox+x<template.Width&&oy+y<template.Height){int i=(oy+y)*template.Width+ox+x;template.Cells[i]=copied[y*copiedWidth+x];template.WallModes[i]=copiedWalls[y*copiedWidth+x];}
            var list=new List<StructureObjectPlacement>(template.Objects);foreach(var o in copiedObjects){var c=Clone(o);c.LocalId=ContentIdentity.NewId();c.Position+=new Vector2(ox,oy);list.Add(c);}template.Objects=list.ToArray();
        }
        void RemoveObject() {if(selected<0||selected>=template.Objects.Length)return;Edit("Delete object");var list=new List<StructureObjectPlacement>(template.Objects);list.RemoveAt(selected);template.Objects=list.ToArray();selected=-1;}
        void Shortcuts()
        {
            var e=Event.current;if(e.type!=EventType.KeyDown||EditorGUIUtility.editingTextField)return;
            if(e.control&&e.keyCode==KeyCode.S){Defer(Save);e.Use();}
            if(e.control&&e.keyCode==KeyCode.C){Copy();e.Use();}
            if(e.control&&e.keyCode==KeyCode.V){Paste();e.Use();}
            if(selection.width>0 && (e.keyCode==KeyCode.LeftArrow||e.keyCode==KeyCode.RightArrow||e.keyCode==KeyCode.UpArrow||e.keyCode==KeyCode.DownArrow))
            {MoveRegion(e.keyCode==KeyCode.LeftArrow?-1:e.keyCode==KeyCode.RightArrow?1:0,e.keyCode==KeyCode.DownArrow?-1:e.keyCode==KeyCode.UpArrow?1:0);e.Use();}
            if(e.keyCode==KeyCode.Delete){if(layer==Layer.Objects)RemoveObject();else if(selection.width>0){Edit("Clear selection");var prev=mode;mode=StructureCellMode.Clear;for(int y=selection.y;y<selection.yMax;y++)for(int x=selection.x;x<selection.xMax;x++)Paint(new Vector2Int(x,y));mode=prev;}e.Use();}
        }
        void NewTemplate(bool duplicate)
        {
            if(duplicate&&template==null)return;
            string path=EditorUtility.SaveFilePanelInProject("结构模板",duplicate?template.name+" Copy":"New Structure","asset","选择模板保存位置","Assets/WorldContent/Structures/Templates");if(string.IsNullOrEmpty(path))return;
            var t=duplicate?Instantiate(template):CreateInstance<StructureTemplate>();
            t.TemplateId=ContentIdentity.NewId();if(!duplicate){t.Type=StructureType.Castle;t.Resize(32,20);t.Upgrade();}
            foreach(var o in t.Objects)o.LocalId=ContentIdentity.NewId();
            if(duplicate&&t.Placement!=null)
            {t.Placement=Instantiate(t.Placement);AssetDatabase.CreateAsset(t.Placement,"Assets/WorldContent/Structures/PlacementProfiles/"+t.TemplateId+".asset");}
            AssetDatabase.CreateAsset(t,path);SetTemplate(t);Save();
        }
        void Save()
        {
            if(template==null)return;
            Validate();if(issues.Exists(i=>i.Error)){status="校验存在错误，请先修复再保存。";return;}
            EditorUtility.SetDirty(template);AssetDatabase.SaveAssets();StructureAssetRegistry.Rebuild();status="已保存并更新运行时模板注册表";hasUnsavedChanges=false;
        }
        public override void SaveChanges(){Save();if(!hasUnsavedChanges)base.SaveChanges();}
        void MoveRegion(int dx,int dy)
        {
            int w=Mathf.Min(selection.width,template.Width-selection.x),h=Mathf.Min(selection.height,template.Height-selection.y);
            if(selection.x+dx<0||selection.y+dy<0||selection.x+dx+w>template.Width||selection.y+dy+h>template.Height)return;
            Edit("Move region");var cells=new StructureCell[w*h];var walls=new StructureCellMode[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=(selection.y+y)*template.Width+selection.x+x;cells[y*w+x]=template.Cells[i];walls[y*w+x]=template.WallModes[i];template.Cells[i]=new StructureCell{Mode=StructureCellMode.Clear};template.WallModes[i]=StructureCellMode.Clear;}
            foreach(var o in template.Objects)if(selection.Contains(Vector2Int.FloorToInt(o.Position)))o.Position+=new Vector2(dx,dy);
            selection.position+=new Vector2Int(dx,dy);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=(selection.y+y)*template.Width+selection.x+x;template.Cells[i]=cells[y*w+x];template.WallModes[i]=walls[y*w+x];}
        }
        void Validate() {if(template==null)return;issues=StructureAuthoringValidation.Issues(template,catalog);status=issues.Count==0?"校验通过":issues.Count+" 项校验提示，详见右侧。";Repaint();}
        void Preview() {if(template==null)return;try {Validate();if(issues.Exists(i=>i.Error))return;StructurePreviewBuilder.Show(template,seed,previewOrigin);}catch(Exception ex){status=ex.Message;Debug.LogException(ex);}}
    }
}
#endif
