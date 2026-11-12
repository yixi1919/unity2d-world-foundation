using System;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>少量有独立行为的物件。状态独立于 GameObject 生命周期。</summary>
    public class StructureObjectView : MonoBehaviour
    {
        public StructureObjectState State { get; private set; }
        public StructureObjectDefinition Definition { get; private set; }
        StructureObjectStateStore store;
        SpriteRenderer image;
        Sprite closedSprite, openSprite;
        Collider2D collision;
        Mesh placeholderMesh;
        Material spriteMaterial;

        public void Initialize(StructureObjectDefinition definition, StructureObjectDefinition artwork,
            StructureObjectState state, StructureObjectStateStore save, bool flipX, bool flipY, float cellSize)
        {
            Definition = definition; State = state; store = save;
            var existing=GetComponentInChildren<SpriteRenderer>();
            var visual = existing!=null?existing.gameObject:new GameObject("Sprite");
            if(existing==null)visual.transform.SetParent(transform,false);
            visual.layer=gameObject.layer;
            image = existing!=null?existing:visual.AddComponent<SpriteRenderer>(); closedSprite = artwork.Sprite!=null?artwork.Sprite:image.sprite; openSprite = artwork.AlternateSprite;
            image.sprite = state.Open && openSprite != null ? openSprite : closedSprite;
            if(existing==null)
            {spriteMaterial=WorldRenderMaterial.Create(artwork.Sprite!=null?artwork.Sprite.texture:null,"Structure Sprite");image.sharedMaterial=spriteMaterial;}
            image.sortingOrder = definition.SortingOrder;
            if (image.sprite != null && existing==null)
            {
                var b = image.sprite.bounds;
                var signs=new Vector2(flipX?-1:1,flipY?-1:1);
                var scale=Vector2.Scale(new Vector2(definition.Size.x*cellSize/b.size.x,definition.Size.y*cellSize/b.size.y),signs);
                visual.transform.localScale = new Vector3(scale.x,scale.y,1);
                visual.transform.localPosition = (Vector3)(Vector2.Scale(Vector2.Scale(definition.Size,Vector2.one*0.5f-definition.Pivot)*cellSize,signs)-Vector2.Scale(b.center,scale));
            }
            if(existing==null&&definition.TrianglePlaceholder&&closedSprite!=null)
            {
                // 占位图用独立三角形网格裁出尖顶，避免运行时改写 Sprite 的缓存几何。
                image.enabled=false;
                var roof=new GameObject("Triangle Sprite");roof.layer=gameObject.layer;roof.transform.SetParent(transform,false);
                var size=definition.Size*cellSize;var offset=-Vector2.Scale(size,definition.Pivot);
                var signs=new Vector2(flipX?-1:1,flipY?-1:1);
                placeholderMesh=new Mesh{name="Roof Placeholder"};
                placeholderMesh.vertices=new[] {(Vector3)Vector2.Scale(offset,signs),(Vector3)Vector2.Scale(offset+new Vector2(size.x,0),signs),(Vector3)Vector2.Scale(offset+new Vector2(size.x*0.5f,size.y),signs)};
                var r=closedSprite.rect;float tw=closedSprite.texture.width,th=closedSprite.texture.height;
                placeholderMesh.uv=new[] {new Vector2(r.xMin/tw,r.yMin/th),new Vector2(r.xMax/tw,r.yMin/th),new Vector2(r.center.x/tw,r.yMax/th)};
                placeholderMesh.colors=new[]{Color.white,Color.white,Color.white};placeholderMesh.triangles=new[]{0,1,2};placeholderMesh.RecalculateBounds();
                roof.AddComponent<MeshFilter>().sharedMesh=placeholderMesh;var mr=roof.AddComponent<MeshRenderer>();mr.sharedMaterial=spriteMaterial;mr.sortingOrder=definition.SortingOrder;
            }
            collision=GetComponentInChildren<Collider2D>();
            if (collision==null&&definition.Collision == ObjectCollision.Polygon && definition.Polygon.Length >= 3)
            {
                var poly = gameObject.AddComponent<PolygonCollider2D>();
                var points = (Vector2[])definition.Polygon.Clone();
                for (int i = 0; i < points.Length; i++) points[i] = Vector2.Scale(points[i],new Vector2(flipX ? -cellSize : cellSize, flipY ? -cellSize : cellSize));
                poly.points = points; collision = poly;
            }
            else if (collision==null&&definition.Collision != ObjectCollision.None)
            {
                var box = gameObject.AddComponent<BoxCollider2D>(); box.size = definition.Size * cellSize;
                box.offset = Vector2.Scale(Vector2.Scale(definition.Size,Vector2.one * 0.5f - definition.Pivot),new Vector2(flipX?-1:1,flipY?-1:1)) * cellSize;
                box.isTrigger = definition.Collision == ObjectCollision.Trigger; collision = box;
                if (definition.Collision == ObjectCollision.OneWay)
                { box.usedByEffector = true; var effector = gameObject.AddComponent<PlatformEffector2D>(); effector.useOneWay = true; }
            }
            Refresh();
            if(Application.isPlaying&&artwork.Prefab!=null&&(definition.Kind==StructureObjectKind.EnemySpawn||definition.Kind==StructureObjectKind.BossSpawn))image.enabled=false;
        }
        public void Interact()
        {
            if (Definition.Kind != StructureObjectKind.Door && Definition.Kind != StructureObjectKind.Chest) return;
            State.Open = !State.Open; store.Save(); Refresh();
        }
        public string[] TakeAllItems()
        {
            if (Definition.Kind != StructureObjectKind.Chest) return Array.Empty<string>();
            var result = State.Items; State.Items = Array.Empty<string>(); State.Open = true; store.Save(); Refresh(); return result;
        }
        public void Break()
        {
            if (!Definition.Destructible) return;
            State.Destroyed = true; store.Save(); gameObject.SetActive(false);
        }
        public void MarkDefeated()
        { State.Defeated = true; State.Spawned = false; store.Save(); gameObject.SetActive(false); }
        void Refresh()
        {
            if (collision != null && Definition.Kind == StructureObjectKind.Door) collision.enabled = !State.Open;
            if (image != null)
            {
                image.sprite = State.Open && openSprite != null ? openSprite : closedSprite;
                image.color = State.Open ? new Color(1,1,1,0.45f) : Color.white;
            }
        }
        void OnDestroy()
        {
            if(placeholderMesh!=null) {if(Application.isPlaying)Destroy(placeholderMesh);else DestroyImmediate(placeholderMesh);}
            if(spriteMaterial!=null) {if(Application.isPlaying)Destroy(spriteMaterial);else DestroyImmediate(spriteMaterial);}
        }
    }
}
