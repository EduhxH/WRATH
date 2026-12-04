using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Wrath.Levels
{
    /// <summary>
    /// Junta renderers parados em poucas malhas: uma por (material, modo de sombra, grupo). Centenas de peças viram
    /// poucos desenhos por frame. Os colliders ficam nos objetos originais.
    /// </summary>
    public static class MeshCombine
    {
        /// <summary>
        /// Combina os renderers dentro de root (as malhas novas ficam como filhas de root).
        /// group (opcional) separa em grupos, por exemplo faixas de distância que precisam voltar a ser peças depois.
        /// destroyOriginals = apaga os renderers originais; senão só os desliga (para religar depois).
        /// </summary>
        public static List<(MeshRenderer renderer, int group)> Combine(Transform root, IList<MeshRenderer> renderers, bool destroyOriginals,
                                                                       Action<Object> track, Func<MeshRenderer, int> group = null)
        {
            var groups = new Dictionary<(Material, ShadowCastingMode, int), List<CombineInstance>>();
            Matrix4x4 toLocal = root.worldToLocalMatrix;
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.sharedMaterial == null) continue;
                var key = (r.sharedMaterial, r.shadowCastingMode, group != null ? group(r) : 0);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 0, transform = toLocal * r.localToWorldMatrix });
            }

            var result = new List<(MeshRenderer, int)>();
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = "Combined_" + kv.Key.Item1.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true, false);
                track?.Invoke(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Item1;
                mr.shadowCastingMode = kv.Key.Item2;
                result.Add((mr, kv.Key.Item3));
            }

            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!destroyOriginals) { r.enabled = false; continue; }
                var go = r.gameObject;
                bool keep = go.GetComponent<Collider>() != null || go.transform.childCount > 0 || go.GetComponents<Component>().Length > 3;
                if (keep)
                {
                    Object.Destroy(r);
                    Object.Destroy(go.GetComponent<MeshFilter>());
                }
                else Object.Destroy(go);
            }
            return result;
        }
    }
}
