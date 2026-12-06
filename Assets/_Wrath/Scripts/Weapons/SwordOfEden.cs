using System.Collections.Generic;
using UnityEngine;
using Wrath.Combat;
using Wrath.Core;
using Wrath.Gore;
using Wrath.Player;

namespace Wrath.Weapons
{
    /// <summary>
    /// A Espada do Éden (Arthur, Joana d'Arc, Jacques de Molay).
    /// Botão esquerdo: combo de 3 golpes (o 3º é um golpe de cima pra baixo mais forte). Golpes cortam projéteis.
    /// Botão direito: segure para carregar e solte para uma ESTOCADA que lança o jogador para frente (gasta 1 estamina).
    ///                Solto rápido = estocada curta sem deslocamento.
    /// Air Combo (AerialCombat no jogador): trás + ataque (ou ataque no slide) = LANÇADOR (segure para subir junto);
    ///                golpes no ar seguram o inimigo flutuando; slam ou ataque mirando para baixo = AERIAL SLAM.
    ///                Sem o AerialCombat (ou no Ato 3/4) a espada funciona exatamente como antes.
    /// Relíquias dos anjos encantam a lâmina (dano + efeitos).
    /// </summary>
    public class SwordOfEden : Weapon
    {
        [Header("Combo")]
        public float[] comboDamage = { 28f, 28f, 48f };
        public float swingDuration = 0.24f;
        public float finisherDuration = 0.34f;
        public float comboWindow = 0.35f;
        public float range = 3.4f;
        public float hitAngle = 70f;
        public float knockback = 6f;
        public float finisherKnockback = 16f;

        [Header("Estocada (botão direito)")]
        public float thrustChargeTime = 0.35f;
        public float thrustDamage = 70f;
        public float thrustSpeed = 46f;
        public float thrustDuration = 0.22f;
        public float quickStabDamage = 22f;

        [Header("Encantamentos (relíquias dos anjos)")]
        public List<SwordEnchantment> enchantments = new List<SwordEnchantment>();

        [Header("Modelo 3D")]
        [Tooltip("Modelo da espada em pé (lâmina para cima, em metros), como o sword_of_eden.glb. Vazio = carrega Resources/" +
                 DefaultModelResource + ". Sem nenhum dos dois, usa um placeholder de primitivas.")]
        public GameObject modelPrefab;
        public const string DefaultModelResource = "Models/sword_of_eden";

        public float DamageMultiplier
        {
            get
            {
                float m = 1f;
                foreach (var e in enchantments) m *= e.damageMultiplier;
                return m;
            }
        }

        public float ChargeProgress => state == S.Charging ? Mathf.Clamp01(stateT / thrustChargeTime) : 0f;

        /// <summary>
        /// Ligado = a espada não lê input nem anima o pivô: outro componente pilota (Ato 4, SwordImpaleQTE: pronta no
        /// QTE, erguida no salto e cravada na testa do Colosso). Padrão: false (combo, estocada e relíquias normais).
        /// </summary>
        public bool ExternallyDriven
        {
            get => externallyDriven;
            set
            {
                if (externallyDriven == value) return;
                externallyDriven = value;
                state = S.Idle;
                queuedSwing = false;
                Sfx.Stop(chargeSound, 0.05f);
                if (arc != null) arc.Emitting = false;
            }
        }
        bool externallyDriven;

        /// <summary>Ponta e base da lâmina (no modelo do viewmodel), a luz da lâmina e o rastro do golpe.</summary>
        public Transform Tip => tipT;
        public Transform BladeBase => baseT;
        public Light BladeLight => glow;
        public SwordArc SwingTrail => arc;
        /// <summary>Pose de repouso (espaço do viewmodel): direção da lâmina, posição da mão e direção do fio.</summary>
        public static Vector3 RestDirection => IdleDir.normalized;
        public static Vector3 RestPosition => IdlePos;
        public Vector3 RestEdge => idleEdge;

        enum S { Idle, Swing, Charging, Stab, Thrust, Launcher, AirSlam }
        S state = S.Idle;
        float stateT;
        int attackId;   // muda a cada golpe novo (o AerialCombat conta 1 golpe mesmo acertando vários inimigos)
        int swingIndex = -1;
        float lastSwingEnd = -10f;
        bool queuedSwing;
        bool hitWindowDone;
        readonly HashSet<IDamageable> hitThisAttack = new HashSet<IDamageable>();

