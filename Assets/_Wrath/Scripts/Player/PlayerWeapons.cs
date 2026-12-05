using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Weapons;

namespace Wrath.Player
{
    /// <summary>
    /// Inventário de armas: troca (1-4 / roda), animação de sacar e balanço do viewmodel.
    /// Se não houver armas como filhas do Viewmodel, cria o arsenal padrão:
    /// 1 Espada do Éden | 2 Escopeta | 3 Pregadora | 4 Lança-Foguetes.
    /// Pode começar desarmado (startArmed = false): no Ato 1 as armas vêm do altar (Arm()).
    /// </summary>
    [RequireComponent(typeof(PlayerCamera))]
    public class PlayerWeapons : MonoBehaviour
    {
        public float swayAmount = 0.02f;
        public float swayRotation = 2.5f;
        public float bobAmount = 0.025f;
        public float drawTime = 0.22f;
        [Tooltip("Encolhe as armas em volta do olho. Na tela fica idêntico (perspectiva), mas a arma fica a menos de 40 cm " +
                 "do olho e não atravessa paredes. Os modelos continuam sendo feitos/posicionados em escala real.")]
        [Range(0.05f, 1f)] public float viewmodelScale = 0.2f;
        [Tooltip("Desligado = começa sem arma na mão (o Ato 1 entrega as armas no altar com Arm()).")]
        public bool startArmed = true;
        [Tooltip("Ligado = 1-4, roda e Y não trocam de arma (Ato 4: só a Espada do Éden).")]
        public bool switchingLocked;

        public float ViewmodelScale => Mathf.Clamp(viewmodelScale, 0.05f, 1f);
        public List<Weapon> Weapons { get; } = new List<Weapon>();
        public Weapon Current => current >= 0 && current < Weapons.Count ? Weapons[current] : null;
        public int CurrentIndex => current;
        public SwordOfEden Sword { get; private set; }
        public bool IsArmed { get; private set; }

        WrathPlayer player;
        PlayerCamera cam;
        int current = -1;
        float drawT = 1f;
        Vector3 swayPos;
        Quaternion swayRot = Quaternion.identity;
        float bobPhase;
        SfxHandle drawSound;

        void Start()
        {
            player = GetComponent<WrathPlayer>();
            cam = GetComponent<PlayerCamera>();

            Weapons.AddRange(cam.ViewmodelRoot.GetComponentsInChildren<Weapon>(true));
            if (Weapons.Count == 0) CreateDefaultArsenal();

            foreach (var w in Weapons)
            {
                w.Initialize(player);
                if (w is SwordOfEden s && Sword == null) Sword = s;
            }
            if (startArmed && Weapons.Count > 0)
            {
                IsArmed = true;
                Equip(0, true);
            }
        }

        /// <summary>Entrega as armas (altar do Ato 1). A primeira sobe na tela com a animação de sacar.</summary>
        public void Arm()
        {
            if (IsArmed) return;
            startArmed = true;
            if (Weapons.Count == 0) return;   // o Start ainda não rodou: ele arma sozinho
            IsArmed = true;
            Equip(0);
        }

        void CreateDefaultArsenal()
        {
            Weapons.Add(Create<SwordOfEden>("1_SwordOfEden"));
            var shotgun = Create<GunWeapon>("2_Shotgun"); GunWeapon.ApplyPreset(shotgun, GunWeapon.Preset.Shotgun); Weapons.Add(shotgun);
            var nailgun = Create<GunWeapon>("3_Nailgun"); GunWeapon.ApplyPreset(nailgun, GunWeapon.Preset.Nailgun); Weapons.Add(nailgun);
            var rocket = Create<GunWeapon>("4_RocketLauncher"); GunWeapon.ApplyPreset(rocket, GunWeapon.Preset.RocketLauncher); Weapons.Add(rocket);
        }

        T Create<T>(string name) where T : Weapon
        {
            var go = new GameObject(name);
            go.transform.SetParent(cam.ViewmodelRoot, false);
            return go.AddComponent<T>();
        }

        void Update()
        {
            if (player == null || !IsArmed || player.Health.IsDead || TimeController.Paused) return;

            int slot = switchingLocked ? -1 : WrathInput.WeaponSlotPressed;
            int cycle = switchingLocked ? 0 : WrathInput.WeaponCycle;
            if (slot >= 0 && slot < Weapons.Count && slot != current) Equip(slot);
            else if (cycle != 0 && Weapons.Count > 1) Equip((current + cycle + Weapons.Count) % Weapons.Count);

            if (drawT < 1f) drawT = Mathf.Min(1f, drawT + Time.deltaTime / drawTime);
            if (drawT > 0.5f) Current?.Tick();
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.deltaTime;
            Vector2 look = TimeController.Paused ? Vector2.zero : WrathInput.LookDelta;

            // atraso do viewmodel ao girar a câmera
            Vector3 targetPos = new Vector3(-look.x, -look.y, 0f) * swayAmount * 0.1f;
            targetPos = Vector3.ClampMagnitude(targetPos, 0.06f);
            swayPos = Vector3.Lerp(swayPos, targetPos, 1f - Mathf.Exp(-10f * dt));
            Quaternion targetRot = Quaternion.Euler(Mathf.Clamp(look.y * swayRotation * 0.3f, -6f, 6f), Mathf.Clamp(-look.x * swayRotation * 0.3f, -6f, 6f), 0f);
            swayRot = Quaternion.Slerp(swayRot, targetRot, 1f - Mathf.Exp(-10f * dt));

            // balanço ao correr
            Vector3 bob = Vector3.zero;
            var m = player != null ? player.Motor : null;
            if (m != null && m.IsGrounded && m.State == MoveState.Normal && m.HorizontalSpeed > 1f)
            {
                bobPhase += dt * 11f * Mathf.Clamp01(m.HorizontalSpeed / m.runSpeed);
                bob = new Vector3(Mathf.Cos(bobPhase) * bobAmount, Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmount, 0f);
            }
            if (m != null && m.IsSliding) bob += new Vector3(-0.04f, -0.03f, 0f);

            // animação de sacar a arma (sobe de baixo da tela)
            float draw = 1f - drawT;
            Vector3 drawOffset = new Vector3(0f, -0.35f, -0.1f) * draw * draw;
            Quaternion drawRot = Quaternion.Euler(35f * draw * draw, 0f, 0f);

            float s = ViewmodelScale;
            cam.ViewmodelRoot.localScale = new Vector3(s, s, s);
            cam.ViewmodelRoot.localPosition = (swayPos + bob + drawOffset) * s;
            cam.ViewmodelRoot.localRotation = swayRot * drawRot;
        }

        public void Equip(int index, bool instant = false)
        {
            if (index < 0 || index >= Weapons.Count) return;
            if (Current != null)
            {
                if (!Current.CanSwitchOut) return;
                Current.OnUnequip();
            }
            current = index;
            Current.OnEquip();
            drawT = instant ? 1f : 0f;
            if (!instant)
            {
                // som de sacar: weapons/<weaponId>_draw (girar a roda rápido corta o anterior)
                Sfx.Stop(drawSound, 0.05f);
                drawSound = Sfx.Play2D("weapons/" + Current.weaponId + "_draw", pitchJitter: 0.03f, maxInstances: 2, priority: 60);
            }
        }
    }
}
