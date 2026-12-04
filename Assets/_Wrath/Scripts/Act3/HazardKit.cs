using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.Act3
{
    /// <summary>
    /// Peças dos perigos novos. Só usa materiais que já existem salvos (a build não perde variantes de shader):
    /// HolyGlow (aditivo, cor por MaterialPropertyBlock), HolyOrb e o mármore do Ato 3, com as malhas do AngelFX.
    /// Ouro pálido = o poder do anjo (perigos novos); brasa = o chão corrompido (obstáculos do caminho).
    /// </summary>
    public static class HazardKit
    {
        public static readonly Color Gold = new Color(2.4f, 1.85f, 1f, 1f);
        public static readonly Color Pale = new Color(1.4f, 1.3f, 1.05f, 1f);

        /// <summary>Pool do ChunkSpawner: cria um perigo novo (inativo) do tipo pedido.</summary>
        public static ChaseHazard Build(HazardKind kind, Transform parent)
        {
            switch (kind)
            {
                case HazardKind.Barrier: return DestructibleBarrier.Create(parent);
                case HazardKind.LowGravity:
                case HazardKind.Invert: return GravityFlipZone.Create(kind, parent);
                default: return SweepingLaserHazard.Create(kind, parent);
            }
        }

        /// <summary>Raiz de um perigo: inativa até o Place.</summary>
        public static T Root<T>(string name, HazardKind kind, Transform parent) where T : ChaseHazard
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<T>();
            h.kind = kind;
            return h;
        }

        /// <summary>Luz aditiva (HolyGlow). Quad no plano XY (de frente para o jogador); anel e disco no plano XZ.</summary>
        public static MeshRenderer Glow(string name, Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var r = AngelFX.MeshObject(name, mesh, WrathMaterials.HolyGlow, parent);
            r.transform.localPosition = pos;
            r.transform.localRotation = Quaternion.Euler(euler);
            r.transform.localScale = scale;
            return r;
        }

        /// <summary>Esfera brilhante (HolyOrb). A malha tem raio 1: escala = raio.</summary>
        public static MeshRenderer Orb(string name, Transform parent, Vector3 pos, float radius)
        {
            var r = AngelFX.MeshObject(name, AngelFX.Sphere, WrathMaterials.HolyOrb, parent);
            r.transform.localPosition = pos;
            r.transform.localScale = Vector3.one * radius;
            return r;
        }

        /// <summary>Pedra de mármore (malha low-poly do AngelFX, raio 1).</summary>
        public static MeshRenderer Rock(string name, Transform parent, Vector3 pos, float radius, bool octahedron = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * radius;
            go.AddComponent<MeshFilter>().sharedMesh = octahedron ? AngelFX.Octahedron : AngelFX.Sphere;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = TempleKit.Mat(TempleKit.Marble);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Bloco de mármore (viga, postes dos lasers).</summary>
        public static MeshRenderer Stone(string name, Transform parent, Vector3 center, Vector3 size)
        {
            var b = new MeshBuilder();
            b.Box(TempleKit.Mat(TempleKit.Marble), center, size, 0.5f);
            return b.Emit(parent, name, true);
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