        Transform tipT, baseT;
        SwordArc arc;
        Light glow;
        Renderer bladeRenderer, gemRenderer;
        SwordRelicSockets relicSockets;   // modelo 3D: as 9 relíquias da lâmina
        Vector3 idleEdge = Vector3.forward;
        MaterialPropertyBlock mpb;
        SfxHandle chargeSound;

        static readonly string[] SwingSounds = { "weapons/sword_swing_01", "weapons/sword_swing_02", "weapons/sword_swing_03" };

        // pose atual do pivô (direção da lâmina, direção do fio, posição da mão) no espaço do viewmodel
        Vector3 curDir, curEdge, curPos;

        static readonly Collider[] Overlap = new Collider[64];

        // ---- Poses ----
        static readonly Vector3 IdleDir = new Vector3(-0.25f, 0.8f, 0.55f);
        static readonly Vector3 IdlePos = new Vector3(0.32f, -0.36f, 0.42f);
        // com o modelo 3D, em repouso a face da lâmina fica virada para a câmera (mostra as relíquias)
        static readonly Vector3 IdleEdgeFacingCamera = Vector3.Cross(IdleDir.normalized, -IdlePos.normalized);

        struct Arc
        {
            public Vector3 a, mid, b;      // direções da lâmina
            public Vector3 handA, handB;   // posições da mão
        }

        static readonly Arc[] Swings =
        {
            // 0: direita -> esquerda
            new Arc { a = new Vector3(0.9f, 0.35f, 0.25f), mid = new Vector3(0f, 0.05f, 1f), b = new Vector3(-0.85f, -0.25f, 0.3f),
                      handA = new Vector3(0.45f, -0.2f, 0.42f), handB = new Vector3(-0.1f, -0.38f, 0.5f) },
            // 1: esquerda -> direita (revés)
            new Arc { a = new Vector3(-0.85f, 0.4f, 0.3f), mid = new Vector3(0f, 0f, 1f), b = new Vector3(0.9f, -0.3f, 0.25f),
                      handA = new Vector3(-0.05f, -0.2f, 0.5f), handB = new Vector3(0.45f, -0.4f, 0.45f) },
            // 2: de cima pra baixo (finalizador)
            new Arc { a = new Vector3(0.1f, 0.9f, -0.3f), mid = new Vector3(0.05f, 0.3f, 1f), b = new Vector3(0f, -0.75f, 0.6f),
                      handA = new Vector3(0.2f, 0.02f, 0.32f), handB = new Vector3(0.1f, -0.45f, 0.62f) },
        };

        // lançador: de baixo pra cima (a lâmina sobe da direita-baixo até apontar para o céu)
        static readonly Arc LauncherArc = new Arc
        {
            a = new Vector3(0.35f, -0.75f, 0.55f), mid = new Vector3(0.05f, 0.15f, 1f), b = new Vector3(-0.1f, 0.95f, 0.25f),
            handA = new Vector3(0.3f, -0.5f, 0.5f), handB = new Vector3(0.12f, 0.02f, 0.45f),
        };

        // Aerial Slam: ergue e corta para baixo, e segura a lâmina apontada para o chão até aterrissar
        static readonly Arc HelmBreakerArc = new Arc
        {
            a = new Vector3(0.05f, 0.95f, -0.2f), mid = new Vector3(0f, 0.35f, 1f), b = new Vector3(0f, -0.8f, 0.6f),
            handA = new Vector3(0.18f, 0.05f, 0.3f), handB = new Vector3(0.1f, -0.42f, 0.62f),
        };
        const float HelmBreakerCutTime = 0.14f;

        AerialCombat Aerial => player != null ? player.Aerial : null;
        AirComboTuning AirTuning => Aerial != null ? Aerial.tuning : AirComboTuning.Default;

        void Reset()
        {
            weaponId = "sword";
            displayName = "SWORD OF EDEN";
        }

        void Awake()
        {
            if (string.IsNullOrEmpty(weaponId) || weaponId == "weapon") { weaponId = "sword"; displayName = "SWORD OF EDEN"; }
        }

