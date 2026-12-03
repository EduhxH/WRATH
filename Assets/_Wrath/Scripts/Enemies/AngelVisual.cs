using UnityEngine;
using Wrath.Core;

namespace Wrath.Enemies
{
    /// <summary>
    /// Corpo procedural do anjo caído (placeholder até o modelo 3D do time ficar pronto):
    /// rosto sem feições com uma fenda brilhante, auréola rachada, 2 asas de penas-lâmina e uma lança.
    /// Para trocar pelo modelo final: desative "buildPlaceholder" e mantenha os pontos HandR/SpearTip.
    /// </summary>
    public class AngelVisual : MonoBehaviour
    {
        public enum Pose { Idle, SpearRaise, Dive, ArmsUp, WingsSpread, Stagger, Dead }

        public bool buildPlaceholder = true;
        public float flapSpeed = 2.2f;

        public Pose CurrentPose { get; set; } = Pose.Idle;
        public Vector3 HandPosition => handR != null ? handR.position : transform.position;
        public Vector3 SpearTip => spearTip != null ? spearTip.position : transform.position + transform.forward * 2f;

        Transform root, head, wingL, wingR, armL, armR, handR, spearTip, haloPivot;
        LineRenderer halo;
        Light coreLight;
        Renderer[] feathers;
        Renderer faceSlit;
        float chargeTarget, charge;
        Color chargeColor = new Color(1f, 0.8f, 0.4f);
        float flashUntil;
        bool corrupted;
        float t;

        void Awake()
        {
            if (buildPlaceholder && transform.Find("AngelBody") == null) Build();
            else root = transform.Find("AngelBody");
        }

        void Build()
        {
            root = new GameObject("AngelBody").transform;
            root.SetParent(transform, false);

            // corpo + manto
            P(root, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(1.0f, 1.0f, 0.75f));
            P(root, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, -1.0f, 0f), Vector3.zero, new Vector3(1.25f, 1.1f, 1.0f));
            P(root, PrimitiveType.Cube, WrathMaterials.AngelCorruption, new Vector3(0f, 0.3f, 0.36f), new Vector3(0f, 0f, 8f), new Vector3(0.08f, 1.2f, 0.06f)); // rachadura no peito

            // cabeça sem rosto
            head = P(root, PrimitiveType.Sphere, WrathMaterials.AngelBody, new Vector3(0f, 1.35f, 0f), Vector3.zero, new Vector3(0.62f, 0.72f, 0.62f));
            faceSlit = P(head, PrimitiveType.Cube, WrathMaterials.Halo, new Vector3(0f, 0.05f, 0.46f), Vector3.zero, new Vector3(0.7f, 0.07f, 0.12f)).GetComponent<Renderer>();

