using System;
using UnityEngine;
using Wrath.Player;

namespace Wrath.Levels
{
    /// <summary>
    /// Altar de pedra do Ato 1 com a Espada do Éden cravada. Basta chegar perto: o jogador pega as armas
    /// (PlayerWeapons.Arm), a espada some do altar e a luz dele apaga. Taken avisa o lobby (o poço acende).
    /// Sem texto na tela: faz parte do tutorial silencioso (o brilho do altar chama o jogador).
    /// </summary>
    public class WeaponAltar : MonoBehaviour
    {
        public float pickupRadius = 2.2f;
        public GameObject swordProp;
        public Light glow;

        public bool IsTaken { get; private set; }
        public event Action Taken;

        void Update()
        {
            if (IsTaken) return;
            var p = WrathPlayer.Instance;
            if (p == null || p.Health.IsDead) return;
            Vector3 d = p.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2.5f) return;
            d.y = 0f;
            if (d.magnitude > pickupRadius) return;
            Take(p);
        }

        /// <summary>Entrega as armas. Também usado ao recomeçar direto na arena (o altar já foi usado).</summary>
        public void Take(WrathPlayer p)
        {
            if (IsTaken) return;
            IsTaken = true;
            if (p != null) p.Weapons.Arm();
            if (swordProp != null) swordProp.SetActive(false);
            if (glow != null) glow.enabled = false;
            Taken?.Invoke();
        }
    }
}