        protected override Transform BuildPlaceholder(Transform parent)
        {
            // 1º o modelo 3D (campo modelPrefab ou Resources/Models/sword_of_eden.glb); funciona em qualquer cena, sem recriar a arena
            var prefab = modelPrefab != null ? modelPrefab : Resources.Load<GameObject>(DefaultModelResource);
            if (prefab != null) return BuildFromModel(parent, prefab);

            var root = new GameObject("SwordModel").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * 0.62f;

            // lâmina ao longo de +Z, fio ao longo de Y
            Part(root, PrimitiveType.Cube, WrathMaterials.SwordHilt, new Vector3(0f, 0f, -0.1f), Vector3.zero, new Vector3(0.05f, 0.05f, 0.24f), "Grip");
            Part(root, PrimitiveType.Sphere, WrathMaterials.SwordBlade, new Vector3(0f, 0f, -0.24f), Vector3.zero, Vector3.one * 0.08f, "Pommel");
            Part(root, PrimitiveType.Cube, WrathMaterials.SwordBlade, new Vector3(0f, 0f, 0.04f), Vector3.zero, new Vector3(0.06f, 0.38f, 0.06f), "Guard");
            gemRenderer = Part(root, PrimitiveType.Sphere, WrathMaterials.Relic, new Vector3(0f, 0f, 0.04f), Vector3.zero, Vector3.one * 0.075f, "Gem").GetComponent<Renderer>();
            bladeRenderer = Part(root, PrimitiveType.Cube, WrathMaterials.SwordBlade, new Vector3(0f, 0f, 0.66f), Vector3.zero, new Vector3(0.025f, 0.1f, 1.15f), "Blade").GetComponent<Renderer>();
            Part(root, PrimitiveType.Cube, WrathMaterials.SwordBlade, new Vector3(0f, 0f, 1.24f), new Vector3(45f, 0f, 0f), new Vector3(0.024f, 0.07f, 0.07f), "BladeTip");
            return root;
        }

        /// <summary>
        /// Deita o modelo em pé (lâmina em +Y, como no Blender) no padrão do pivô: lâmina ao longo de +Z, fio ao longo de +Y
        /// e a empunhadura na origem (a mão). Cria "Tip" e "Base", usados pelo rastro do golpe.
        /// </summary>
        static Transform BuildFromModel(Transform parent, GameObject prefab)
        {
            var holder = new GameObject("SwordModel").transform;
            holder.SetParent(parent, false);
            var instance = Instantiate(prefab, holder).transform;
            instance.name = prefab.name;
            instance.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);   // +Y do modelo vira +Z, +X vira +Y
            instance.localPosition = Vector3.zero;
            instance.localScale = Vector3.one;

            MeasureUpright(instance, out float guard, out float top, out float grip);
            instance.localPosition = new Vector3(0f, 0f, -grip);
            Empty(holder, "Tip", new Vector3(0f, 0f, top - grip));
            Empty(holder, "Base", new Vector3(0f, 0f, guard + (top - guard) * 0.1f - grip));
            return holder;
        }

        /// <summary>
        /// Mede a espada em pé, no espaço do próprio modelo: altura da guarda (a parte mais larga na metade de baixo),
        /// da ponta e da empunhadura. Um nó vazio "Grip" no modelo define a empunhadura; sem ele, ela fica no meio
        /// entre o pomo e a guarda.
        /// </summary>
        static void MeasureUpright(Transform model, out float guard, out float top, out float grip)
        {
            var toModel = model.worldToLocalMatrix;
            var points = new List<Vector3>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = toModel * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(m.MultiplyPoint3x4(v));
            }
            float bottom = 0f;
            top = 1f;
            if (points.Count > 0)
            {
                bottom = float.MaxValue;
                top = float.MinValue;
                foreach (var p in points) { bottom = Mathf.Min(bottom, p.y); top = Mathf.Max(top, p.y); }
            }
            float half = (bottom + top) * 0.5f, widest = 0f;
            foreach (var p in points) if (p.y < half) widest = Mathf.Max(widest, Mathf.Abs(p.x));
            float sum = 0f;
            int n = 0;
            foreach (var p in points)
                if (p.y < half && Mathf.Abs(p.x) >= widest * 0.6f) { sum += p.y; n++; }
            guard = n > 0 ? sum / n : bottom + (top - bottom) * 0.25f;

