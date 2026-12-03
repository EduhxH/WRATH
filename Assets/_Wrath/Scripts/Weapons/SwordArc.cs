using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Weapons
{
    /// <summary>
    /// Rastro do golpe da espada desenhado no espaço do viewmodel (acompanha a câmera,
    /// diferente do TrailRenderer que fica no espaço do mundo e "estica" quando o jogador corre).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SwordArc : MonoBehaviour
    {
        public float lifetime = 0.11f;
        public bool Emitting { get; set; }

        Transform baseT, tipT;
        Mesh mesh;
        readonly List<Vector3> bases = new List<Vector3>();
        readonly List<Vector3> tips = new List<Vector3>();
        readonly List<float> times = new List<float>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> tris = new List<int>();

        public void Setup(Transform baseTransform, Transform tipTransform, Material material)
        {
            baseT = baseTransform;
            tipT = tipTransform;
            mesh = new Mesh { name = "SwordArc" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (mesh == null) return;
            float now = Time.time;
            if (Emitting && baseT != null && tipT != null)
            {
                bases.Add(transform.InverseTransformPoint(baseT.position));
                tips.Add(transform.InverseTransformPoint(tipT.position));
                times.Add(now);
            }
            while (times.Count > 0 && now - times[0] > lifetime)
            {
                times.RemoveAt(0); bases.RemoveAt(0); tips.RemoveAt(0);
            }

            mesh.Clear();
            if (times.Count < 2) return;

            verts.Clear(); colors.Clear(); tris.Clear();
            for (int i = 0; i < times.Count; i++)
            {
                float a = 1f - (now - times[i]) / lifetime;
                verts.Add(Vector3.Lerp(bases[i], tips[i], 0.35f));
                verts.Add(tips[i]);
                colors.Add(new Color(1f, 0.9f, 0.7f, 0f));
                colors.Add(new Color(1f, 0.95f, 0.85f, a * 0.9f));
                if (i > 0)
                {
                    int v = i * 2;
                    tris.Add(v - 2); tris.Add(v - 1); tris.Add(v);
                    tris.Add(v); tris.Add(v - 1); tris.Add(v + 1);
                }
            }
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }
    }
}
