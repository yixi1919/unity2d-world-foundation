#if UNITY_EDITOR
using RandomMap.Core;
using RandomMap.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RandomMap.Editor
{
    public static class StructurePreviewBuilder
    {
        public const string ScenePath="Assets/WorldContent/StructurePreview.unity";
        public static void Show(StructureTemplate template,int seed,Vector2Int? origin=null)
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("退出 Play Mode 后创建预览。");
            var existing=SceneManager.GetSceneByPath(ScenePath);
            if(existing.IsValid()&&existing.isLoaded)EditorSceneManager.CloseScene(existing,true);
            var original=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var root=new GameObject("Structure Preview");root.layer=31;var runtime=root.AddComponent<StructurePreviewRuntime>();
            runtime.Template=template;runtime.Seed=seed;runtime.Atlas=AssetDatabase.LoadAssetAtPath<TileAtlasConfig>("Assets/Config/TileAtlasConfig.asset");
            if(origin.HasValue)runtime.Origin=origin.Value;
            var camera=new GameObject("Structure Preview Camera").AddComponent<Camera>();camera.orthographic=true;
            var snapshot=template.Snapshot();var size=snapshot.VisualMax-snapshot.VisualMin;
            var center=(Vector2)runtime.Origin+(snapshot.VisualMax+snapshot.VisualMin)*0.5f;
            camera.orthographicSize=Mathf.Max(size.y*0.6f,size.x*0.35f);
            camera.transform.position=new Vector3(center.x,center.y,-10);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(0.15f,0.19f,0.25f);
            camera.depth=10;
            camera.cullingMask=1<<31;
            var light=new GameObject("Preview Light").AddComponent<Light>();light.type=LightType.Directional;
            EditorSceneManager.SaveScene(scene,ScenePath);
            runtime.Build();Selection.activeGameObject=root;
            if(original.IsValid())SceneManager.SetActiveScene(original);
            SceneView.lastActiveSceneView?.Frame(new Bounds(camera.transform.position+Vector3.forward*10,new Vector3(template.Width,template.Height,1)),false);
        }
    }
}
#endif