            var gripNode = FindDeep(model, "Grip");
            grip = gripNode != null ? toModel.MultiplyPoint3x4(gripNode.position).y : (bottom + guard) * 0.5f;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var t = FindDeep(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }

        protected override void OnInitialized()
        {
            // modelo 3D: o construtor da arena já cria "Tip" e "Base" (lâmina ao longo de +Z, empunhadura na origem)
            tipT = model.Find("Tip");
            if (tipT == null) tipT = Empty(model, "Tip", new Vector3(0f, 0f, 1.25f));
            baseT = model.Find("Base");
            if (baseT == null) baseT = Empty(model, "Base", new Vector3(0f, 0f, 0.15f));
            if (bladeRenderer == null)
            {
                var b = model.Find("Blade");
                if (b != null) bladeRenderer = b.GetComponent<Renderer>();
            }
            relicSockets = model.GetComponentInChildren<SwordRelicSockets>(true);
            if (relicSockets == null && SwordRelicSockets.HasSockets(model))
            {
                relicSockets = model.gameObject.AddComponent<SwordRelicSockets>();
                relicSockets.FindRelics();
            }
            idleEdge = relicSockets != null ? IdleEdgeFacingCamera : Vector3.forward;

            var arcGo = new GameObject("SwordArc");
            arcGo.transform.SetParent(transform, false);
            arc = arcGo.AddComponent<SwordArc>();
            arc.Setup(baseT, tipT, WrathMaterials.Get(WrathMaterials.SwordArc));

            var glowGo = new GameObject("BladeGlow");
            glowGo.transform.SetParent(model, false);
            glowGo.transform.localPosition = (baseT.localPosition + tipT.localPosition) * 0.5f;
            glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 4f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.color = new Color(1f, 0.8f, 0.4f);

            mpb = new MaterialPropertyBlock();
            curDir = IdleDir.normalized;
            curEdge = idleEdge;
            curPos = IdlePos;
            RefreshEnchantVisuals();
        }

        public override void OnEquip()
        {
            base.OnEquip();
            state = S.Idle;
            curDir = IdleDir.normalized;
            curPos = IdlePos;
        }

        public override void OnUnequip()
        {
            if (state == S.Thrust) return; // não troca no meio da estocada
            base.OnUnequip();
            state = S.Idle;
            Sfx.Stop(chargeSound, 0.05f);
            if (arc != null) arc.Emitting = false;
        }

        public override bool CanSwitchOut => state != S.Thrust;

        // =====================================================================

        public override void Tick()
        {
            if (externallyDriven) return;
            float dt = Time.deltaTime;
            stateT += dt;

            if (WrathInput.FirePressed) queuedSwing = true;

            switch (state)
            {
                case S.Idle:
                    if (queuedSwing) { if (!TryAerialMove()) StartSwing(); }
                    else if (WrathInput.AltFirePressed)
                    {
                        state = S.Charging;
                        stateT = 0f;
                        chargeSound = Sfx.Play2D("weapons/sword_thrust_charge", pitchJitter: 0f, maxInstances: 1, priority: 50);
                    }
                    break;

                case S.Swing:
                    TickSwing();
                    break;

                case S.Charging:
                    if (glow != null) glow.intensity = Mathf.Lerp(0.5f, 4f, ChargeProgress);
                    if (!WrathInput.AltFireHeld)
                    {
                        Sfx.Stop(chargeSound, 0.06f);
                        if (stateT >= thrustChargeTime && player.Motor.TrySpendStamina(1f)) StartThrust();
                        else
                        {
                            state = S.Stab; stateT = 0f; hitWindowDone = false; hitThisAttack.Clear(); attackId++;
                            Sfx.Play2D("weapons/sword_swing_01", 0.8f, 1.3f, priority: 50);
                        }
                    }
                    break;

                case S.Stab:
                    if (!hitWindowDone && stateT > 0.06f)
                    {
                        hitWindowDone = true;
                        MeleeSweep(quickStabDamage, knockback, false, 0.6f, AerialCombat.SwordHit.Combo);
                    }
                    if (stateT > 0.2f) state = S.Idle;
                    break;

                case S.Launcher:
                    TickLauncher();
                    break;

                case S.AirSlam:
                    // segura a lâmina para baixo até o slam tocar o chão (ou ser cancelado por um dash)
                    if ((stateT > HelmBreakerCutTime + 0.05f && !player.Motor.IsSlamming) || stateT > 3f)
                    {
                        state = S.Idle;
                        lastSwingEnd = Time.time;
                        if (arc != null) arc.Emitting = false;
                    }
                    break;

                case S.Thrust:
                    // rede de segurança: se o motor já não está na estocada (ou passou muito do tempo), volta ao normal
                    if (player.Motor.State != MoveState.Lunge || stateT > thrustDuration + 0.3f) { OnThrustEnd(); break; }
                    ThrustHits();
                    break;
            }
        }

