using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>
    /// Marca um colisor do Colosso (ou de qualquer coisa) como escalável e/ou como plataforma de descanso.
    /// - climbable: o botão de agarrar (Shift / RB) perto dele, ou andar contra ele, prende o jogador (runas douradas = escalável).
    /// - restSpot: em pé aqui a estamina regenera rápido e o tremor não arremessa (placas creme lisas do Colosso).
    /// Fica no mesmo objeto do colisor. Para tornar outra parte escalável: adicione o componente e use o
    /// material Act4_Rune (o jogador precisa VER que dá para subir).
    /// </summary>
    [DisallowMultipleComponent]
    public class ClimbableSurface : MonoBehaviour
    {
        [Tooltip("Pode agarrar e escalar.")]
        public bool climbable = true;
        [Tooltip("Plataforma de descanso: em pé aqui a estamina regenera rápido.")]
        public bool restSpot;

        public static bool IsClimbable(Collider c) => c != null && c.TryGetComponent(out ClimbableSurface s) && s.climbable && s.isActiveAndEnabled;
        public static bool IsRest(Collider c) => c != null && c.TryGetComponent(out ClimbableSurface s) && s.restSpot;
    }
}
