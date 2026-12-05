using System;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;
using Wrath.Enemies;
using Wrath.Player;
using Wrath.Weapons;

namespace Wrath.Act4
{
    /// <summary>
    /// A Espada do Éden no Ato 4. Pilota a SwordOfEden (ExternallyDriven = true: o combo normal some).
    ///
    ///  • Botão direito / LT (segurar) = ERGUER À LUZ. A ponta junta luz dourada e solta um feixe. É uma bússola:
    ///    apontando para longe do alvo, o feixe é um cone largo e fraco; perto do alvo ele se estreita, brilha, toca
    ///    um sino e se curva até o alvo. O alvo muda com a situação:
    ///      - jogador nas ilhas, Colosso voando → os OLHOS dele (luz nos olhos por glareToProvoke segundos o provoca);
    ///      - Colosso apoiado com a asa na ilha → o pé da RAMPA;
    ///      - jogador em cima do Colosso → o SIGILO atual.
    ///    Não funciona agarrado (as duas mãos estão ocupadas).
    ///  • Botão esquerdo / RT (segurar) = CARREGAR a estocada (a lâmina recua e treme cada vez mais), soltar = CRAVAR.
    ///    Funciona agarrado. Dano no Sigilo = stabDamage × (0,15 + 0,85 × carga^1,5): 2 estocadas cheias, mais se apressadas.
    ///    Cada acerto cura o jogador (stabHeal), com hitstop, tremor e o "hit confirmado" do HUD.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class SotCSwordController : MonoBehaviour
    {
        public enum Mode { Idle, Raise, Charge, Plunge, Recover }
        public enum CompassKind { None, Eyes, Ramp, Sigil }

        public static SotCSwordController Instance { get; private set; }

        public Act4Tuning tuning = new Act4Tuning();
        [Tooltip("Distância máxima para a luz refletida alcançar os olhos do Colosso.")]
        public float glareRange = 260f;
        [Tooltip("Ângulo (graus) entre a mira e o alvo em que a bússola fica totalmente focada.")]
        public float focusInner = 4f;
        [Tooltip("Ângulo (graus) a partir do qual a bússola não reage mais.")]
        public float focusOuter = 35f;

        public Mode Current { get; private set; } = Mode.Idle;
        /// <summary>0..1: quanto a espada está erguida (transição suave).</summary>
        public float RaiseAmount { get; private set; }
        /// <summary>0..1: o feixe apontando para o alvo da bússola.</summary>
        public float Focus { get; private set; }
        /// <summary>0..1: carga da estocada (só enquanto carrega).</summary>
        public float Charge01 => Current == Mode.Charge ? Mathf.Clamp01(stateT / Mathf.Max(0.05f, tuning.chargeTime)) : 0f;
        public bool Raising => Current == Mode.Raise;
        public bool Charging => Current == Mode.Charge;
        public CompassKind Kind { get; private set; }
        public Vector3 CompassTarget { get; private set; }
        /// <summary>Ligado = a espada não responde (cenas, fim do ato).</summary>
        public bool Locked { get; set; }
        public SwordOfEden Sword => sword;

        /// <summary>Estocada acertou um Sigilo (sigilo, quebrou?).</summary>
        public event Action<Sigil, bool> StabHit;
        public event Action StabMissed;
        /// <summary>A bússola travou no alvo (o feixe se estreitou).</summary>
        public event Action<CompassKind> FocusLocked;

        WrathPlayer player;
        SwordOfEden sword;
        ColossusBossController boss;
        ColossusClimbAndStamina climb;

        float stateT, releasedCharge;
        bool hitDone, fireWasHeld, fullChargePinged, focusArmed = true;
        SfxHandle chargeSound;

        Vector3 curDir, curEdge, curPos;
        bool poseInit;

        MeshRenderer beam, glint;
        static Mesh beamMesh;

        static readonly Vector3 RaiseDir = new Vector3(0.03f, 0.62f, 0.78f).normalized;
        static readonly Vector3 RaisePos = new Vector3(0.08f, -0.3f, 0.5f);
        static readonly Vector3 ChargeDir = new Vector3(0.04f, 0.06f, 1f).normalized;
        static readonly Vector3 ChargePos = new Vector3(0.3f, -0.32f, 0.08f);
        static readonly Vector3 PlungeDir = new Vector3(0.02f, -0.02f, 1f).normalized;
        static readonly Vector3 PlungePos = new Vector3(0.12f, -0.26f, 0.85f);
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            beamMesh = null;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Sfx.Stop(chargeSound, 0.05f);
        }

