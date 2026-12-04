using System;
using UnityEngine;
using Wrath.Core;

namespace Wrath.Act3
{
    /// <summary>
    /// Todos os números de "game feel" da perseguição do Ato 3 num lugar só (o Act3Director mostra no Inspector).
    /// As fórmulas estão explicadas em docs/ACT3_RUN_FOR_YOUR_LIFE.md, seção 2.
    /// Ritmo: o caminho se monta longe (105 → 72 m), os obstáculos avisam a ~60 m e ficam prontos a ~30 m.
    /// Quem aperta é o anjo, colado atrás, não o chão nascendo na cara do jogador.
    /// </summary>
    [Serializable]
    public class ChaseTuning
    {
        /// <summary>Muda quando os valores padrão mudam de sentido: cenas antigas voltam para os padrões novos.</summary>
        public const int Version = 2;

        [Header("Caminho")]
        [Tooltip("Largura de cada uma das 3 faixas invisíveis (m). Faixas em x = -1, 0, +1 × laneWidth.")]
        public float laneWidth = 2.4f;
        [Tooltip("Metade da largura onde o jogador anda (paredes invisíveis em ±halfWidth).")]
        public float halfWidth = 3.6f;
        public float chunkLength = 24f;
        [Tooltip("Quanto à frente do jogador os módulos já existem (ainda desmontados).")]
        public float spawnAhead = 150f;
        [Tooltip("Quanto atrás do jogador e do desmoronamento os módulos ficam antes de voltar ao pool.")]
        public float keepBehind = 90f;
        [Tooltip("As pedras do caminho começam a voar para o lugar a esta distância à frente do jogador (m).")]
        public float assembleStart = 105f;
        [Tooltip("...e chegam até esta distância. Nunca se monta na cara do jogador.")]
        public float assembleEnd = 72f;
        [Tooltip("O caminho desmorona este tanto atrás do anjo (o rastro dele).")]
        public float collapseBehindAngel = 1.5f;

        [Header("Corrida")]
        public float runSpeedStart = 13f;
        public float runSpeedEnd = 17f;
        [Range(0f, 0.3f)] public float sprintBonus = 0.08f;
        [Range(0f, 0.6f)] public float brakeFactor = 0.3f;
        public float strafeSpeed = 8.5f;
        public float strafeAccel = 75f;
        public float forwardAccel = 30f;
        public float forwardDecel = 20f;
        public float airStrafeAccel = 40f;
        public float jumpSpeed = 12f;

        [Header("Slide")]
        public float slideBoost = 7f;
        public float slideDecay = 2.2f;
        public float slideMaxTime = 1f;
        [Tooltip("Duração mínima do slide: um toque rápido já dá um slide inteiro.")]
        public float slideMinTime = 0.55f;
        public float slideCooldown = 0.25f;
        [Tooltip("Fração do controle lateral durante o slide.")]
        [Range(0f, 1f)] public float slideStrafeControl = 0.9f;
        [Tooltip("Step offset do CharacterController na perseguição. O PhysX ergue a cápsula por este valor ao andar; "
               + "o caminho é plano, então quase não precisa de degrau (com os 0,45 m da arena a cabeça subia demais).")]
        public float stepOffset = 0.1f;

        [Header("Vault e pulo")]
        [Tooltip("Pular com um obstáculo baixo a menos de (velocidade × isto) metros vira vault.")]
        public float vaultReach = 0.42f;
        public float vaultClearance = 0.4f;
        public float vaultBoost = 1.5f;
        [Tooltip("PILGRIM: pula sozinho um buraco quando a borda está a menos de (velocidade × isto) metros.")]
        public float autoJumpReach = 0.16f;

        [Header("Tropeço e vida")]
        public float stumbleDamage = 55f;
        [Range(0.1f, 1f)] public float stumbleSpeedScale = 0.42f;
        public float stumbleRecovery = 1.15f;
        public float stumbleTrauma = 0.5f;
        public float regenDelay = 3f;
        public float regenRate = 12f;
        public float stuckSpeed = 3f;
        public float stuckTime = 1.2f;
        public float nearMissDistance = 0.55f;
        [Tooltip("Caiu num buraco: a pedra do fundo devolve o jogador para cima com esta velocidade (m/s). Conta como tropeço.")]
        public float holeRescueSpeed = 11f;

