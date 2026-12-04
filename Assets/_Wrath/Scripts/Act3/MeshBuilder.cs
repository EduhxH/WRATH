using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act3
{
    /// <summary>
    /// Junta quads, caixas e prismas numa malha só (uma submalha por material). Vértices não são compartilhados entre
    /// faces: sombreamento facetado, como no PS1. Cantos de quad sempre na ordem baixo-esq, cima-esq, cima-dir, baixo-dir
    /// vistos de frente (a face aponta para quem olha).
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> norms = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Material> mats = new List<Material>();
        readonly List<List<int>> tris = new List<List<int>>();

        public bool IsEmpty => verts.Count == 0;
        public Material[] Materials => mats.ToArray();

        List<int> Sub(Material m)
        {
            int i = mats.IndexOf(m);
            if (i < 0)
            {
                mats.Add(m);
                tris.Add(new List<int>());
                i = mats.Count - 1;
            }
            return tris[i];
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var t = Sub(m);
            int i = verts.Count;
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            n.Normalize();
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// <summary>Quad com UV 0..1 (a textura inteira).</summary>
        public void QuadUnit(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
            Quad(m, a, b, c, d, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));

        public void Triangle(Material m, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            var t = Sub(m);
            int i = verts.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>
        /// Caixa com as 6 faces para fora. uvScale = metros por repetição da textura (0 = cada face recebe a textura inteira).
        /// </summary>
        public void Box(Material m, Vector3 center, Vector3 size, float uvScale, Quaternion rot, bool bottom = true)
        {
            Vector3 e = size * 0.5f;
            Vector3 P(float sx, float sy, float sz) => center + rot * new Vector3(sx * e.x, sy * e.y, sz * e.z);
            // +X
            Face(m, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), uvScale);
            // -X
            Face(m, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), uvScale);
            // +Z
            Face(m, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), uvScale);
            // -Z
            Face(m, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), uvScale);
            // +Y
            Face(m, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), uvScale);
            // -Y
            if (bottom) Face(m, P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), P(-1, -1, -1), uvScale);
        }

        public void Box(Material m, Vector3 center, Vector3 size, float uvScale, bool bottom = true) =>
            Box(m, center, size, uvScale, Quaternion.identity, bottom);

        void Face(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uvScale)
        {
            if (uvScale <= 0f)
            {
                QuadUnit(m, a, b, c, d);
                return;
            }
            float w = Vector3.Distance(a, d) / uvScale, h = Vector3.Distance(a, b) / uvScale;
            Quad(m, a, b, c, d, new Vector2(0f, 0f), new Vector2(0f, h), new Vector2(w, h), new Vector2(w, 0f));
        }

        /// <summary>
        /// Prisma de 'sides' lados de 'from' até 'to' (raio r0 embaixo, r1 em cima). topJitter desloca cada vértice do
        /// topo ao longo do eixo (coluna quebrada). Faces laterais para fora.
        /// </summary>
        public void Prism(Material m, Vector3 from, Vector3 to, float r0, float r1, int sides, float uvScale,
                          float[] topJitter = null, bool capBottom = true, bool capTop = true, float twist = 0f)
        {
            Vector3 axis = to - from;
            float len = axis.magnitude;
            if (len < 1e-5f) return;
            axis /= len;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(u, axis);
            var bottomRing = new Vector3[sides];
            var topRing = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) / sides * Mathf.PI * 2f + twist;
                Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                bottomRing[i] = from + dir * r0;
                float j = topJitter != null && topJitter.Length > 0 ? topJitter[i % topJitter.Length] : 0f;
                topRing[i] = to + dir * r1 + axis * j;
            }
            float circ = Mathf.PI * (r0 + r1);
            float s = uvScale > 0f ? uvScale : 1f;
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                float u0 = (float)i / sides * circ / s, u1 = (float)(i + 1) / sides * circ / s;
                float h0 = Vector3.Dot(topRing[i] - bottomRing[i], axis) / s;
                float h1 = Vector3.Dot(topRing[n] - bottomRing[n], axis) / s;
                Quad(m, bottomRing[i], topRing[i], topRing[n], bottomRing[n],
                     new Vector2(u0, 0f), new Vector2(u0, h0), new Vector2(u1, h1), new Vector2(u1, 0f));
            }
            if (capTop)
            {
                Vector3 c = Vector3.zero;
                for (int i = 0; i < sides; i++) c += topRing[i];
                c /= sides;
                for (int i = 0; i < sides; i++)
                {
                    int n = (i + 1) % sides;
                    Triangle(m, c, topRing[n], topRing[i], new Vector2(0.5f, 0.5f), CapUV(topRing[n] - c, u, v, r1, s), CapUV(topRing[i] - c, u, v, r1, s));
                }
            }
            if (capBottom)
            {
                for (int i = 0; i < sides; i++)
                {
                    int n = (i + 1) % sides;
                    Triangle(m, from, bottomRing[i], bottomRing[n], new Vector2(0.5f, 0.5f), CapUV(bottomRing[i] - from, u, v, r0, s), CapUV(bottomRing[n] - from, u, v, r0, s));
                }
            }
        }

        static Vector2 CapUV(Vector3 d, Vector3 u, Vector3 v, float r, float s) =>
            new Vector2(0.5f + Vector3.Dot(d, u) / s, 0.5f + Vector3.Dot(d, v) / s);

        /// <summary>Losango alongado (ponta de lança, pena): duas pirâmides de 'sides' lados unidas na base.</summary>
        public void Spindle(Material m, Vector3 from, Vector3 to, float radius, float widest, int sides)
        {
            Vector3 axis = to - from;
            float len = axis.magnitude;
            if (len < 1e-5f) return;
            axis /= len;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(u, axis);
            Vector3 mid = from + axis * len * widest;
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) / sides * Mathf.PI * 2f;
                ring[i] = mid + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius;
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                Triangle(m, from, ring[i], ring[n], new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f));
                Triangle(m, to, ring[n], ring[i], new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f));
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Cria um filho com MeshFilter/MeshRenderer usando o que foi acumulado (sem sombras: luzes do corredor não projetam).</summary>
        public MeshRenderer Emit(Transform parent, string name, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = Materials;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }
    }
}