        void OnDisable()
        {
            if (sword != null) sword.ExternallyDriven = false;
            if (beam != null) beam.enabled = false;
            if (glint != null) glint.enabled = false;
            Sfx.Stop(chargeSound, 0.05f);
        }

        public void Init(Act4Tuning t, ColossusBossController b, ColossusClimbAndStamina c)
        {
            if (t != null) tuning = t;
            boss = b;
            climb = c;
        }

        /// <summary>Volta ao repouso (checkpoint, fim).</summary>
        public void ResetState()
        {
            Current = Mode.Idle;
            stateT = 0f;
            RaiseAmount = 0f;
            Focus = 0f;
            Sfx.Stop(chargeSound, 0.05f);
            if (sword != null && sword.SwingTrail != null) sword.SwingTrail.Emitting = false;
        }

        bool EnsureSword()
        {
            if (player == null) player = WrathPlayer.Instance;
            if (player == null || player.Weapons == null) return false;
            if (sword == null)
            {
                sword = player.Weapons.Sword;
                if (sword == null) return false;
            }
            if (!sword.ExternallyDriven) sword.ExternallyDriven = true;
            if (sword.Pivot != null && !poseInit)
            {
                poseInit = true;
                curPos = sword.Pivot.localPosition;
                curDir = sword.Pivot.localRotation * Vector3.forward;
                curEdge = sword.Pivot.localRotation * Vector3.up;
            }
            return sword.IsEquipped;
        }

        // =====================================================================
        // Input e estados
        // =====================================================================

        void Update()
        {
            float dt = Time.deltaTime;
            if (!EnsureSword()) return;
            if (TimeController.Paused) return;

            // agarrado ao Colosso dá para carregar e estocar (o Sigilo I fica do lado da faixa de runas)
            bool gripping = climb != null && climb.IsGripping;
            bool can = !Locked && !player.Health.IsDead && WrathInput.GameplayEnabled && (!player.Motor.ExternalControl || gripping);
            bool fireHeld = can && WrathInput.FireHeld;
            bool altHeld = can && WrathInput.AltFireHeld;
            stateT += dt;

            switch (Current)
            {
                case Mode.Idle:
                case Mode.Raise:
                    if (fireHeld && !fireWasHeld) BeginCharge();
                    else
                    {
                        Mode want = altHeld && !gripping ? Mode.Raise : Mode.Idle;
                        if (want != Current) { Current = want; stateT = 0f; }
                    }
                    break;
                case Mode.Charge:
                    if (!can) { CancelCharge(); break; }
                    if (Charge01 >= 1f && !fullChargePinged)
                    {
                        fullChargePinged = true;
                        AbyssAudio.Play2D(AbyssSfx.Reveal, 0.35f, 1.8f);
                        if (sword.Tip != null) AngelFX.Flash(sword.Tip.position, 0.25f, AbyssKit.GoldGlow, 0.12f, 0.6f);
                    }
                    if (!fireHeld) Release();
                    break;
                case Mode.Plunge:
                    if (!hitDone && stateT >= tuning.plungeTime * 0.45f)
                    {
                        hitDone = true;
                        DoStab();
                    }
                    if (stateT >= tuning.plungeTime)
                    {
                        Current = Mode.Recover;
                        stateT = 0f;
                        if (sword.SwingTrail != null) sword.SwingTrail.Emitting = false;
                    }
                    break;
                case Mode.Recover:
                    if (stateT >= 0.28f) { Current = Mode.Idle; stateT = 0f; }
                    break;
            }
            fireWasHeld = fireHeld;

            RaiseAmount = Mathf.MoveTowards(RaiseAmount, Current == Mode.Raise ? 1f : 0f, dt * (Current == Mode.Raise ? 3f : 5f));
            UpdateCompass(dt);
            UpdateAudio();
        }

