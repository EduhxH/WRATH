using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// Corpo dos goblins servos do Anjo: carrega Resources/Models/&lt;modelo&gt;.glb (gerados por
    /// ArtSource/goblins/build_goblins.py), acha os nós pelo nome e o código gira os nós (os modelos não têm esqueleto).
    /// Nós: Pelvis, Leg_L/R, Spine, Head, Eyes, Arm_L/R e os extras de cada modelo (Spear, Cleaver, Censer, Palm,
    /// Mitre, Halo, Stuck_1..3). Sem o .glb monta um boneco de cápsula para o jogo não quebrar.
    /// </summary>
    public class GoblinRig
    {
        public Transform Visual, Pelvis, Spine, Head, Eyes, ArmL, ArmR, LegL, LegR;
        Renderer[] eyeRenderers;
        readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static readonly Color Gold = new Color(1f, 0.72f, 0.25f);

        public static GoblinRig Build(Transform owner, string model, float fallbackHeight)
        {
            var rig = new GoblinRig();
            var prefab = Resources.Load<GameObject>("Models/" + model);
            if (prefab != null)
            {
                rig.Visual = Object.Instantiate(prefab, owner, false).transform;
                foreach (var c in rig.Visual.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            }
            else
            {
                Debug.LogWarning("[WRATH] Models/" + model + ".glb não encontrado: goblin de cápsula.");
                rig.Visual = new GameObject("Fallback").transform;
                rig.Visual.SetParent(owner, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(rig.Visual, false);
                body.transform.localPosition = new Vector3(0f, fallbackHeight * 0.5f, 0f);
                body.transform.localScale = new Vector3(fallbackHeight * 0.4f, fallbackHeight * 0.5f, fallbackHeight * 0.4f);
                body.GetComponent<Renderer>().sharedMaterial = WrathMaterials.Get(WrathMaterials.HuskFlesh);
            }
            rig.Visual.name = "Visual";
            rig.Pelvis = rig.Find("Pelvis");
            rig.Spine = rig.Find("Spine");
            rig.Head = rig.Find("Head");
            rig.Eyes = rig.Find("Eyes");
            rig.ArmL = rig.Find("Arm_L");
            rig.ArmR = rig.Find("Arm_R");
            rig.LegL = rig.Find("Leg_L");
            rig.LegR = rig.Find("Leg_R");
            rig.eyeRenderers = rig.Eyes != null ? rig.Eyes.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            return rig;
        }

        /// <summary>Procura um nó pelo nome em toda a hierarquia do modelo (null se não existir).</summary>
        public Transform Find(string name) => FindDeep(Visual, name);

        static Transform FindDeep(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Brilho dos olhos (1 = normal). Mais forte = aviso de ataque ou bênção.</summary>
        public void SetEyes(float intensity, Color color)
        {
            Color c = color * (2f * intensity);
            mpb.SetColor(EmissionId, c);
            mpb.SetColor(BaseColorId, color);
            foreach (var r in eyeRenderers) if (r != null) r.SetPropertyBlock(mpb);
        }

        public static void Pose(Transform t, float pitch, float yaw = 0f, float roll = 0f)
        {
            if (t != null) t.localRotation = Quaternion.Euler(pitch, yaw, roll);
        }

        /// <summary>Passada: pernas e braços balançam em oposição; amount 0..1.</summary>
        public void Walk(float phase, float amount, float legDeg, float armDeg)
        {
            float s = Mathf.Sin(phase) * amount;
            Pose(LegL, s * legDeg);
            Pose(LegR, -s * legDeg);
            Pose(ArmL, -s * armDeg);
            Pose(ArmR, s * armDeg);
        }
    }
}
