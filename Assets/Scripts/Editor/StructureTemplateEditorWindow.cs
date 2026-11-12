#if UNITY_EDITOR
using RandomMap.Core;
using RandomMap.Generation.Structure;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public class StructureTemplateEditorWindow : EditorWindow
    {
        StructureTemplate template;
        StructureCellMode mode = StructureCellMode.Replace;
        BlockType block = BlockType.StoneBrick;
        WallType wall = WallType.None;
        Vector2 scroll;

        [MenuItem("Tools/RandomMap/Structure Painter")]
        static void Open() => StructureEditorWindow.Open();

        [MenuItem("Tools/RandomMap/Create Sample Structures")]
        public static void CreateSamples()
        {
            const string root = "Assets/Resources";
            if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(root + "/Structures")) AssetDatabase.CreateFolder(root, "Structures");
            foreach (var type in new[] { StructureType.Castle, StructureType.Dungeon })
            {
                string path = root + "/Structures/" + type + ".asset";
                if (AssetDatabase.LoadAssetAtPath<StructureTemplate>(path) != null) continue;
                var asset = StructureTemplateLibrary.CreateSample(type);
                AssetDatabase.CreateAsset(asset, path);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        void OnGUI()
        {
            template = (StructureTemplate)EditorGUILayout.ObjectField("Template", template, typeof(StructureTemplate), false);
            if (template == null)
            {
                if (GUILayout.Button("Create sample castle and dungeon")) CreateSamples();
                return;
            }
            EditorGUI.BeginChangeCheck();
            var type = (StructureType)EditorGUILayout.EnumPopup("Type", template.Type);
            int width = EditorGUILayout.IntField("Width", template.Width);
            int height = EditorGUILayout.IntField("Height", template.Height);
            int anchorX = EditorGUILayout.IntField("Anchor X", template.AnchorX);
            int anchorY = EditorGUILayout.IntField("Anchor Y", template.AnchorY);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(template, "Edit structure size");
                template.Resize(Mathf.Clamp(width, 1, 256), Mathf.Clamp(height, 1, 256));
                template.Type = type;
                template.AnchorX = Mathf.Clamp(anchorX, 0, template.Width - 1);
                template.AnchorY = Mathf.Clamp(anchorY, 0, template.Height - 1);
                EditorUtility.SetDirty(template);
            }
            if (!template.TryValidate(out var validationError))
                EditorGUILayout.HelpBox(validationError, MessageType.Error);
            mode = (StructureCellMode)EditorGUILayout.EnumPopup("Brush mode", mode);
            block = (BlockType)EditorGUILayout.EnumPopup("Block", block);
            wall = (WallType)EditorGUILayout.EnumPopup("Wall", wall);
            EditorGUILayout.HelpBox("Keep: leave terrain. Clear: remove block and wall. Replace: write block and wall. Click a cell to paint.", MessageType.Info);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int y = template.Height - 1; y >= 0; y--)
            {
                EditorGUILayout.BeginHorizontal();
                for (int x = 0; x < template.Width; x++)
                {
                    var cell = template.GetCell(x, y);
                    string label = cell.Mode == StructureCellMode.Keep ? "·" : cell.Mode == StructureCellMode.Clear ? " " : cell.Block.typeId == 0 ? "○" : "■";
                    Color previous = GUI.backgroundColor;
                    GUI.backgroundColor = cell.Mode == StructureCellMode.Keep ? Color.gray : cell.Mode == StructureCellMode.Clear ? Color.white : cell.Block.typeId == 0 ? Color.cyan : Color.yellow;
                    if (GUILayout.Button(label, GUILayout.Width(22), GUILayout.Height(22)))
                    {
                        Undo.RecordObject(template, "Paint structure cell");
                        template.Cells[y * template.Width + x] = new StructureCell
                        {
                            Mode = mode,
                            Block = BlockData.CreateWithWall(block, wall)
                        };
                        EditorUtility.SetDirty(template);
                    }
                    GUI.backgroundColor = previous;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
