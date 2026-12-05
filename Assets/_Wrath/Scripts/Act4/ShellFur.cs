using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Act4
{
    /// <summary>
    /// Pelo de tinta arrepiada em "conchas e aletas" (Shells & Fins, a técnica do ShellFurGodot do Arnklit) para as zonas
    /// agarráveis do Colosso. Monta uma malha só: N camadas (conchas) da mesma superfície + aletas em pé ao longo de
    /// linhas da superfície; o shader WRATH/InkFur afasta cada camada pela normal, corta os fios e dobra com gravidade,
    /// vento e a mola daqui.
    /// Mola: o centro do pelo é seguido no mundo; a aceleração dele empurra um deslocamento que volta como uma mola
    /// amortecida (o pelo atrasa e balança quando o braço sacode ou vira) e vai para _FurPhysics por MaterialPropertyBlock.
    /// A gravidade é no mundo: com o braço de cabeça para baixo o pelo pende para baixo.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ShellFur : MonoBehaviour
    {
        [Tooltip("Camadas de conchas (mais = fios mais lisos, mais custo).")]
        [Range(4, 32)] public int layers = 16;
        [Header("Mola")]
        public float stiffness = 30f;
        public float damping = 6f;
        [Tooltip("Quanto a aceleração do braço dobra o pelo.")]
        public float inertia = 0.6f;
        public float maxOffset = 1.4f;

        static readonly int PhysicsId = Shader.PropertyToID("_FurPhysics");
        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        Vector3 centerLocal, lastPos, lastVel, offset, offsetVel;
        bool tracking;

        /// <summary>
        /// Faixa de pelo numa superfície cilíndrica (eixo Z local do 'parent', de zStart a zEnd), centrada na direção
        /// local 'around' (perpendicular a Z), cobrindo ±halfAngle graus. radius = raio da superfície.
        /// </summary>
        public static ShellFur Band(Transform parent, string name, float radius, float zStart, float zEnd, float halfAngle,
                                    Vector3 around, float length, float density, int layers = 16)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var fur = go.AddComponent<ShellFur>();
            fur.layers = layers;
            var mesh = BuildBand(radius, zStart, zEnd, halfAngle, around, length, layers);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = AbyssKit.Mat(AbyssKit.Fur);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            fur.centerLocal = around.normalized * radius + new Vector3(0f, 0f, (zStart + zEnd) * 0.5f);
            fur.mpb = new MaterialPropertyBlock();
            fur.mr = r;
            r.GetPropertyBlock(fur.mpb);
            fur.mpb.SetFloat("_FurLength", length);
            fur.mpb.SetFloat("_Density", density);
            fur.mpb.SetVector(PhysicsId, Vector4.zero);
            r.SetPropertyBlock(fur.mpb);
            return fur;
        }

        /// <summary>
        /// Placa de pelo plana (parede escalável): retângulo no plano XY local de 'parent' em 'localPos' (centro da
        /// base), normal = +Z da rotação 'localRot', largura × altura em metros.
        /// </summary>
        public static ShellFur Patch(Transform parent, string name, Vector3 localPos, Quaternion localRot, float width, float height,
                                     float length, float density, int layers = 14)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var fur = go.AddComponent<ShellFur>();
            fur.layers = layers;
            go.GetComponent<MeshFilter>().sharedMesh = BuildPatch(width, height, length, layers);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = AbyssKit.Mat(AbyssKit.Fur);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            fur.centerLocal = new Vector3(0f, height * 0.5f, 0f);
            fur.mpb = new MaterialPropertyBlock();
            fur.mr = r;
            r.GetPropertyBlock(fur.mpb);
            fur.mpb.SetFloat("_FurLength", length);
            fur.mpb.SetFloat("_Density", density);
            fur.mpb.SetVector(PhysicsId, Vector4.zero);
            r.SetPropertyBlock(fur.mpb);
            return fur;
        }

        static Mesh BuildPatch(float width, float height, float length, int layers)
        {
            int nx = Mathf.Max(2, Mathf.CeilToInt(width / 0.5f));
            int ny = Mathf.Max(2, Mathf.CeilToInt(height / 0.5f));
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var uv2 = new List<Vector3>();
            var tri = new List<int>();
            for (int l = 0; l < layers; l++)
            {
                float L = layers > 1 ? (float)l / (layers - 1) : 0f;
                int start = v.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, (float)i / nx);
                        float y = Mathf.Lerp(0f, height, (float)j / ny);
                        v.Add(new Vector3(x, y, 0f));
                        n.Add(Vector3.forward);
                        uv0.Add(new Vector2(x, y));
                        uv1.Add(new Vector2(L, 0f));
                        uv2.Add(Vector3.zero);
                    }
                int row = nx + 1;
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a0 = start + j * row + i, b0 = a0 + row;
                        tri.Add(a0); tri.Add(b0); tri.Add(a0 + 1);
                        tri.Add(a0 + 1); tri.Add(b0); tri.Add(b0 + 1);
                    }
            }
            // aletas horizontais (silhueta vista de cima/de baixo) e verticais (vista de lado)
            for (int j = 0; j <= ny; j += 2)
            {
                float y = Mathf.Lerp(0f, height, (float)j / ny);
                AddFin(v, n, uv0, uv1, uv2, tri, new Vector3(-width * 0.5f, y, 0f), new Vector3(width * 0.5f, y, 0f), Vector3.forward, Vector3.forward, Vector3.up, 0f, width);
            }
            for (int i = 0; i <= nx; i += 2)
            {
                float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, (float)i / nx);
                AddFin(v, n, uv0, uv1, uv2, tri, new Vector3(x, 0f, 0f), new Vector3(x, height, 0f), Vector3.forward, Vector3.forward, Vector3.right, 0f, height);
            }
            var mesh = new Mesh { name = "Act4_FurPatch" };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(length * 2.5f + 1f);
            mesh.bounds = b;
            return mesh;
        }

        static Mesh BuildBand(float radius, float z0, float z1, float halfAngle, Vector3 around, float length, int layers)
        {
            Vector3 up = around.normalized;
            Vector3 side = Vector3.Cross(Vector3.forward, up).normalized;   // direção tangente em ângulo 0
            float arc = Mathf.Deg2Rad * halfAngle * 2f * radius;
            int nz = Mathf.Max(2, Mathf.CeilToInt((z1 - z0) / 0.4f));
            int na = Mathf.Max(2, Mathf.CeilToInt(arc / 0.4f));
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var uv2 = new List<Vector3>();
            var tri = new List<int>();

            Vector3 Normal(float a)   // a em radianos a partir do centro da faixa
            {
                return (up * Mathf.Cos(a) + side * Mathf.Sin(a)).normalized;
            }

            // conchas
            for (int l = 0; l < layers; l++)
            {
                float L = layers > 1 ? (float)l / (layers - 1) : 0f;
                int start = v.Count;
                for (int j = 0; j <= na; j++)
                {
                    float a = Mathf.Lerp(-halfAngle, halfAngle, (float)j / na) * Mathf.Deg2Rad;
                    Vector3 nn = Normal(a);
                    for (int i = 0; i <= nz; i++)
                    {
                        float z = Mathf.Lerp(z0, z1, (float)i / nz);
                        v.Add(nn * radius + new Vector3(0f, 0f, z));
                        n.Add(nn);
                        uv0.Add(new Vector2(z, a * radius));
                        uv1.Add(new Vector2(L, 0f));
                        uv2.Add(Vector3.zero);
                    }
                }
                int row = nz + 1;
                for (int j = 0; j < na; j++)
                    for (int i = 0; i < nz; i++)
                    {
                        int a0 = start + j * row + i, b0 = a0 + row;
                        tri.Add(a0); tri.Add(a0 + 1); tri.Add(b0);
                        tri.Add(b0); tri.Add(a0 + 1); tri.Add(b0 + 1);
                    }
            }

            // aletas ao longo de Z (uma por coluna de ângulo): silhueta vista de lado
            for (int j = 0; j <= na; j++)
            {
                float a = Mathf.Lerp(-halfAngle, halfAngle, (float)j / na) * Mathf.Deg2Rad;
                Vector3 nn = Normal(a);
                Vector3 finN = Vector3.Cross(Vector3.forward, nn).normalized;
                AddFin(v, n, uv0, uv1, uv2, tri, nn * radius + new Vector3(0f, 0f, z0), nn * radius + new Vector3(0f, 0f, z1), nn, nn, finN, 0f, z1 - z0);
            }
            // aletas atravessadas (a cada 3 linhas): silhueta vista ao longo do braço
            for (int i = 0; i <= nz; i += 3)
            {
                float z = Mathf.Lerp(z0, z1, (float)i / nz);
                float u = 0f;
                for (int j = 0; j < na; j++)
                {
                    float a0 = Mathf.Lerp(-halfAngle, halfAngle, (float)j / na) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(-halfAngle, halfAngle, (float)(j + 1) / na) * Mathf.Deg2Rad;
                    Vector3 n0 = Normal(a0), n1 = Normal(a1);
                    Vector3 p0 = n0 * radius + new Vector3(0f, 0f, z), p1 = n1 * radius + new Vector3(0f, 0f, z);
                    float segLen = Vector3.Distance(p0, p1);
                    AddFin(v, n, uv0, uv1, uv2, tri, p0, p1, n0, n1, Vector3.forward, u, u + segLen);
                    u += segLen;
                }
            }

            var mesh = new Mesh { name = "Act4_FurBand" };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            b.Expand(length * 2.5f + 1f);   // o shader afasta e dobra os fios
            mesh.bounds = b;
            return mesh;
        }

        static void AddFin(List<Vector3> v, List<Vector3> n, List<Vector2> uv0, List<Vector2> uv1, List<Vector3> uv2, List<int> tri,
                           Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, Vector3 finN, float u0, float u1)
        {
            int k = v.Count;
            v.Add(p0); n.Add(n0); uv0.Add(new Vector2(u0, 0f)); uv1.Add(new Vector2(0f, 1f)); uv2.Add(finN);
            v.Add(p1); n.Add(n1); uv0.Add(new Vector2(u1, 0f)); uv1.Add(new Vector2(0f, 1f)); uv2.Add(finN);
            v.Add(p0); n.Add(n0); uv0.Add(new Vector2(u0, 1f)); uv1.Add(new Vector2(1f, 1f)); uv2.Add(finN);
            v.Add(p1); n.Add(n1); uv0.Add(new Vector2(u1, 1f)); uv1.Add(new Vector2(1f, 1f)); uv2.Add(finN);
            tri.Add(k); tri.Add(k + 2); tri.Add(k + 1);
            tri.Add(k + 1); tri.Add(k + 2); tri.Add(k + 3);
        }

        /// <summary>Esquece a velocidade (depois de teletransportes: sem chicotada no pelo).</summary>
        public void ResetSpring()
        {
            tracking = false;
            offset = offsetVel = Vector3.zero;
        }

        void LateUpdate()
        {
            if (mr == null || mpb == null) return;
            float dt = Time.deltaTime;
            if (dt <= 1e-5f) return;
            Vector3 p = transform.TransformPoint(centerLocal);
            if (!tracking)
            {
                tracking = true;
                lastPos = p;
                lastVel = Vector3.zero;
                return;
            }
            Vector3 vel = (p - lastPos) / dt;
            Vector3 acc = (vel - lastVel) / dt;
            lastPos = p;
            lastVel = vel;
            if (acc.sqrMagnitude > 600f * 600f) acc = Vector3.zero;   // teletransporte: ignora
            // mola amortecida: o pelo fica para trás da aceleração e volta balançando
            offsetVel += (-stiffness * offset - damping * offsetVel - acc * inertia) * dt;
            offset += offsetVel * dt;
            if (offset.sqrMagnitude > maxOffset * maxOffset) offset = offset.normalized * maxOffset;
            mr.GetPropertyBlock(mpb);
            mpb.SetVector(PhysicsId, offset);
            mr.SetPropertyBlock(mpb);
        }
    }
}
