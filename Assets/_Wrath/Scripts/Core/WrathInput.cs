using UnityEngine;
using UnityEngine.InputSystem;

namespace Wrath.Core
{
    /// <summary>
    /// Leitura de input centralizada (teclado/mouse + gamepad) usando o Input System novo.
    /// Todos os binds do jogo ficam aqui pra facilitar trocar depois.
    ///
    /// Teclado:  WASD mover | Espaço pular | Shift dash | Ctrl/C deslizar (no chão) e slam (no ar)
    ///           Mouse1 ataque | Mouse2 ataque alternativo | F aparar (parry) | 1-4 / roda armas
    ///           Esc pausa | R reiniciar (na tela de morte/fim) | Q olhar para trás (Ato 3)
    /// </summary>
    public static class WrathInput
    {
        public static float MouseSensitivity = 0.1f;   // graus por pixel
        public static float GamepadLookSpeed = 220f;   // graus por segundo
        public static bool InvertY;

        /// <summary>Desliga o input de gameplay (pausa, morte, telas).</summary>
        public static bool GameplayEnabled = true;

        /// <summary>Desliga só os ataques (armas, parry, troca de arma). O Ato 3 usa: a perseguição não tem combate.</summary>
        public static bool CombatEnabled = true;

        /// <summary>Ato 3 de cabeça para baixo (a câmera gira 180°): espelha o andar de lado e o olhar (X e Y), para a tela continuar certa.</summary>
        public static bool MirrorX;

        static Keyboard K => Keyboard.current;
        static Mouse M => Mouse.current;
        static Gamepad G => Gamepad.current;
        static bool Combat => GameplayEnabled && CombatEnabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameplayEnabled = true;
            CombatEnabled = true;
            MirrorX = false;
        }

        public static Vector2 Move
        {
            get
            {
                if (!GameplayEnabled) return Vector2.zero;
                Vector2 v = Vector2.zero;
                var k = K;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                }
                var g = G;
                if (g != null)
                {
                    Vector2 s = g.leftStick.ReadValue();
                    if (s.sqrMagnitude > 0.04f) v += s;
                }
                if (MirrorX) v.x = -v.x;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Quanto a câmera deve girar neste frame (graus). x = yaw, y = pitch.</summary>
        public static Vector2 LookDelta
        {
            get
            {
                if (!GameplayEnabled) return Vector2.zero;
                Vector2 d = Vector2.zero;
                var m = M;
                if (m != null) d += m.delta.ReadValue() * MouseSensitivity;
                var g = G;
                if (g != null)
                {
                    Vector2 s = g.rightStick.ReadValue();
                    if (s.sqrMagnitude > 0.02f) d += s * GamepadLookSpeed * Time.unscaledDeltaTime;
                }
                if (InvertY) d.y = -d.y;
                if (MirrorX) d = -d;
                return d;
            }
        }

        public static bool JumpPressed => GameplayEnabled && (Pressed(K?.spaceKey) || Pressed(G?.buttonSouth));
        public static bool JumpHeld => GameplayEnabled && (Held(K?.spaceKey) || Held(G?.buttonSouth));
        public static bool DashPressed => GameplayEnabled && (Pressed(K?.leftShiftKey) || Pressed(G?.leftShoulder));
        public static bool SlidePressed => GameplayEnabled && (Pressed(K?.leftCtrlKey) || Pressed(K?.cKey) || Pressed(G?.buttonEast));
        public static bool SlideHeld => GameplayEnabled && (Held(K?.leftCtrlKey) || Held(K?.cKey) || Held(G?.buttonEast));

        public static bool FirePressed => Combat && (Pressed(M?.leftButton) || Pressed(G?.rightTrigger));
        public static bool FireHeld => Combat && (Held(M?.leftButton) || Held(G?.rightTrigger));
        public static bool AltFirePressed => Combat && (Pressed(M?.rightButton) || Pressed(G?.leftTrigger));
        public static bool AltFireHeld => Combat && (Held(M?.rightButton) || Held(G?.leftTrigger));
        public static bool AltFireReleased => Combat && (Released(M?.rightButton) || Released(G?.leftTrigger));
        public static bool ParryPressed => Combat && (Pressed(K?.fKey) || Pressed(G?.rightShoulder) || Pressed(M?.middleButton));

        /// <summary>Segurar para olhar para trás (Q / R3). Usado na perseguição do Ato 3.</summary>
        public static bool LookBackHeld => GameplayEnabled && (Held(K?.qKey) || Held(G?.rightStickButton));

        /// <summary>
        /// Agarrar (segurar): Shift esquerdo / RB. Só o Ato 4 usa (escalar o Colosso); lá o dash e o parry ficam
        /// desligados, então as teclas não brigam.
        /// </summary>
        public static bool GrabHeld => GameplayEnabled && (Held(K?.leftShiftKey) || Held(G?.rightShoulder));
        public static bool GrabPressed => GameplayEnabled && (Pressed(K?.leftShiftKey) || Pressed(G?.rightShoulder));

        /// <summary>Slot de arma escolhido neste frame (0..3) ou -1.</summary>
        public static int WeaponSlotPressed
        {
            get
            {
                if (!Combat || K == null) return -1;
                if (K.digit1Key.wasPressedThisFrame) return 0;
                if (K.digit2Key.wasPressedThisFrame) return 1;
                if (K.digit3Key.wasPressedThisFrame) return 2;
                if (K.digit4Key.wasPressedThisFrame) return 3;
                return -1;
            }
        }

        /// <summary>-1 / 0 / +1 para trocar de arma (roda do mouse ou Y do gamepad).</summary>
        public static int WeaponCycle
        {
            get
            {
                if (!Combat) return 0;
                if (M != null)
                {
                    float y = M.scroll.ReadValue().y;
                    if (y > 0.1f) return -1;
                    if (y < -0.1f) return 1;
                }
                if (Pressed(G?.buttonNorth)) return 1;
                return 0;
            }
        }

        // Estes ignoram GameplayEnabled de propósito (funcionam em menus).
        public static bool PausePressed => Pressed(K?.escapeKey) || Pressed(G?.startButton);
        public static bool RestartPressed => Pressed(K?.rKey) || Pressed(G?.selectButton);

        static bool Pressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasPressedThisFrame;
        static bool Held(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.isPressed;
        static bool Released(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasReleasedThisFrame;
    }
}
