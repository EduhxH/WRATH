using UnityEngine;

namespace Wrath.Player
{
    /// <summary>
    /// Ponto de acesso ao jogador (WrathPlayer.Instance) e lista dos componentes dele.
    /// Basta adicionar este componente num GameObject vazio: o resto é adicionado automaticamente.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(CharacterController), typeof(PlayerMotor), typeof(PlayerCamera))]
    [RequireComponent(typeof(PlayerHealth), typeof(PlayerWeapons), typeof(PlayerParry))]
    public class WrathPlayer : MonoBehaviour
    {
        public static WrathPlayer Instance { get; private set; }

        public PlayerMotor Motor { get; private set; }
        public PlayerCamera Camera { get; private set; }
        public PlayerHealth Health { get; private set; }
        public PlayerWeapons Weapons { get; private set; }
        public PlayerParry Parry { get; private set; }
        public CharacterController Controller { get; private set; }
        /// <summary>Air Combo da espada (lançador, juggle, Aerial Slam). Adicionado sozinho se faltar.</summary>
        public AerialCombat Aerial { get; private set; }

        public Vector3 Center => transform.position + Vector3.up * (Motor != null ? Motor.CurrentHeight * 0.5f : 0.9f);
        public Vector3 EyePosition => Camera != null && Camera.Cam != null ? Camera.Cam.transform.position : transform.position + Vector3.up * 1.6f;
        public Vector3 AimDirection => Camera != null && Camera.Cam != null ? Camera.Cam.transform.forward : transform.forward;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            // Camada "Ignore Raycast": os raycasts padrão (tiros, mira, chão) ignoram o próprio jogador.
            gameObject.layer = 2;
            Controller = GetComponent<CharacterController>();
            Motor = GetComponent<PlayerMotor>();
            Camera = GetComponent<PlayerCamera>();
            Health = GetComponent<PlayerHealth>();
            Weapons = GetComponent<PlayerWeapons>();
            Parry = GetComponent<PlayerParry>();
            if (GetComponent<PlayerAudio>() == null) gameObject.AddComponent<PlayerAudio>();   // sons (a cena salva não tem o componente)
            // Air Combo: o Player_Master salvo pode não ter o componente; ele mesmo se desliga no Ato 3/4 e no epílogo
            Aerial = GetComponent<AerialCombat>();
            if (Aerial == null) Aerial = gameObject.AddComponent<AerialCombat>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Ponto para onde a mira aponta (raycast da câmera).</summary>
        public Vector3 AimPoint(float maxDistance = 300f)
        {
            Vector3 o = EyePosition, d = AimDirection;
            if (Physics.Raycast(o, d, out RaycastHit hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point;
            return o + d * maxDistance;
        }
    }
}