        void BeginCharge()
        {
            Current = Mode.Charge;
            stateT = 0f;
            fullChargePinged = false;
            Sfx.Stop(chargeSound, 0.05f);
            chargeSound = Sfx.Play2D("weapons/sword_thrust_charge", 0.9f, 0.9f, pitchJitter: 0f, maxInstances: 1, priority: 50);
        }

        void CancelCharge()
        {
            Sfx.Stop(chargeSound, 0.1f);
            Current = Mode.Idle;
            stateT = 0f;
        }

        void Release()
        {
            releasedCharge = Charge01;
            Sfx.Stop(chargeSound, 0.04f);
            Sfx.Play2D("weapons/sword_thrust_release", 0.8f + 0.2f * releasedCharge, 1.1f - 0.15f * releasedCharge, priority: 30);
            player.Camera.Kick(4f + 6f * releasedCharge);
            Current = Mode.Plunge;
            stateT = 0f;
            hitDone = false;
            if (sword.SwingTrail != null) sword.SwingTrail.Emitting = releasedCharge > 0.3f;
        }

        // =====================================================================
        // Estocada
        // =====================================================================

        void DoStab()
        {
            float c = releasedCharge;
            float damage = tuning.stabDamage * (0.15f + 0.85f * Mathf.Pow(c, 1.5f));
            Vector3 eye = player.EyePosition;
            Vector3 aim = player.AimDirection;
            var s = FindStabTarget(eye, aim);
            if (s != null)
            {
                Vector3 point = s.Center + s.Normal * 0.2f;
                bool broke = s.Stab(damage, point);
                TimeController.Hitstop(0.07f + 0.06f * c);
                player.Camera.AddTrauma(0.2f + 0.3f * c);
                player.Camera.Kick(-3f - 5f * c);
                GameEvents.RaiseHitConfirmed();
                player.Health.Heal(tuning.stabHeal * (0.4f + 0.6f * c));
                Sfx.Play2D("weapons/sword_hit_flesh", 0.9f, 0.75f, pitchJitter: 0.05f, priority: 30);
                AngelFX.Burst(point, s.Normal, 14 + Mathf.RoundToInt(20f * c), AbyssKit.GoldGlow, 3f, 9f, 0.7f, 0.04f, 0.14f, 0.25f, 0.6f);
                StabHit?.Invoke(s, broke);
                return;
            }
            // pedra/bloco: tinido e faíscas
            if (Physics.SphereCast(eye, 0.15f, aim, out RaycastHit hit, tuning.stabRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                AbyssAudio.At(AbyssSfx.Clack, hit.point, 0.8f, 0.7f, 40f);
                AngelFX.Burst(hit.point, hit.normal, 10, new Color(2f, 1.9f, 1.6f), 2f, 6f, 0.8f, 0.03f, 0.08f, 0.15f, 0.35f);
                player.Camera.AddTrauma(0.1f);
            }
            StabMissed?.Invoke();
        }

        /// <summary>O Sigilo atual, se a estocada alcança: primeiro a casca física (gatilho), depois uma tolerância de mira.</summary>
        Sigil FindStabTarget(Vector3 eye, Vector3 aim)
        {
            var s = boss != null ? boss.CurrentSigil : null;
            if (s == null || !s.Active || s.Broken) return null;

            int n = Physics.SphereCastNonAlloc(eye, tuning.stabRadius, aim, Hits, tuning.stabRange + 0.6f, Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
                if (Hits[i].collider != null && Hits[i].collider.isTrigger && Hits[i].collider.GetComponentInParent<Sigil>() == s) return s;

            // dentro do gatilho (o SphereCast não acha o que já começa encostado) ou mira um pouco torta
            Vector3 c = s.Center + s.Normal * 0.4f;
            Vector3 to = c - eye;
            float d = to.magnitude;
            if (d > tuning.stabRange + 0.8f) return null;
            if (d > 0.6f && Vector3.Angle(aim, to) > 38f) return null;
            if (Vector3.Dot(s.Normal, eye - s.Center) < -0.1f) return null;   // atrás da superfície
            if (d > 1.4f && Physics.Linecast(eye, c, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;
            return s;
        }

        // =====================================================================
        // Bússola de luz e reflexo nos olhos
        // =====================================================================

        void UpdateCompass(float dt)
        {
            Kind = PickTarget(out Vector3 target);
            CompassTarget = target;
            Vector3 eye = player.EyePosition;
            Vector3 aim = player.AimDirection;
            float f = 0f;
            if (Kind != CompassKind.None)
            {
                float angle = Vector3.Angle(aim, target - eye);
                f = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(focusInner, focusOuter, angle));
            }
            Focus = Mathf.MoveTowards(Focus, RaiseAmount > 0.5f ? f : 0f, dt * 3f);

            if (Focus > 0.85f && focusArmed && Current == Mode.Raise)
            {
                focusArmed = false;
                AbyssAudio.Play2D(AbyssSfx.Reveal, 0.3f, 1.5f);
                AbyssAudio.Chime(target, 7, 0.6f);
                FocusLocked?.Invoke(Kind);
            }
            else if (Focus < 0.5f) focusArmed = true;

            // reflexo nos olhos: espada erguida, mira dentro do cone, olhos à vista
            if (Current == Mode.Raise && RaiseAmount > 0.8f && boss != null && boss.CanBeProvoked)
            {
                Vector3 eyes = boss.EyePosition;
                Vector3 to = eyes - eye;
                if (to.magnitude < glareRange && Vector3.Angle(aim, to) < tuning.glareCone && CanSee(eye, eyes))
                    boss.ReceiveGlare(dt);
            }
        }

        CompassKind PickTarget(out Vector3 target)
        {
            target = Vector3.zero;
            if (boss == null) return CompassKind.None;
            var st = boss.Current;
            if (st == ColossusBossController.State.Dormant || st == ColossusBossController.State.Transforming || st == ColossusBossController.State.Dying)
                return CompassKind.None;
            bool aboard = boss.PlayerAboard || (climb != null && climb.OnColossus);
            if (aboard)
            {
                var s = boss.CurrentSigil;
                if (s == null || !s.Active) return CompassKind.None;
                target = s.Center;
                return CompassKind.Sigil;
            }
            if (st == ColossusBossController.State.Planted || st == ColossusBossController.State.Diving)
            {
                target = boss.Body.PlantPoint + Vector3.up * 0.8f;
                return CompassKind.Ramp;
            }
            target = boss.EyePosition;
            return CompassKind.Eyes;
        }

        bool CanSee(Vector3 from, Vector3 eyes)
        {
            if (!Physics.Linecast(from, eyes, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            // bateu no próprio Colosso perto dos olhos: conta
            return hit.collider.GetComponentInParent<ColossusBody>() != null && (hit.point - eyes).sqrMagnitude < 9f;
        }

        void UpdateAudio()
        {
            var audio = AbyssAudio.Instance;
            if (audio == null) return;
            audio.BeamLevel = RaiseAmount * (0.3f + 0.7f * Focus);
            audio.BeamPitch = 0.85f + 0.55f * Focus;
        }

        // =====================================================================
        // Pose da espada e o feixe
        // =====================================================================

        void LateUpdate()
        {
            if (sword == null || sword.Pivot == null || !sword.IsEquipped || !sword.ExternallyDriven) { HideBeam(); return; }
            float dt = Time.deltaTime;
            Vector3 tDir, tEdge, tPos;
            float rate = 14f;
            bool snap = false;

            switch (Current)
            {
                case Mode.Charge:
                {
                    float c = Charge01;
                    float tremble = 0.002f + 0.012f * c * c;
                    tDir = (Vector3.Slerp(SwordOfEden.RestDirection, ChargeDir, 0.85f) + UnityEngine.Random.insideUnitSphere * tremble * 2f).normalized;
                    tEdge = Vector3.up;
                    tPos = Vector3.Lerp(SwordOfEden.RestPosition, ChargePos, AbyssKit.EaseOutCubic(c)) + UnityEngine.Random.insideUnitSphere * tremble;
                    rate = 18f;
                    break;
                }
                case Mode.Plunge:
                    tDir = PlungeDir;
                    tEdge = Vector3.up;
                    tPos = PlungePos;
                    snap = stateT < tuning.plungeTime * 0.6f;
                    break;
                case Mode.Recover:
                    tDir = SwordOfEden.RestDirection;
                    tEdge = sword.RestEdge;
                    tPos = SwordOfEden.RestPosition;
                    rate = 9f;
                    break;
                default:
                {
                    float r = AbyssKit.EaseInOut(RaiseAmount);
                    float breathe = Mathf.Sin(Time.time * 1.6f) * 0.008f;
                    Vector3 raisePos = RaisePos + new Vector3(0f, Mathf.Sin(Time.time * 2.1f) * 0.006f, 0f);
                    tDir = Vector3.Slerp(SwordOfEden.RestDirection, RaiseDir, r);
                    tPos = Vector3.Lerp(SwordOfEden.RestPosition + new Vector3(0f, breathe, 0f), raisePos, r);
                    Vector3 raiseEdge = Vector3.Cross(RaiseDir, -RaisePos.normalized).normalized;
                    tEdge = Vector3.Slerp(sword.RestEdge, raiseEdge, r);
                    break;
                }
            }

            if (snap)
            {
                curDir = tDir; curEdge = tEdge; curPos = tPos;
            }
            else
            {
                float k = 1f - Mathf.Exp(-rate * dt);
                curDir = Vector3.Slerp(curDir, tDir, k);
                curEdge = Vector3.Slerp(curEdge, tEdge, k);
                curPos = Vector3.Lerp(curPos, tPos, k);
            }
            if (curDir.sqrMagnitude < 0.0001f) curDir = Vector3.forward;
            sword.Pivot.localPosition = curPos;
            sword.Pivot.localRotation = Quaternion.LookRotation(curDir, curEdge);

            UpdateBladeLight(dt);
            UpdateBeam();
        }

        void UpdateBladeLight(float dt)
        {
            var glow = sword.BladeLight;
            if (glow == null) return;
            float want = Current == Mode.Charge ? Mathf.Lerp(0.5f, 4f, Charge01)
                : RaiseAmount * (1.5f + 3f * Focus);
            glow.color = new Color(1f, 0.82f, 0.5f);
            glow.intensity = Mathf.Lerp(glow.intensity, want, 1f - Mathf.Exp(-10f * dt));
        }

        void UpdateBeam()
        {
            if (RaiseAmount < 0.02f) { HideBeam(); return; }
            EnsureBeam();
            var cam = player.Camera != null ? player.Camera.Cam : null;
            if (cam == null) { HideBeam(); return; }

            Vector3 eye = cam.transform.position;
            Vector3 aim = cam.transform.forward;
            Vector3 origin = sword.Tip != null ? sword.Tip.position : eye + aim * 0.3f;
            Vector3 dir = aim;
            float len = Mathf.Lerp(16f, 70f, Focus);
            if (Kind != CompassKind.None && Focus > 0.6f)
            {
                // focado: o feixe se curva até o alvo e termina nele
                Vector3 toTarget = CompassTarget - origin;
                float bend = Mathf.InverseLerp(0.6f, 1f, Focus);
                dir = Vector3.Slerp(aim, toTarget.normalized, bend).normalized;
                len = Mathf.Lerp(len, Mathf.Min(toTarget.magnitude, 400f), bend);
            }
            float width = Mathf.Lerp(7f, 0.6f, Focus) * RaiseAmount;

            // cilindro "virado para a câmera": o plano do feixe contém o eixo e encara o olho
            Vector3 toCam = eye - origin;
            Vector3 normal = toCam - Vector3.Dot(toCam, dir) * dir;
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(dir, Vector3.right);
            beam.enabled = true;
            beam.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(dir, normal.normalized));
            beam.transform.localScale = new Vector3(width, 1f, len);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
            AbyssKit.SetColor(beam, AbyssKit.BeamColor * (RaiseAmount * Mathf.Lerp(0.22f, 1.1f, Focus) * pulse));

            glint.enabled = true;
            glint.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(origin - eye, cam.transform.up));
            float g = (0.02f + 0.05f * Focus) * RaiseAmount * (0.9f + 0.1f * Mathf.Sin(Time.time * 23f));
            glint.transform.localScale = new Vector3(g, g, g);
            AbyssKit.SetColor(glint, AbyssKit.GoldGlow * (0.6f + 1.4f * Focus));
        }

        void HideBeam()
        {
            if (beam != null) beam.enabled = false;
            if (glint != null) glint.enabled = false;
        }

        void EnsureBeam()
        {
            if (beam != null) return;
            beam = AbyssKit.GlowObject(transform, "SwordBeam", BeamMesh, Vector3.zero, Vector3.one, AbyssKit.BeamColor, AbyssKit.Beam);
            glint = AbyssKit.GlowObject(transform, "SwordGlint", AbyssKit.QuadXY, Vector3.zero, Vector3.one * 0.05f, AbyssKit.GoldGlow, AbyssKit.Beam);
            beam.shadowCastingMode = ShadowCastingMode.Off;
            glint.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// Leque de luz no plano XZ: Z = 0..1 ao longo do feixe, X = largura (quase um ponto na ponta da espada,
        /// abrindo até ±0,5). UV.y fixo no meio da textura suave = borda macia só na largura; a cor de vértice apaga no fim.
        /// </summary>
        static Mesh BeamMesh
        {
            get
            {
                if (beamMesh != null) return beamMesh;
                float[] z = { 0f, 0.08f, 0.45f, 1f };
                float[] hw = { 0.004f, 0.07f, 0.3f, 0.5f };
                float[] a = { 1f, 0.95f, 0.5f, 0f };
                var v = new Vector3[8];
                var uv = new Vector2[8];
                var col = new Color[8];
                for (int i = 0; i < 4; i++)
                {
                    v[i * 2] = new Vector3(-hw[i], 0f, z[i]);
                    v[i * 2 + 1] = new Vector3(hw[i], 0f, z[i]);
                    uv[i * 2] = new Vector2(0f, 0.5f);
                    uv[i * 2 + 1] = new Vector2(1f, 0.5f);
                    col[i * 2] = col[i * 2 + 1] = new Color(1f, 1f, 1f, a[i]);
                }
                var tris = new int[18];
                for (int i = 0; i < 3; i++)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
                beamMesh = new Mesh { name = "SwordBeam" };
                beamMesh.vertices = v;
                beamMesh.uv = uv;
                beamMesh.colors = col;
                beamMesh.triangles = tris;
                beamMesh.RecalculateNormals();
                beamMesh.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(1f, 0.2f, 1f));
                return beamMesh;
            }
        }
    }
}