        void StartSwing()
        {
            queuedSwing = false;
            bool chained = Time.time - lastSwingEnd < comboWindow && swingIndex >= 0;
            swingIndex = chained ? (swingIndex + 1) % Swings.Length : 0;
            state = S.Swing;
            stateT = 0f;
            hitWindowDone = false;
            hitThisAttack.Clear();
            attackId++;
            if (arc != null) arc.Emitting = true;
            Sfx.Play2D(SwingSounds[swingIndex], 1f, swingIndex == 2 ? 0.9f : 1f, pitchJitter: 0.05f, priority: 50);
        }

        void TickSwing()
        {
            bool finisher = swingIndex == 2;
            float dur = finisher ? finisherDuration : swingDuration;
            float t = Mathf.Clamp01(stateT / dur);

            // janela de acerto: entre 25% e 70% do golpe
            if (t >= 0.25f && t <= 0.7f)
            {
                float dmg = comboDamage[Mathf.Clamp(swingIndex, 0, comboDamage.Length - 1)];
                MeleeSweep(dmg, finisher ? finisherKnockback : knockback, finisher, 1f, AerialCombat.SwordHit.Combo);
                if (finisher && !hitWindowDone && t >= 0.4f)
                {
                    hitWindowDone = true;
                    OnFinisher();
                }
            }

            if (t >= 1f)
            {
                lastSwingEnd = Time.time;
                if (arc != null) arc.Emitting = false;
                if (queuedSwing && TryAerialMove()) { }   // o clique virou lançador ou Aerial Slam
                else if (queuedSwing && swingIndex < Swings.Length - 1) StartSwing();
                else { state = S.Idle; queuedSwing = false; }
            }
        }

        // =====================================================================
        // Air Combo (as regras ficam no AerialCombat; aqui só o golpe e a animação)
        // =====================================================================

        /// <summary>O clique vira Aerial Slam (no ar, mirando para baixo) ou lançador (no chão, trás / slide)?</summary>
        bool TryAerialMove()
        {
            var aerial = Aerial;
            if (aerial == null) return false;
            if (aerial.TryHelmBreakerFromAttack()) { queuedSwing = false; return true; }   // o AerialCombat chama PlayHelmBreaker
            if (aerial.WantsLauncher()) { StartLauncher(); return true; }
            return false;
        }

        void StartLauncher()
        {
            queuedSwing = false;
            swingIndex = -1;   // depois do lançador o combo recomeça do 1º golpe
            state = S.Launcher;
            stateT = 0f;
            hitWindowDone = false;
            hitThisAttack.Clear();
            attackId++;
            if (arc != null) arc.Emitting = true;
            Sfx.Play2D(SwingSounds[2], 1f, 0.8f, pitchJitter: 0.04f, priority: 45);
        }

        void TickLauncher()
        {
            var tun = AirTuning;
            float t = Mathf.Clamp01(stateT / Mathf.Max(0.05f, tun.launcherDuration));
            if (t >= 0.2f && t <= 0.6f) MeleeSweep(tun.launcherDamage, 0f, false, 1f, AerialCombat.SwordHit.Launcher);
            if (t >= 1f)
            {
                lastSwingEnd = Time.time;
                if (arc != null) arc.Emitting = false;
                state = S.Idle;   // um clique guardado durante o lançador vira o 1º golpe do combo aéreo
            }
        }

