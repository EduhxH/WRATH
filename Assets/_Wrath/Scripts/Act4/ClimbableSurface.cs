using UnityEngine;

namespace Wrath.Act4
{
    /// <summary>
    /// Marca um colisor como escalável: segurando Shift (ou RB) perto dele o jogador agarra e sobe (ColossusClimb).
    /// No Ato 4 o que se agarra é o pelo de tinta preta arrepiada (ShellFur): a placa branca lisa NÃO se agarra.
    /// band: só uma faixa do colisor vale (ex.: o dorso do antebraço, onde está o pelo): a normal da superfície tem de
    /// estar a menos de bandHalfAngle graus de bandAxis (direção local do colisor).
    /// restSpot: chão de descanso (o jogador em pé aqui conta como "em terra firme" para o checkpoint).
    /// </summary>
    [DisallowMultipleComponent]
    public class ClimbableSurface : MonoBehaviour
    {
        [Tooltip("Pode agarrar e escalar.")]
        public bool climbable = true;
        [Tooltip("Chão de descanso.")]
        public bool restSpot;
        [Tooltip("Só uma faixa do colisor é escalável (o pelo).")]
        public bool band;
        [Tooltip("Centro da faixa (direção local).")]
        public Vector3 bandAxis = Vector3.up;
        [Range(0f, 180f)] public float bandHalfAngle = 60f;

        /// <summary>A normal (mundo) cai dentro da faixa escalável?</summary>
        public bool Accepts(Vector3 worldNormal)
        {
            if (!band) return true;
            return Vector3.Angle(transform.TransformDirection(bandAxis), worldNormal) <= bandHalfAngle;
        }

        public static bool IsClimbable(Collider c) => c != null && c.TryGetComponent(out ClimbableSurface s) && s.climbable && s.isActiveAndEnabled;

        /// <summary>Escalável neste ponto (normal no mundo)?</summary>
        public static bool IsClimbableAt(Collider c, Vector3 worldNormal) =>
            c != null && c.TryGetComponent(out ClimbableSurface s) && s.climbable && s.isActiveAndEnabled && s.Accepts(worldNormal);

        public static bool IsRest(Collider c) => c != null && c.TryGetComponent(out ClimbableSurface s) && s.restSpot;
    }
}
