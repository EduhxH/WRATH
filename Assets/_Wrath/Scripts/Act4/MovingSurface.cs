using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>
    /// Superfície que se move e carrega o jogador: ossos do Colosso, ilhas de resgate subindo, placas do dorso.
    /// O ColossusClimbAndStamina usa a superfície em que o jogador pisa (ou agarra) como referencial: o movimento dela
    /// é aplicado ao jogador antes do PlayerMotor (sem colisão, como um elevador) e continua no ar por
    /// airborneFollow segundos (inércia), no referencial AirFrame (o corpo inteiro do Colosso, não a placa que mexe).
    /// Quem move a superfície só muda o transform no Update (ordem ≤ -70); o Physics.SyncTransforms vem depois (-60).
    /// Use um Rigidbody cinemático no mesmo objeto: mover colisores de um corpo cinemático é barato para a física.
    /// </summary>
    [DisallowMultipleComponent]
    public class MovingSurface : MonoBehaviour
    {
        [Tooltip("Referencial no ar (vazio = esta superfície). Nas partes do Colosso: a raiz do Colosso.")]
        public MovingSurface airFrame;
        [Tooltip("Segundos que o jogador continua no referencial depois de sair do chão (inércia).")]
        public float airborneFollow = 0.6f;
        [Tooltip("No ar, o referencial vale só dentro deste raio em volta de domainCenter (0 = sem limite).")]
        public float domainRadius;
        [Tooltip("Centro do domínio, no espaço local.")]
        public Vector3 domainCenter;
        [Tooltip("Faz parte do Colosso: tremores arremessam quem está em pé, a estamina regenera devagar.")]
        public bool colossus;
        [Tooltip("Chão firme de ilha: a estamina regenera rápido.")]
        public bool island;

        public MovingSurface AirFrame => airFrame != null ? airFrame : this;

        /// <summary>A posição (mundo) ainda está no domínio do referencial?</summary>
        public bool InDomain(Vector3 worldPos)
        {
            if (domainRadius <= 0f) return true;
            return (worldPos - transform.TransformPoint(domainCenter)).sqrMagnitude <= domainRadius * domainRadius;
        }

        /// <summary>Prepara um objeto como superfície móvel (Rigidbody cinemático + este componente).</summary>
        public static MovingSurface Setup(GameObject go, MovingSurface airFrame = null, bool colossus = false, bool island = false)
        {
            if (!go.TryGetComponent(out Rigidbody rb)) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            if (!go.TryGetComponent(out MovingSurface s)) s = go.AddComponent<MovingSurface>();
            s.airFrame = airFrame;
            s.colossus = colossus;
            s.island = island;
            return s;
        }
    }
}
