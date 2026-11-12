using System;
using UnityEngine;

namespace RandomMap.Runtime
{
    public static class WorldRenderMaterial
    {
        public static Material Create(Texture texture,string name)
        {
            var reference=Resources.Load<Material>("WorldContent/WorldMaterial");
            var shader=reference!=null?reference.shader:Shader.Find("RandomMap/WorldUnlit");
            if(shader==null)throw new InvalidOperationException("WorldUnlit shader missing");
            var material=new Material(shader){name=name,mainTexture=texture};return material;
        }
    }
}
