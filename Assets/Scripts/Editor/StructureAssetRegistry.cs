#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RandomMap.Core;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public static class StructureAssetRegistry
    {
        public static bool IsRuntimeTemplatePath(string path)=>!path.StartsWith("Assets/LocalContent/",StringComparison.OrdinalIgnoreCase);
        [MenuItem("Tools/RandomMap/Upgrade and Validate Templates")]
        public static void Rebuild()
        {
            var templates = new List<StructureTemplate>();
            var ids = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:StructureTemplate"))
            {
                string assetPath=AssetDatabase.GUIDToAssetPath(guid);
                if(!IsRuntimeTemplatePath(assetPath))continue;
                var t = AssetDatabase.LoadAssetAtPath<StructureTemplate>(assetPath);
                t.Upgrade();
                if (!ids.Add(t.TemplateId)) throw new InvalidOperationException("重复模板 ID: " + t.name + ". 请使用编辑器的复制模板功能。");
                if (!t.TryValidate(out var error)) throw new InvalidOperationException(t.name + ": " + error);
                var localIds = new HashSet<string>();
                foreach (var o in t.Objects)
                    if (!localIds.Add(o.LocalId)) throw new InvalidOperationException(t.name + " 物件 ID 重复");
                if (t.Placement == null)
                {
                    string p = "Assets/WorldContent/Structures/PlacementProfiles/" + t.TemplateId + ".asset";
                    var profile = ScriptableObject.CreateInstance<StructurePlacementProfile>();
                    profile.Surface = t.Type != StructureType.Dungeon;
                    profile.Priority = profile.Surface ? 100 : 110;
                    AssetDatabase.CreateAsset(profile, p);
                    t.Placement = profile;
                }
                EditorUtility.SetDirty(t); templates.Add(t);
            }
            templates.Sort((a,b) => string.CompareOrdinal(a.TemplateId,b.TemplateId));
            const string path = "Assets/Resources/WorldContent/TemplateSet.asset";
            var set = AssetDatabase.LoadAssetAtPath<StructureTemplateSet>(path);
            if (set == null) { set = ScriptableObject.CreateInstance<StructureTemplateSet>(); AssetDatabase.CreateAsset(set,path); }
            set.Templates = templates.ToArray(); EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
            Debug.Log("[StructureEditor] 校验与升级完成: " + templates.Count + " 个模板。");
        }
    }
}
#endif