            // auréola (rachada: falta um pedaço)
            haloPivot = new GameObject("HaloPivot").transform;
            haloPivot.SetParent(root, false);
            haloPivot.localPosition = new Vector3(0f, 2.0f, -0.15f);
            haloPivot.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            halo = haloPivot.gameObject.AddComponent<LineRenderer>();
            halo.useWorldSpace = false;
            halo.loop = false;
            halo.widthMultiplier = 0.09f;
            halo.sharedMaterial = WrathMaterials.Get(WrathMaterials.Halo);
            halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            const int seg = 28;
            halo.positionCount = seg;
            for (int i = 0; i < seg; i++)
            {
                float a = Mathf.Lerp(20f, 340f, i / (float)(seg - 1)) * Mathf.Deg2Rad;
                halo.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.55f, 0f, Mathf.Sin(a) * 0.55f));
            }

            // braços
            armL = Pivot(root, new Vector3(-0.68f, 0.75f, 0f));
            armR = Pivot(root, new Vector3(0.68f, 0.75f, 0f));
            P(armL, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, -0.6f, 0f), Vector3.zero, new Vector3(0.24f, 0.62f, 0.24f));
            P(armR, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, -0.6f, 0f), Vector3.zero, new Vector3(0.24f, 0.62f, 0.24f));
            handR = Pivot(armR, new Vector3(0f, -1.2f, 0f));

            // lança
            var spear = Pivot(handR, Vector3.zero);
            spear.localRotation = Quaternion.Euler(90f, 0f, 0f);
            P(spear, PrimitiveType.Cylinder, WrathMaterials.SwordHilt, new Vector3(0f, 0.6f, 0f), Vector3.zero, new Vector3(0.07f, 1.5f, 0.07f));
            P(spear, PrimitiveType.Cube, WrathMaterials.Halo, new Vector3(0f, 2.2f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.22f, 0.22f, 0.05f));
            spearTip = Pivot(spear, new Vector3(0f, 2.35f, 0f));

            // asas
            wingL = Pivot(root, new Vector3(-0.3f, 0.85f, -0.35f));
            wingR = Pivot(root, new Vector3(0.3f, 0.85f, -0.35f));
            feathers = new Renderer[12];
            BuildWing(wingL, -1f, 0);
            BuildWing(wingR, 1f, 6);

            // luz interna
            var lightGo = new GameObject("CoreLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0.6f);
            coreLight = lightGo.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.range = 14f;
            coreLight.intensity = 2f;
            coreLight.color = chargeColor;
            coreLight.shadows = LightShadows.None;
        }

        void BuildWing(Transform wing, float side, int offset)
        {
            for (int i = 0; i < 6; i++)
            {
                float len = Mathf.Lerp(2.6f, 1.3f, i / 5f);
                float ang = Mathf.Lerp(15f, 95f, i / 5f);
                var f = Pivot(wing, Vector3.zero);
                f.localRotation = Quaternion.Euler(0f, -25f * side, -ang * side);
                string mat = i >= 4 ? WrathMaterials.AngelCorruption : WrathMaterials.AngelWing;
                var feather = P(f, PrimitiveType.Cube, mat, new Vector3(side * len * 0.5f, 0f, 0f), Vector3.zero, new Vector3(len, 0.32f, 0.06f));
                feathers[offset + i] = feather.GetComponent<Renderer>();
            }
        }

        static Transform Pivot(Transform parent, Vector3 pos)
        {
            var tr = new GameObject("Pivot").transform;
            tr.SetParent(parent, false);
            tr.localPosition = pos;
            return tr;
        }

        static Transform P(Transform parent, PrimitiveType type, string mat, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = WrathMaterials.Get(mat);
            return go.transform;
        }

        // =====================================================================

        public void SetCharge(float amount, Color color)
        {
            chargeTarget = amount;
            chargeColor = color;
        }

        public void Flash(float duration = 0.12f) => flashUntil = Time.time + duration;

        /// <summary>Fase 2: auréola vermelha, asas apodrecem, rosto racha.</summary>
        public void SetCorrupted()
        {
            if (corrupted || root == null) return;
            corrupted = true;
            if (halo != null) halo.sharedMaterial = WrathMaterials.Get(WrathMaterials.EyeGlow);
            if (faceSlit != null) faceSlit.sharedMaterial = WrathMaterials.Get(WrathMaterials.EyeGlow);
            if (feathers != null)
                for (int i = 0; i < feathers.Length; i++)
                    if (feathers[i] != null && i % 2 == 0) feathers[i].sharedMaterial = WrathMaterials.Get(WrathMaterials.AngelCorruption);
            chargeColor = new Color(1f, 0.15f, 0.05f);
            var eh = GetComponentInParent<EnemyHealth>();
            if (eh != null) eh.CacheRenderers();
        }

        void Update()
        {
            if (root == null) return;
            float dt = Time.deltaTime;
            t += dt;

            charge = Mathf.MoveTowards(charge, chargeTarget, dt * 4f);
            if (coreLight != null)
            {
                coreLight.color = Color.Lerp(corrupted ? new Color(1f, 0.25f, 0.1f) : new Color(1f, 0.85f, 0.55f), chargeColor, charge);
                coreLight.intensity = (Time.time < flashUntil ? 14f : 2f + charge * 6f) * (CurrentPose == Pose.Dead ? 0f : 1f);
            }

            // flutuação
            float bob = CurrentPose == Pose.Stagger || CurrentPose == Pose.Dead ? 0f : Mathf.Sin(t * 2f) * 0.25f;
            root.localPosition = new Vector3(0f, bob, 0f);

            // asas batendo
            float flap = flapSpeed * (CurrentPose == Pose.Dive ? 0f : 1f) * (corrupted ? 1.5f : 1f);
            float wingAng = Mathf.Sin(t * flap * Mathf.PI) * 18f;
            float spread = CurrentPose == Pose.WingsSpread ? -25f : (CurrentPose == Pose.Dive ? 45f : (CurrentPose == Pose.Stagger ? 60f : 0f));
            if (wingL != null)
            {
                wingL.localRotation = Quaternion.Euler(0f, -wingAng - spread, wingAng * 0.5f);
                wingR.localRotation = Quaternion.Euler(0f, wingAng + spread, -wingAng * 0.5f);
            }

            // braços por pose
            float armRP = 15f, armLP = 15f, armRZ = 10f, armLZ = -10f;
            switch (CurrentPose)
            {
                case Pose.SpearRaise: armRP = -160f; armRZ = 0f; break;
                case Pose.Dive: armRP = -90f; armRZ = 0f; armLP = 40f; break;
                case Pose.ArmsUp: armRP = -170f; armLP = -170f; armRZ = 25f; armLZ = -25f; break;
                case Pose.WingsSpread: armRZ = 70f; armLZ = -70f; break;
                case Pose.Stagger: armRP = 50f; armLP = 50f; armRZ = 30f; armLZ = -30f; break;
            }
            if (armR != null)
            {
                float k = 1f - Mathf.Exp(-12f * dt);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(armRP, 0f, armRZ), k);
                armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armLP, 0f, armLZ), k);
            }
            if (head != null)
                head.localRotation = Quaternion.Euler(CurrentPose == Pose.Stagger ? 40f : Mathf.Sin(t * 0.7f) * 5f, 0f, corrupted ? Mathf.Sin(t * 9f) * 6f : 0f);

            // auréola gira (mais rápido e "falhando" na fase 2)
            if (haloPivot != null)
            {
                haloPivot.Rotate(0f, (corrupted ? 220f : 45f) * dt, 0f, Space.Self);
                if (halo != null) halo.widthMultiplier = 0.09f + charge * 0.06f + (corrupted && Random.value < 0.08f ? 0.08f : 0f);
            }
        }
    }
}