        [Header("Obstáculos (tempo até o jogador chegar)")]
        [Tooltip("Começa a avisar quando faltam estes segundos, por tier 1..5 (≈ 55–65 m à frente).")]
        public float[] telegraphLeadByTier = { 4.2f, 4.0f, 3.8f, 3.6f, 3.4f };
        [Tooltip("Já caiu / abriu / subiu quando ainda faltam estes segundos, por tier 1..5 (≈ 25–35 m).")]
        public float[] readyLeadByTier = { 2.2f, 2.05f, 1.9f, 1.8f, 1.7f };
        [Tooltip("Se o aviso começaria com menos que isto (dash, checkpoint), o obstáculo nem aparece.")]
        public float minLead = 1.1f;

        [Header("Anjo (rubber band)")]
        [Tooltip("Distância que o anjo mantém sem perigo (m). Colado: a pressão vem dele.")]
        public float gapFar = 11f;
        public float gapNear = 4.5f;
        public float gapCatch = 1.8f;
        public float bandGain = 1.4f;
        [Tooltip("Limites da velocidade do anjo, em múltiplos da velocidade-base do jogador.")]
        public float angelMinSpeed = 0.5f;
        public float angelMaxSpeed = 1.75f;
        public float angelAccel = 28f;
        public float angelHeight = 2.6f;
        public float angelScale = 0.62f;
        [Tooltip("De quanto em quanto tempo (s) o anjo passa voando pelo lado e aparece no canto da tela.")]
        public float flankInterval = 8f;
        public float flankDuration = 2.4f;
        [Tooltip("Afastamento lateral da passada (m, fora do caminho) e quanto ele chega à frente do jogador.")]
        public float flankSide = 7f;
        public float flankAhead = 5f;

        [Header("Câmera")]
        public float fovSpeedGain = 0.9f;
        public float fovDangerSqueeze = 7f;
        public float bobVertical = 0.055f;
        public float bobLateral = 0.03f;
        public float bobRoll = 0.7f;
        [Tooltip("Metros por passo: define a cadência da passada (passos/s = v / strideLength).")]
        public float strideLength = 5.2f;
        public float laneTilt = 3.5f;
        public float lookBackTime = 0.16f;
        public float yawLimit = 85f;

        [Header("Atmosfera (noite, névoa prateada)")]
        public Color fogColor = new Color(0.085f, 0.095f, 0.12f);
        public float fogStart = 24f;
        public float fogEnd = 165f;

        // =====================================================================
        // Fórmulas
        // =====================================================================

        public float LaneX(int lane) => lane * laneWidth;

        /// <summary>Curva de aceleração do nível: v_base(p) = v0 + (v1 - v0)·smoothstep(p).</summary>
        public float RunSpeedAt(float progress)
        {
            float p = Mathf.Clamp01(progress);
            return Mathf.Lerp(runSpeedStart, runSpeedEnd, p * p * (3f - 2f * p));
        }

        static float ByTier(float[] table, int tier, float fallback)
        {
            if (table == null || table.Length == 0) return fallback;
            return table[Mathf.Clamp(tier - 1, 0, table.Length - 1)];
        }

        /// <summary>Quando o aviso começa (s até o jogador chegar), com a escala da dificuldade.</summary>
        public float TelegraphLead(int tier) => ByTier(telegraphLeadByTier, tier, 4f) * TelegraphScale;

        /// <summary>Quando o obstáculo já tem que estar pronto (s até o jogador chegar).</summary>
        public float ReadyLead(int tier) => ByTier(readyLeadByTier, tier, 2f) * TelegraphScale;

        /// <summary>Distância que o anjo quer manter: G(d) = lerp(gapFar, gapNear, d) × escala da dificuldade.</summary>
        public float GapTarget(float danger) => Mathf.Lerp(gapFar, gapNear, Mathf.Clamp01(danger)) * GapScale;

        public float BandGain => bandGain * Difficulty.EnemySpeed;

        static readonly float[] GapScaleTable = { 1.2f, 1f, 0.9f, 0.8f };
        static readonly float[] TelegraphScaleTable = { 1.12f, 1f, 0.95f, 0.9f };

        public static float GapScale => GapScaleTable[Mathf.Clamp(Difficulty.Level, 0, GapScaleTable.Length - 1)];
        public static float TelegraphScale => TelegraphScaleTable[Mathf.Clamp(Difficulty.Level, 0, TelegraphScaleTable.Length - 1)];
        /// <summary>No PILGRIM o vault e o pulo dos buracos são automáticos.</summary>
        public static bool AutoVault => Difficulty.Level == 0;
    }
}