        /// <summary>Animação do Aerial Slam (o AerialCombat chama quando o slam pega um inimigo no ar).</summary>
        public void PlayHelmBreaker()
        {
            if (externallyDriven || state == S.Thrust) return;
            if (state == S.Charging) Sfx.Stop(chargeSound, 0.05f);
            state = S.AirSlam;
            stateT = 0f;
            queuedSwing = false;
            swingIndex = -1;
            hitThisAttack.Clear();
            attackId++;
            if (arc != null) arc.Emitting = true;
            Sfx.Play2D(SwingSounds[2], 1f, 0.7f, pitchJitter: 0.03f, priority: 35);
        }

        void OnFinisher()
        {
            player.Camera.AddTrauma(0.12f);
            foreach (var e in enchantments)
            {
                if (e.effect == EnchantEffect.RadiantWave)
                {
                    Sfx.Play2D("weapons/sword_radiant_wave", priority: 40);
                    var p = Projectile.Spawn(ProjectileKind.RadiantWave, player.EyePosition + player.AimDirection * 0.8f,
                        player.AimDirection, 60f, 35f * DamageMultiplier, player.gameObject, true);
                    var vis = p.transform.Find("Visual");
                    if (vis != null) vis.localRotation = Quaternion.Euler(0f, 0f, 90f); // golpe vertical = onda vertical
                    p.lifetime = 1.2f;
                }
            }
        }

        void StartThrust()
        {
            state = S.Thrust;
            stateT = 0f;
            hitThisAttack.Clear();
            attackId++;
            if (arc != null) arc.Emitting = true;
            Sfx.Play2D("weapons/sword_thrust_release", priority: 30);
            player.Camera.Kick(14f);
            player.Motor.StartLunge(player.AimDirection, thrustSpeed, thrustDuration, OnThrustEnd);
        }

        void OnThrustEnd()
        {
            state = S.Idle;
            if (arc != null) arc.Emitting = false;
        }

        void ThrustHits()
        {
            Vector3 fwd = player.AimDirection;
            Vector3 center = player.Center + fwd * 1.2f;
            int n = Physics.OverlapSphereNonAlloc(center, 1.7f, Overlap, ~0, QueryTriggerInteraction.Ignore);
            bool any = false, flesh = false;
            for (int i = 0; i < n; i++)
            {
                var d = DamageUtil.Find(Overlap[i]);
                if (d == null || d.IsDead || d is PlayerHealth || hitThisAttack.Contains(d)) continue;
                hitThisAttack.Add(d);
                Vector3 p = Overlap[i].bounds.ClosestPoint(player.EyePosition);
                d.TakeDamage(new DamageInfo(thrustDamage * DamageMultiplier, p, fwd, DamageType.Melee | DamageType.Thrust, player.gameObject, true, 18f, "sword_thrust"));
                var aerial = Aerial;
                if (aerial != null) aerial.OnSwordHit(d, AerialCombat.SwordHit.Thrust, attackId, fwd);
                if (IsFlesh(d)) { GoreSystem.Blood(p, fwd, 50f, 0f); flesh = true; }
                any = true;
                foreach (var e in enchantments)
                    if (e.effect == EnchantEffect.Wrathfire)
                        Explosion.Create(p, 3.5f, 40f, player.gameObject, true, 10f, "wrathfire");
            }
            if (any)
            {
                Sfx.Play2D(flesh ? "weapons/sword_hit_flesh" : "weapons/sword_cut_projectile", 1f, 0.8f, priority: 30);
                TimeController.Hitstop(0.07f);
                player.Camera.AddTrauma(0.3f);
            }
            CutProjectiles(player.EyePosition, fwd, 3f, 60f);
        }

        /// <summary>Inimigo de carne (sangra). Estátuas de pedra (EnemyHealth.stone) e cristais não.</summary>
        static bool IsFlesh(IDamageable d) => d is Enemies.EnemyHealth eh && !eh.stone;

