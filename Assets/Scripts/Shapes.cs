using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WW3D
{
    /// <summary>Placeholder 3D art built from Unity primitives. One shared, instanced material per colour.</summary>
    public static class Shapes
    {
        static Material template;
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public static Material Mat(Color c)
        {
            if (materials.TryGetValue(c, out var m)) return m;
            if (template == null)
            {
                // Copy the built-in default material so the shader is always included in builds.
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                template = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            m = new Material(template) { color = c, enableInstancing = true };
            materials[c] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Color color,
                                      Vector3 localPos, Vector3 localScale, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>()); // clicks use a ground-plane raycast instead
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(color);
            if (!shadows)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        public static void SetColor(GameObject go, Color c) => go.GetComponent<Renderer>().sharedMaterial = Mat(c);
    }
}
