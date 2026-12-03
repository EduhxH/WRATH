using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies
{
    /// <summary>
    /// Corpo do anjo caído. Carrega o modelo low poly Resources/Models/fallen_angel.glb (gerado por
    /// ArtSource/fallen_angel/build_fallen_angel.py) e anima por código: cada pose gira os nós nomeados do modelo
    /// (Spine, Head, Shoulder/Elbow/Hand, Wing/WingTip) e o corpo mistura suavemente de uma pose para a outra.
    /// Por cima: bater de asas, flutuação, cabeça seguindo o jogador, auréola girando, fogo e rastro da espada.
    /// Fase 2: SetCorrupted() leva as cores do dourado para carmesim/violeta e racha a auréola.
    ///
    /// Para trocar pelo modelo do artista: exporte um .glb com os mesmos nomes de nós (ver o script Python) e
    /// sobrescreva fallen_angel.glb. Sem o arquivo, um boneco de primitivas com os mesmos nós é montado.
    /// </summary>
    public class AngelVisual : MonoBehaviour
    {
        public enum Pose
        {
            Idle, GroundIdle, WingsSpread, Cast, DashAim, Dash,
            SlashWindupR, SlashR, SlashWindupL, SlashL, OverheadWindup, OverheadStrike,
            NovaGather, NovaRelease, Judgement, Recover, Stagger, Dead,
        }

        public const string DefaultModelResource = "Models/fallen_angel";

        [Tooltip("Modelo do anjo (pés em y = -2, frente +Z). Vazio = Resources/" + DefaultModelResource + ".")]
        public GameObject modelPrefab;
        public float flapSpeed = 0.9f;

        public Pose CurrentPose { get => pose; set => SetPose(value); }
        public bool UsingModel { get; private set; }
        public bool Corrupted => corrupted;
        public AngelPalette Palette => corrupted ? AngelPalette.Wrath : AngelPalette.Holy;
        public Vector3 HandPosition => J(Joint.HandR) != null ? J(Joint.HandR).position : transform.position;
        public Vector3 SwordTip => swordTip != null ? swordTip.position : transform.position + transform.forward * 2f;
        public Vector3 SwordBase => swordBase != null ? swordBase.position : HandPosition;
        public Vector3 ChestPosition => J(Joint.Spine) != null ? J(Joint.Spine).TransformPoint(0f, 0.45f, 0.3f) : transform.position;
        public Vector3 HaloPosition => halo != null ? halo.position : transform.position + Vector3.up * 1.5f;
        /// <summary>Se definido, a cabeça olha para este ponto em vez do jogador (ex.: o cursor no menu).</summary>
        public Vector3? LookAtPoint { get; set; }

        enum Joint { Spine, Head, ShR, ElR, HaR, ShL, ElL, HaL, WingR, WingTipR, WingL, WingTipL, HandR = HaR, Count = 12 }

        static readonly string[] JointNames =
            { "Spine", "Head", "Shoulder_R", "Elbow_R", "HandR", "Shoulder_L", "Elbow_L", "HandL", "Wing_R", "WingTip_R", "Wing_L", "WingTip_L" };

        struct PoseDef
        {
            public Vector3 spine, head, shR, elR, haR, shL, elL, haL, wing, wingTip;
            public float pitch, flap, bob, look;
        }

        Transform root;                                  // AngelBody: flutua e inclina
        readonly Transform[] joints = new Transform[(int)Joint.Count];
        readonly Quaternion[] current = new Quaternion[(int)Joint.Count];
        Transform halo, haloShard, sword, swordBase, swordTip, cape, tabard;
        Vector3 lastPos;
        float capeSwing, capeVel;
        Vector3 shardHome;
        Quaternion rootRot = Quaternion.identity;
        Pose pose = Pose.Idle;
        float blendSpeed = 10f;
        float t;

        // efeitos
        Light coreLight, swordLight, haloLight;
        ParticleSystem swordFire;
        BladeTrail trail;
        MeshRenderer shield;
        float chargeTarget, charge, flashUntil, haloBoost, haloBoostTarget, fireBoost, shieldAlpha;
        Color chargeColor = new Color(1f, 0.8f, 0.4f);

        // cores (instâncias próprias dos materiais do modelo)
        struct MatState { public Material mat; public Color baseFrom, emisFrom, baseTo, emisTo; }
        readonly List<MatState> recolor = new List<MatState>();
        Material glowMat;
        Color glowEmisHoly, glowEmisWrath;
        bool corrupted, haloCracked;
        float corruptT;

        Transform J(Joint j) => joints[(int)j];

        // =====================================================================
        // Montagem
        // =====================================================================

        void Awake() => EnsureBuilt();

        void OnDestroy()
        {
            if (trail != null) Destroy(trail.gameObject);
            foreach (var m in recolor) if (m.mat != null) Destroy(m.mat);
        }

        /// <summary>Monta o corpo (também funciona fora do Play Mode, para prévias no editor).</summary>
        public void EnsureBuilt()
        {
            if (root != null) return;
            var existing = transform.Find("AngelBody");
            if (existing != null) DestroyImmediate(existing.gameObject);
            root = new GameObject("AngelBody").transform;
            root.SetParent(transform, false);

            var prefab = modelPrefab != null ? modelPrefab : Resources.Load<GameObject>(DefaultModelResource);
            Transform model;
            if (prefab != null)
            {
                model = Instantiate(prefab, root, false).transform;
                model.name = "Model";
                UsingModel = true;
            }
            else
            {
                Debug.LogWarning("[WRATH] " + DefaultModelResource + ".glb não encontrado: usando o anjo de primitivas.");
                model = BuildPlaceholder(root);
            }

            for (int i = 0; i < (int)Joint.Count; i++)
            {
                joints[i] = FindDeep(model, JointNames[i]);
                current[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
            }
            halo = FindDeep(model, "Halo");
            haloShard = FindDeep(model, "HaloShard");
            sword = FindDeep(model, "Sword");
            swordBase = FindDeep(model, "SwordBase");
            swordTip = FindDeep(model, "SwordTip");
            cape = FindDeep(model, "Cape");
            tabard = FindDeep(model, "Tabard");
            lastPos = transform.position;
            if (haloShard != null) shardHome = haloShard.localPosition;

            foreach (var c in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            SetupMaterials(model);
            if (Application.isPlaying) SetupEffects();
            ApplyPoseImmediate(Pose.Idle);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        void SetupMaterials(Transform model)
        {
            var clones = new Dictionary<Material, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!clones.TryGetValue(src, out var inst))
                    {
                        inst = new Material(src) { name = src.name };
                        clones[src] = inst;
                        RegisterRecolor(inst);
                    }
                    mats[i] = inst;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Define para onde cada material vai na fase 2 (cores em sRGB).</summary>
        void RegisterRecolor(Material m)
        {
            Color baseC = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            Color emis = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            Color baseTo = baseC, emisTo = emis;
            string n = m.name;
            if (n.Contains("FeatherGold")) { baseTo = new Color(0.34f, 0.02f, 0.05f); emisTo = new Color(0.8f, 0.02f, 0.08f) * 0.8f; }
            else if (n.Contains("Gold")) { baseTo = new Color(0.4f, 0.03f, 0.05f); emisTo = new Color(0.7f, 0.02f, 0.05f) * 0.6f; }
            else if (n.Contains("FeatherWhite")) { baseTo = new Color(0.55f, 0.5f, 0.53f); emisTo = new Color(0.16f, 0.0f, 0.06f); }
            else if (n.Contains("Glow")) { emisTo = new Color(1f, 0.07f, 0.1f) * 7f; baseTo = new Color(1f, 0.07f, 0.1f); }
            else if (n.Contains("Blade")) { baseTo = new Color(0.6f, 0.15f, 0.4f); emisTo = new Color(0.8f, 0.08f, 1f) * 2f; }
            else if (n.Contains("Fire")) { baseTo = new Color(0.6f, 0.15f, 1f); emisTo = new Color(0.6f, 0.12f, 1f) * 6f; }
            else if (n.Contains("Cloth")) { baseTo = baseC * new Color(0.8f, 0.74f, 0.76f); }
            else if (n.Contains("Lining")) { baseTo = new Color(0.3f, 0.01f, 0.03f); emisTo = new Color(0.35f, 0f, 0.04f); }
            recolor.Add(new MatState { mat = m, baseFrom = baseC, emisFrom = emis, baseTo = baseTo, emisTo = emisTo });
            if (n.Contains("Glow")) { glowMat = m; glowEmisHoly = emis; glowEmisWrath = emisTo; }
        }

        void SetupEffects()
        {
            var pal = AngelPalette.Holy;
            var spine = J(Joint.Spine) != null ? J(Joint.Spine) : root;
            coreLight = AngelFX.PointLight(spine, new Vector3(0f, 0.45f, 0.7f), pal.Glow, 14f, 2f);
            if (halo != null) haloLight = AngelFX.PointLight(halo, new Vector3(0f, 0f, 0.3f), pal.Glow, 6f, 1.5f);
            if (sword != null)
            {
                swordFire = AngelFX.FireEmitter(sword, new Vector3(0f, 0f, 1.35f), new Vector3(0.26f, 0.04f, 2.0f), 45f, pal, 0.3f, 0.5f);
                swordLight = AngelFX.PointLight(sword, new Vector3(0f, 0f, 1.3f), pal.Fire, 8f, 2.5f);
            }
            if (swordBase != null && swordTip != null)
            {
                trail = BladeTrail.Create(swordBase, swordTip);
                trail.color = pal.Fire;
            }
            shield = AngelFX.MeshObject("Shield", AngelFX.Sphere, WrathMaterials.HolyGlow, root);
            shield.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            shield.transform.localScale = Vector3.one * 3.4f;
            shield.enabled = false;
        }

        // =====================================================================
        // API usada pelo FallenAngelBoss
        // =====================================================================

        /// <summary>Troca de pose. speed = rapidez da mistura (10 = normal, 30+ = golpe).</summary>
        public void SetPose(Pose p, float speed = 10f)
        {
            pose = p;
            blendSpeed = speed;
        }

        public void SetCharge(float amount, Color color)
        {
            chargeTarget = amount;
            chargeColor = color;
        }

        public void Flash(float duration = 0.12f) => flashUntil = Time.time + duration;

        /// <summary>Auréola cresce e brilha (carga da Explosão da Auréola).</summary>
        public void SetHaloBoost(float amount) => haloBoostTarget = Mathf.Clamp01(amount);

        /// <summary>Mais fogo na espada (golpes, investida).</summary>
        public void SetFireBoost(float amount) => fireBoost = Mathf.Max(0f, amount);

        public void SetTrail(bool on)
        {
            if (trail == null) return;
            trail.color = Palette.Fire;
            trail.Emitting = on;
        }

        /// <summary>Bolha de invulnerabilidade (Julgamento Divino).</summary>
        public void SetShield(bool on) => shieldAlpha = on ? 1f : 0f;

        /// <summary>Fase 2: auréola racha, dourado vira carmesim/violeta.</summary>
        public void SetCorrupted()
        {
            if (corrupted) return;
            corrupted = true;
            haloCracked = true;
            var pal = AngelPalette.Wrath;
            AngelFX.SetFireColors(swordFire, pal);
            if (halo != null) AngelFX.Burst(HaloPosition, Vector3.up, 40, pal.Glow, 3f, 12f);
        }

        /// <summary>Ponto ao longo da asa: t = 0 raiz, 0.5 punho, 1 ponta das penas. side = +1 direita, -1 esquerda.</summary>
        public Vector3 WingPoint(int side, float t)
        {
            var w = J(side > 0 ? Joint.WingR : Joint.WingL);
            var tip = J(side > 0 ? Joint.WingTipR : Joint.WingTipL);
            if (w == null || tip == null) return transform.position + transform.right * side * (1f + 2f * t) + Vector3.up * 1.5f;
            if (t <= 0.5f) return Vector3.Lerp(w.position, tip.position, t * 2f);
            Vector3 end = tip.TransformPoint(new Vector3(1.05f * side, 1.25f, -0.25f));
            return Vector3.Lerp(tip.position, end, (t - 0.5f) * 2f);
        }

        /// <summary>Aplica uma pose na hora (sem mistura). Usado em prévias do editor.</summary>
        public void ApplyPoseImmediate(Pose p)
        {
            pose = p;
            var d = Def(p);
            for (int i = 0; i < (int)Joint.Count; i++) current[i] = Target(d, (Joint)i);
            rootRot = Quaternion.Euler(d.pitch, 0f, 0f);
            ApplyJoints(0f, 0f, 0f);
            if (root != null) root.localRotation = rootRot;
            UpdateHalo(0f);
        }

        // =====================================================================
        // Animação
        // =====================================================================

        void LateUpdate()
        {
            if (root == null) return;
            float dt = Time.deltaTime;
            t += dt;
            var d = Def(pose);
            float k = 1f - Mathf.Exp(-blendSpeed * dt);
            for (int i = 0; i < (int)Joint.Count; i++) current[i] = Quaternion.Slerp(current[i], Target(d, (Joint)i), k);
            rootRot = Quaternion.Slerp(rootRot, Quaternion.Euler(d.pitch, 0f, 0f), k);

            float flapRate = flapSpeed * (corrupted ? 1.35f : 1f);
            float flap = Mathf.Sin(t * flapRate * Mathf.PI * 2f) * d.flap;
            float lagFlap = Mathf.Sin(t * flapRate * Mathf.PI * 2f - 0.9f) * d.flap;
            ApplyJoints(flap, lagFlap, d.look);

            root.localPosition = new Vector3(0f, Mathf.Sin(t * 1.9f) * d.bob, 0f);
            root.localRotation = rootRot * Quaternion.Euler(0f, 0f, corrupted ? Mathf.Sin(t * 7f) * 0.6f : 0f);

            UpdateHalo(dt);
            UpdateCloth(dt);
            UpdateEffects(dt);
            UpdateColors(dt);
        }

        /// <summary>Capa e tabardo balançam: mola que reage ao movimento (andar para a frente / cair levanta a capa).</summary>
        void UpdateCloth(float dt)
        {
            if (cape == null && tabard == null) return;
            Vector3 vel = dt > 0.0001f ? (transform.position - lastPos) / dt : Vector3.zero;
            lastPos = transform.position;
            Vector3 local = transform.InverseTransformDirection(vel);
            float target = Mathf.Clamp(local.z * 2.2f, -10f, 55f) + Mathf.Clamp(-local.y * 1.6f, -8f, 30f);
            if (pose == Pose.Dash) target = Mathf.Max(target, 50f);
            capeVel += (target - capeSwing) * 40f * dt;
            capeVel *= Mathf.Exp(-6f * dt);
            capeSwing += capeVel * dt;
            float idle = Mathf.Sin(t * 1.6f) * 3f + Mathf.Sin(t * 2.7f) * 1.5f;
            if (cape != null) cape.localRotation = Quaternion.Euler(6f + capeSwing + idle, 0f, Mathf.Sin(t * 1.1f) * 2.5f);
            if (tabard != null) tabard.localRotation = Quaternion.Euler(-Mathf.Clamp(capeSwing * 0.15f, 0f, 8f) + Mathf.Sin(t * 1.9f + 1f) * 2.5f, 0f, Mathf.Sin(t * 1.3f) * 2f);
        }

        void ApplyJoints(float flap, float lagFlap, float look)
        {
            for (int i = 0; i < (int)Joint.Count; i++)
            {
                var j = joints[i];
                if (j == null) continue;
                Quaternion q = current[i];
                switch ((Joint)i)
                {
                    case Joint.WingR: q = q * Quaternion.Euler(0f, flap * 0.35f, flap); break;
                    case Joint.WingL: q = q * Quaternion.Euler(0f, -flap * 0.35f, -flap); break;
                    case Joint.WingTipR: q = q * Quaternion.Euler(0f, 0f, lagFlap * 0.6f); break;
                    case Joint.WingTipL: q = q * Quaternion.Euler(0f, 0f, -lagFlap * 0.6f); break;
                    case Joint.Head: q = LookOffset(look) * q; break;
                }
                j.localRotation = q;
            }
        }

        Quaternion LookOffset(float weight)
        {
            var p = Application.isPlaying ? WrathPlayer.Instance : null;
            var head = J(Joint.Head);
            if ((p == null && !LookAtPoint.HasValue) || head == null || weight <= 0f || head.parent == null) return Quaternion.identity;
            Vector3 target = LookAtPoint ?? p.EyePosition;
            Vector3 dir = head.parent.InverseTransformDirection(target - head.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -50f, 50f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, -35f, 35f);
            return Quaternion.Euler(pitch * weight, yaw * weight, 0f);
        }

        void UpdateHalo(float dt)
        {
            if (halo == null) return;
            haloBoost = Mathf.MoveTowards(haloBoost, haloBoostTarget, dt * 3f);
            float spin = t * (corrupted ? 140f : 35f) * (1f + haloBoost * 3f);
            halo.localRotation = Quaternion.Euler(-12f, 0f, 0f) * Quaternion.Euler(0f, 0f, spin);
            halo.localScale = Vector3.one * (1f + haloBoost * 0.8f + (corrupted && Random.value < 0.05f ? 0.06f : 0f));
            if (haloShard != null)
            {
                if (haloCracked)
                {
                    haloShard.localPosition = shardHome + shardHome.normalized * (0.12f + Mathf.Sin(t * 3f) * 0.04f) + Random.insideUnitSphere * 0.015f;
                    haloShard.localRotation = Quaternion.Euler(Mathf.Sin(t * 5f) * 18f, Mathf.Cos(t * 4f) * 14f, 10f);
                }
                else
                {
                    haloShard.localPosition = shardHome;
                    haloShard.localRotation = Quaternion.identity;
                }
            }
        }

        void UpdateEffects(float dt)
        {
            charge = Mathf.MoveTowards(charge, chargeTarget, dt * 4f);
            bool flashing = Time.time < flashUntil;
            bool dead = pose == Pose.Dead;
            var pal = Palette;
            if (coreLight != null)
            {
                coreLight.color = Color.Lerp(AngelPalette.Ldr(pal.Glow), chargeColor, charge);
                coreLight.intensity = dead ? 0f : (flashing ? 14f : 3.5f + charge * 6f);
            }
            if (haloLight != null)
            {
                haloLight.color = AngelPalette.Ldr(pal.Glow);
                haloLight.intensity = dead ? 0f : 1.5f + haloBoost * 8f;
            }
            if (swordLight != null)
            {
                swordLight.color = AngelPalette.Ldr(pal.Fire);
                swordLight.intensity = dead ? 0f : (2.2f + fireBoost * 3f) * (0.8f + Mathf.PerlinNoise(t * 10f, 0.3f) * 0.4f);
            }
            if (swordFire != null)
            {
                var em = swordFire.emission;
                em.rateOverTime = dead ? 0f : 40f + fireBoost * 120f;
            }
            if (shield != null)
            {
                currentShield = Mathf.MoveTowards(currentShield, shieldAlpha, dt * 3f);
                float a = currentShield;
                shield.enabled = a > 0.01f;
                if (shield.enabled)
                {
                    shield.transform.localRotation = Quaternion.Euler(t * 20f, t * 35f, 0f);
                    AngelFX.SetColor(shield, AngelPalette.WithAlpha(pal.Glow, a * (0.18f + Mathf.Sin(t * 9f) * 0.05f)));
                }
            }
        }

        float currentShield;

        void UpdateColors(float dt)
        {
            if (corrupted && corruptT < 1f)
            {
                corruptT = Mathf.MoveTowards(corruptT, 1f, dt / 1.4f);
                foreach (var m in recolor)
                {
                    if (m.mat == null) continue;
                    if (m.mat.HasProperty("_BaseColor")) m.mat.SetColor("_BaseColor", Color.Lerp(m.baseFrom, m.baseTo, corruptT));
                    if (m.mat.HasProperty("_EmissionColor")) m.mat.SetColor("_EmissionColor", Color.Lerp(m.emisFrom, m.emisTo, corruptT));
                }
            }
            if (glowMat != null && glowMat.HasProperty("_EmissionColor"))
            {
                Color e = Color.Lerp(glowEmisHoly, glowEmisWrath, corruptT);
                float boost = 1f + charge * 1.2f + haloBoost * 2f + (Time.time < flashUntil ? 2f : 0f);
                glowMat.SetColor("_EmissionColor", e * boost);
            }
        }

        Quaternion Target(PoseDef d, Joint j)
        {
            switch (j)
            {
                case Joint.Spine: return Quaternion.Euler(d.spine);
                case Joint.Head: return Quaternion.Euler(d.head);
                case Joint.ShR: return Quaternion.Euler(d.shR);
                case Joint.ElR: return Quaternion.Euler(d.elR);
                case Joint.HaR: return Quaternion.Euler(d.haR);
                case Joint.ShL: return Quaternion.Euler(d.shL);
                case Joint.ElL: return Quaternion.Euler(d.elL);
                case Joint.HaL: return Quaternion.Euler(d.haL);
                case Joint.WingR: return Quaternion.Euler(d.wing);
                case Joint.WingTipR: return Quaternion.Euler(d.wingTip);
                case Joint.WingL: return Quaternion.Euler(d.wing.x, -d.wing.y, -d.wing.z);       // espelho em X
                case Joint.WingTipL: return Quaternion.Euler(d.wingTip.x, -d.wingTip.y, -d.wingTip.z);
            }
            return Quaternion.identity;
        }

        // =====================================================================
        // Poses (graus, Euler local de cada nó; pose de bind = braços para baixo, espada para a frente, asas abertas)
        // ombro/cotovelo X negativo levanta o braço para a frente; Z positivo abre o braço direito para o lado;
        // mão X = +90 alinha a espada com o braço. Asa: Y positivo varre para trás, Z positivo levanta.
        // =====================================================================

        static PoseDef P(Vector3 spine, Vector3 head, Vector3 shR, Vector3 elR, Vector3 haR, Vector3 shL, Vector3 elL,
                         Vector3 wing, Vector3 tip, float pitch, float flap, float bob, float look)
            => new PoseDef { spine = spine, head = head, shR = shR, elR = elR, haR = haR, shL = shL, elL = elL, haL = Vector3.zero,
                             wing = wing, wingTip = tip, pitch = pitch, flap = flap, bob = bob, look = look };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static PoseDef Def(Pose p)
        {
            switch (p)
            {
                default:
                case Pose.Idle:
                    return P(V(6, 0, 0), V(4, 0, 0), V(-18, 0, 14), V(-82, 0, 0), V(10, 0, 0), V(-8, 0, -16), V(-38, 0, 0),
                             V(0, 0, 0), V(0, 0, 0), 0f, 11f, 0.22f, 1f);
                case Pose.GroundIdle:
                    return P(V(14, -12, 0), V(-6, 12, 0), V(-42, 0, 22), V(-30, 0, 0), V(95, 0, 0), V(-22, 0, -24), V(-50, 0, 0),
                             V(0, 25, 10), V(0, 22, 0), 4f, 5f, 0.05f, 1f);
                case Pose.WingsSpread:
                    return P(V(-8, 0, 0), V(-8, 0, 0), V(-12, 0, 68), V(-25, 0, 0), V(60, 0, 0), V(-12, 0, -68), V(-25, 0, 0),
                             V(0, -18, 14), V(0, -12, 0), -4f, 4f, 0.1f, 0.7f);
                case Pose.Cast:
                    return P(V(-10, 0, 0), V(-22, 0, 0), V(-172, 0, 12), V(-8, 0, 0), V(90, 0, 0), V(-120, 0, -35), V(-30, 0, 0),
                             V(0, -6, 18), V(0, -6, 0), -6f, 8f, 0.15f, 0.3f);
                case Pose.DashAim:
                    return P(V(-14, 10, 0), V(-6, -10, 0), V(-60, 12, 6), V(-6, 0, 0), V(90, 0, 0), V(25, 0, -35), V(-30, 0, 0),
                             V(0, 30, 22), V(0, 25, 0), -12f, 14f, 0.05f, 1f);
                case Pose.Dash:
                    return P(V(22, 0, 0), V(-18, 0, 0), V(-140, 0, 4), V(0, 0, 0), V(90, 0, 0), V(35, 0, -20), V(-20, 0, 0),
                             V(0, 62, -12), V(0, 45, 0), 28f, 0f, 0f, 0f);
                case Pose.SlashWindupR:
                    return P(V(10, 38, 0), V(-4, -30, 0), V(-10, 35, 62), V(-12, 0, 0), V(90, 0, 0), V(-40, 0, -30), V(-60, 0, 0),
                             V(0, 30, 18), V(0, 15, 0), 6f, 6f, 0.05f, 0.5f);
                case Pose.SlashR:
                    return P(V(14, -38, 0), V(0, 30, 0), V(-10, -140, 62), V(-5, 0, 0), V(90, 0, 0), V(-20, 0, -40), V(-40, 0, 0),
                             V(0, 5, 8), V(0, 5, 0), 8f, 6f, 0.05f, 0.5f);
                case Pose.SlashWindupL:
                    return P(V(10, -48, 0), V(0, 38, 0), V(-10, -155, 62), V(-20, 0, 0), V(90, 0, 0), V(-30, 0, -40), V(-50, 0, 0),
                             V(0, 10, 15), V(0, 10, 0), 6f, 6f, 0.05f, 0.5f);
                case Pose.SlashL:
                    return P(V(14, 36, 0), V(0, -30, 0), V(-10, 15, 62), V(-5, 0, 0), V(90, 0, 0), V(-20, 0, -40), V(-40, 0, 0),
                             V(0, 20, 10), V(0, 10, 0), 8f, 6f, 0.05f, 0.5f);
                case Pose.OverheadWindup:
                    return P(V(-16, 8, 0), V(-14, 0, 0), V(-165, 0, 8), V(-35, 0, 0), V(65, 0, 0), V(-160, 0, -8), V(-40, 0, 0),
                             V(0, -5, 28), V(0, -15, 0), -10f, 3f, 0.05f, 0.3f);
                case Pose.OverheadStrike:
                    return P(V(34, 0, 0), V(-25, 0, 0), V(-91, 0, 4), V(0, 0, 0), V(90, 0, 0), V(-80, 0, -6), V(-20, 0, 0),
                             V(0, 35, -5), V(0, 30, 0), 12f, 0f, 0f, 0.3f);
                case Pose.NovaGather:
                    return P(V(18, 0, 0), V(22, 0, 0), V(-55, 0, -18), V(-95, 0, 0), V(40, 0, 0), V(-55, 0, 18), V(-95, 0, 0),
                             V(0, -72, -28), V(0, -65, 0), 6f, 0f, 0.02f, 0.2f);
                case Pose.NovaRelease:
                    return P(V(-18, 0, 0), V(-25, 0, 0), V(-20, 0, 85), V(0, 0, 0), V(90, 0, 0), V(-20, 0, -85), V(0, 0, 0),
                             V(0, 18, 24), V(0, -12, 0), -8f, 0f, 0.05f, 0.2f);
                case Pose.Judgement:
                    return P(V(-14, 0, 0), V(-35, 0, 0), V(-168, 0, 20), V(-12, 0, 0), V(90, 0, 0), V(-168, 0, -20), V(-12, 0, 0),
                             V(0, -8, 26), V(0, -12, 0), -4f, 6f, 0.12f, 0f);
                case Pose.Recover:
                    return P(V(26, 0, 0), V(10, 0, 0), V(-30, 0, 25), V(-20, 0, 0), V(100, 0, 0), V(10, 0, -25), V(-20, 0, 0),
                             V(0, 35, -10), V(0, 30, 0), 8f, 3f, 0.02f, 0.5f);
                case Pose.Stagger:
                    return P(V(32, 0, 6), V(38, 0, 10), V(18, 0, 32), V(-12, 0, 0), V(60, 0, 0), V(18, 0, -32), V(-12, 0, 0),
                             V(0, 38, -45), V(0, 35, 0), 14f, 0f, 0f, 0f);
                case Pose.Dead:
                    return P(V(40, 0, 10), V(45, 0, 15), V(25, 0, 40), V(-5, 0, 0), V(60, 0, 0), V(25, 0, -40), V(-5, 0, 0),
                             V(0, 50, -65), V(0, 45, 0), 18f, 0f, 0f, 0f);
            }
        }

        // =====================================================================
        // Boneco de primitivas (só se o .glb não existir), com os mesmos nós do modelo
        // =====================================================================

        static Transform BuildPlaceholder(Transform parent)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(parent, false);
            Transform Node(string name, Transform p, Vector3 figPos)
            {
                var n = new GameObject(name).transform;
                n.SetParent(p, true);
                n.position = model.TransformPoint(figPos - new Vector3(0f, 2f, 0f));
                return n;
            }
            void Prim(Transform p, PrimitiveType type, string mat, Vector3 figPos, Vector3 scale, Vector3 euler = default)
            {
                var go = GameObject.CreatePrimitive(type);
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(p, false);
                go.transform.position = model.TransformPoint(figPos - new Vector3(0f, 2f, 0f));
                go.transform.rotation = model.rotation * Quaternion.Euler(euler);
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = WrathMaterials.Get(mat);
            }

            var pelvis = Node("Pelvis", model, new Vector3(0f, 1.95f, 0f));
            Prim(pelvis, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, 1.0f, 0f), new Vector3(1.2f, 1.0f, 1.0f));
            var spine = Node("Spine", pelvis, new Vector3(0f, 1.95f, 0f));
            Prim(spine, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0f, 2.35f, 0f), new Vector3(0.95f, 0.55f, 0.7f));
            var head = Node("Head", spine, new Vector3(0f, 2.86f, 0f));
            Prim(head, PrimitiveType.Sphere, WrathMaterials.AngelBody, new Vector3(0f, 3.15f, 0f), new Vector3(0.55f, 0.7f, 0.6f));
            Prim(head, PrimitiveType.Cube, WrathMaterials.Halo, new Vector3(0f, 3.15f, 0.27f), new Vector3(0.3f, 0.05f, 0.05f));
            var halo = Node("Halo", head, new Vector3(0f, 3.47f, -0.36f));
            Prim(halo, PrimitiveType.Cylinder, WrathMaterials.Halo, new Vector3(0f, 3.47f, -0.36f), new Vector3(0.9f, 0.01f, 0.9f), new Vector3(90f, 0f, 0f));
            Node("HaloShard", halo, new Vector3(0.43f, 3.31f, -0.36f));
            foreach (int s in new[] { 1, -1 })
            {
                string tag = s > 0 ? "R" : "L";
                var sh = Node("Shoulder_" + tag, spine, new Vector3(0.56f * s, 2.62f, -0.02f));
                Prim(sh, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0.6f * s, 2.33f, 0f), new Vector3(0.25f, 0.32f, 0.25f));
                var el = Node("Elbow_" + tag, sh, new Vector3(0.62f * s, 2.03f, -0.02f));
                Prim(el, PrimitiveType.Capsule, WrathMaterials.AngelBody, new Vector3(0.63f * s, 1.76f, 0f), new Vector3(0.22f, 0.28f, 0.22f));
                var hand = Node("Hand" + tag, el, new Vector3(0.64f * s, 1.47f, 0f));
                if (s > 0)
                {
                    var sword = Node("Sword", hand, new Vector3(0.64f, 1.47f, 0f));
                    Prim(sword, PrimitiveType.Cube, WrathMaterials.SwordBlade, new Vector3(0.64f, 1.47f, 1.35f), new Vector3(0.2f, 0.04f, 2.1f));
                    Node("SwordBase", sword, new Vector3(0.64f, 1.47f, 0.3f));
                    Node("SwordTip", sword, new Vector3(0.64f, 1.47f, 2.44f));
                }
                var wing = Node("Wing_" + tag, spine, new Vector3(0.22f * s, 2.52f, -0.3f));
                Prim(wing, PrimitiveType.Cube, WrathMaterials.AngelWing, new Vector3(0.85f * s, 2.6f, -0.45f), new Vector3(1.4f, 1.6f, 0.06f), new Vector3(0f, 0f, 30f * s));
                var tip = Node("WingTip_" + tag, wing, new Vector3(1.5f * s, 3.58f, -0.56f));
                Prim(tip, PrimitiveType.Cube, WrathMaterials.AngelWing, new Vector3(2.2f * s, 4.1f, -0.7f), new Vector3(1.6f, 0.5f, 0.06f), new Vector3(0f, 0f, 40f * s));
            }
            return model;
        }
    }
}