        /// <summary>Acerta tudo num cone à frente (uma vez por golpe). kind = que golpe é, para o Air Combo.</summary>
        void MeleeSweep(float damage, float kb, bool finisher, float rangeScale, AerialCombat.SwordHit kind)
        {
            var aerial = Aerial;
            Vector3 origin = player.EyePosition;
            Vector3 fwd = player.AimDirection;
            float r = range * rangeScale;
            int n = Physics.OverlapSphereNonAlloc(origin + fwd * r * 0.5f, r * 0.7f, Overlap, ~0, QueryTriggerInteraction.Ignore);
            bool any = false, flesh = false;
            for (int i = 0; i < n; i++)
            {
                var c = Overlap[i];
                var d = DamageUtil.Find(c);
                if (d == null || d.IsDead || d is PlayerHealth || hitThisAttack.Contains(d)) continue;

                Vector3 p = c.bounds.ClosestPoint(origin);
                Vector3 to = p - origin;
                float dist = to.magnitude;
                if (dist > r + 0.6f) continue;
                if (dist > 1.2f && Vector3.Angle(fwd, to) > hitAngle) continue;
                // linha de visão (não acerta através de paredes)
                if (dist > 0.3f && Physics.Raycast(origin, to / dist, out RaycastHit block, dist - 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var blocker = DamageUtil.Find(block.collider);
                    if (!ReferenceEquals(blocker, d)) continue;
                }

                hitThisAttack.Add(d);
                float dmg = damage * DamageMultiplier;
                foreach (var e in enchantments)
                    if (e.effect == EnchantEffect.Bloodthirst && IsFlesh(d)) player.Health.Heal(dmg * 0.15f);
                Vector3 hitDir = (fwd + Vector3.up * (finisher ? 0.3f : 0.1f)).normalized;
                d.TakeDamage(new DamageInfo(dmg, p, hitDir, DamageType.Melee, player.gameObject, true, kb, "sword"));
                if (aerial != null) aerial.OnSwordHit(d, kind, attackId, fwd);
                any = true;
                if (IsFlesh(d)) flesh = true;   // carne; o resto (cristais, estátuas de pedra) soa como vidro/pedra
            }

            if (any)
            {
                Sfx.Play2D(flesh ? "weapons/sword_hit_flesh" : "weapons/sword_cut_projectile", finisher ? 1f : 0.85f, finisher ? 0.85f : 1f, pitchJitter: 0.06f, priority: 40);
                TimeController.Hitstop(finisher ? 0.08f : 0.045f);
                player.Camera.AddTrauma(finisher ? 0.25f : 0.12f);
            }
            CutProjectiles(origin, fwd, r + 0.5f, hitAngle + 10f);
        }

        void CutProjectiles(Vector3 origin, Vector3 fwd, float maxDist, float maxAngle)
        {
            for (int i = Projectile.Active.Count - 1; i >= 0; i--)
            {
                var p = Projectile.Active[i];
                if (p == null || p.FromPlayer) continue;
                Vector3 to = p.transform.position - origin;
                if (to.magnitude > maxDist || Vector3.Angle(fwd, to) > maxAngle) continue;
                p.Cut();
            }
        }

        // =====================================================================
        // Animação procedural
        // =====================================================================

        void LateUpdate()
        {
            if (pivot == null || externallyDriven) return;
            float dt = Time.deltaTime;
            Vector3 targetDir, targetEdge, targetPos;
            bool snap = false;

            switch (state)
            {
                case S.Swing:
                {
                    var s = Swings[Mathf.Clamp(swingIndex, 0, Swings.Length - 1)];
                    float dur = swingIndex == 2 ? finisherDuration : swingDuration;
                    ArcPose(s, Mathf.Clamp01(stateT / dur), out targetDir, out targetEdge, out targetPos);
                    snap = true;
                    break;
                }
                case S.Launcher:
                {
                    ArcPose(LauncherArc, Mathf.Clamp01(stateT / Mathf.Max(0.05f, AirTuning.launcherDuration)), out targetDir, out targetEdge, out targetPos);
                    snap = true;
                    break;
                }
                case S.AirSlam:
                {
                    ArcPose(HelmBreakerArc, Mathf.Clamp01(stateT / HelmBreakerCutTime), out targetDir, out targetEdge, out targetPos);
                    if (stateT > HelmBreakerCutTime) targetPos += Random.insideUnitSphere * 0.006f;   // treme segurando a queda
                    snap = true;
                    break;
                }
                case S.Charging:
                {
                    float c = ChargeProgress;
                    targetDir = Vector3.Slerp(IdleDir.normalized, new Vector3(0.05f, 0.05f, 1f).normalized, 0.85f);
                    targetEdge = Vector3.up;
                    targetPos = Vector3.Lerp(IdlePos, new Vector3(0.28f, -0.3f, 0.18f), c) + Random.insideUnitSphere * 0.004f * c;
                    break;
                }
                case S.Stab:
                case S.Thrust:
                {
                    targetDir = new Vector3(0.02f, 0.02f, 1f).normalized;
                    targetEdge = Vector3.up;
                    targetPos = new Vector3(0.12f, -0.26f, 0.8f);
                    snap = state == S.Thrust;
                    break;
                }
                default:
                {
                    float breathe = Mathf.Sin(Time.time * 1.6f) * 0.008f;
                    targetDir = IdleDir.normalized;
                    targetEdge = idleEdge;
                    targetPos = IdlePos + new Vector3(0f, breathe, 0f);
                    break;
                }
            }

            if (snap)
            {
                curDir = targetDir; curEdge = targetEdge; curPos = targetPos;
            }
            else
            {
                float k = 1f - Mathf.Exp(-(state == S.Stab ? 30f : 14f) * dt);
                curDir = Vector3.Slerp(curDir, targetDir, k);
                curEdge = Vector3.Slerp(curEdge, targetEdge, k);
                curPos = Vector3.Lerp(curPos, targetPos, k);
            }

            pivot.localPosition = curPos;
            pivot.localRotation = Quaternion.LookRotation(curDir, curEdge);

            if (glow != null && state != S.Charging)
                glow.intensity = Mathf.Lerp(glow.intensity, enchantments.Count > 0 ? 1.2f : 0f, 1f - Mathf.Exp(-8f * dt));
        }

        /// <summary>Pose ao longo de um arco (t de 0 a 1, com easing): direção da lâmina, fio e posição da mão.</summary>
        void ArcPose(Arc s, float t, out Vector3 dir, out Vector3 edge, out Vector3 pos)
        {
            float e = t * t * (3f - 2f * t);
            Vector3 d0 = ArcDir(s, e);
            Vector3 d1 = ArcDir(s, Mathf.Min(1f, e + 0.05f));
            dir = d0;
            edge = (d1 - d0).sqrMagnitude > 0.00001f ? (d1 - d0).normalized : curEdge;
            pos = Vector3.Lerp(s.handA, s.handB, e);
        }

        static Vector3 ArcDir(Arc s, float t)
        {
            return t < 0.5f
                ? Vector3.Slerp(s.a.normalized, s.mid.normalized, t * 2f)
                : Vector3.Slerp(s.mid.normalized, s.b.normalized, (t - 0.5f) * 2f);
        }

        // =====================================================================
        // Encantamentos
        // =====================================================================

        public void AddEnchantment(SwordEnchantment e)
        {
            if (e == null) return;
            // a mesma relíquia (mesmo círculo) não acumula: pode vir do save e ser pega de novo na luta
            if (!enchantments.Exists(x => x.circle == e.circle)) enchantments.Add(e);
            RefreshEnchantVisuals();
            GameEvents.RaiseEnchantmentGained(e);
        }

        void RefreshEnchantVisuals()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            Color c = Color.black;
            foreach (var e in enchantments) c += e.color;
            if (enchantments.Count > 0) c /= enchantments.Count;

            if (bladeRenderer != null)
            {
                bladeRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", enchantments.Count > 0 ? c * 1.6f : new Color(1f, 0.75f, 0.35f) * 0.6f);
                bladeRenderer.SetPropertyBlock(mpb);
            }
            if (gemRenderer != null && enchantments.Count > 0)
            {
                gemRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", c * 5f);
                gemRenderer.SetPropertyBlock(mpb);
            }
            if (relicSockets != null) relicSockets.SetEnchantments(enchantments);
            if (glow != null && enchantments.Count > 0) glow.color = c;
        }
    }
}
