using System;
using System.Collections;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>Free camera and editing harness, deliberately not a game player controller.</summary>
    [DefaultExecutionOrder(-1000)]
    public class FoundationDemo : MonoBehaviour
    {
        public RuntimeBootstrap World;
        public Camera ViewCamera;
        public WorldRuntimeConfig Configuration;
        public float Speed=35;
        public BlockType Brush=BlockType.Stone;
        string message="";
        bool smoke;
        void Awake()
        {
            smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"--foundation-smoke")>=0;
            if(smoke&&World!=null)World.OpenOnAwake=false;
        }
        IEnumerator Start()
        {
            smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"--foundation-smoke")>=0;
            if(!smoke)yield break;
            // Standalone smoke uses a separate disposable world, never the demo save.
            yield return null;
            string id="verification.player."+Guid.NewGuid().ToString("N");
            try
            {
                World.OpenWorld(Configuration,id,73219,ViewCamera.transform);
                if(!World.IsOpen)throw new Exception(World.LastError);
                var chunk=new ChunkCoordinate(0,-1);var cell=new BlockCoordinate(2,-2);
                World.Pipeline.GenerateSync(chunk);World.Data.SetBlock(cell,BlockData.Create(BlockType.GoldOre));
                World.SaveWorld();World.CloseWorld();World.OpenWorld(Configuration,id,73219,ViewCamera.transform);
                if(!World.IsOpen)throw new Exception(World.LastError);
                World.Pipeline.GenerateSync(chunk);
                if(!World.Data.TryGetBlock(cell,out var block)||block.Type!=BlockType.GoldOre)throw new Exception("Player edit round trip failed.");
                World.CloseWorld();
                string path=System.IO.Path.GetDirectoryName(WorldSavePaths.PathFor(id,"session.dat"));
                if(System.IO.Directory.Exists(path))System.IO.Directory.Delete(path,true);
                Debug.Log("[FoundationPlayerSmoke] PASS: open, edit, save, close, reopen, restore.");
                Application.Quit(0);
            }
            catch(Exception ex){Debug.LogException(ex);Application.Quit(1);}
        }
        void Update()
        {
            if(smoke)return;
            if(ViewCamera==null||World==null)return;
            var delta=new Vector3(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"),0);
            ViewCamera.transform.position+=delta*Speed*Time.unscaledDeltaTime*(Input.GetKey(KeyCode.LeftShift)?3:1);
            if(World.IsOpen)
            {
                var p=ViewCamera.transform.position;var b=World.Data.Bounds;
                p.x=Mathf.Clamp(p.x,b.WorldMinX,b.WorldMaxX-World.Settings.TileSize);p.y=Mathf.Clamp(p.y,b.WorldMinY,b.WorldMaxY-World.Settings.TileSize);ViewCamera.transform.position=p;
            }
            ViewCamera.orthographicSize=Mathf.Clamp(ViewCamera.orthographicSize-Input.mouseScrollDelta.y*2,4,100);
            if(!World.IsOpen)return;
            if(Input.GetKeyDown(KeyCode.F5))Run(()=>World.SaveWorld());
            Vector3 mouse=Input.mousePosition;
            if(mouse.x<460&&mouse.y>Screen.height-180)return;
            Vector2 point=ViewCamera.ScreenToWorldPoint(mouse);
            var cell=new BlockCoordinate(Mathf.FloorToInt(point.x/World.Settings.TileSize),Mathf.FloorToInt(point.y/World.Settings.TileSize));
            if(Input.GetKeyDown(KeyCode.E))
            {
                var hits=Physics2D.OverlapPointAll(point);
                foreach(var hit in hits)
                {
                    var obj=hit.GetComponentInParent<StructureObjectView>();if(obj==null)continue;
                    obj.Interact();message="Interacted with "+obj.name;break;
                }
            }
            if((Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))&&World.Data.TryGetBlock(cell,out var old))
            {
                old.typeId=Input.GetMouseButtonDown(0)?(ushort)0:(ushort)Brush;
                Run(()=>World.Data.SetBlock(cell,old));
            }
        }
        void Run(Action action){try{action();message="OK";}catch(Exception ex){message=ex.Message;Debug.LogException(ex);}}
        void OnGUI()
        {
            if(World==null)return;
            GUILayout.BeginArea(new Rect(10,10,440,170),GUI.skin.box);
            GUILayout.Label("RandomMap Foundation Demo");
            GUILayout.Label("WASD / arrows: move | Shift: fast | wheel: zoom");
            GUILayout.Label("Left: dig | Right: place stone | E: interact | F5: save");
            GUILayout.Label(World.IsOpen?$"{World.WorldId} | loaded {World.Data.LoadedChunkCount} | views {World.GetComponent<ChunkViewManager>()?.ViewCount}":"World closed");
            using(new GUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Save")&&World.IsOpen)Run(World.SaveWorld);
                if(GUILayout.Button("Close")&&World.IsOpen)Run(()=>World.CloseWorld());
                if(GUILayout.Button("Reopen")&&!World.IsOpen)Run(World.OpenWorld);
            }
            GUILayout.Label(World.LastError??message);
            GUILayout.EndArea();
        }
    }
}
