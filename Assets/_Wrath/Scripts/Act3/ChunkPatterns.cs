using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Act3
{
    /// <summary>O que cada módulo do roteiro é.</summary>
    public enum ChaseBeat { Entry, Rest, T1, T2, T3, T4, T5, Seal, UpDown, Exit }

    /// <summary>Um obstáculo do padrão, em coordenadas do módulo.</summary>
    public struct ObstacleSpec
    {
        public ObstacleKind kind;
        /// <summary>Subindo e buraco: faixa -1 (esquerda), 0 (centro), +1 (direita).</summary>
        public int lane;
        /// <summary>Colunas que tombam: -1 cai da beira esquerda, +1 da direita.</summary>
        public int side;
        /// <summary>Segmento de 4 m (buraco).</summary>
        public int segment;
        /// <summary>z local no módulo (0..24).</summary>
        public float z;
    }

    /// <summary>
    /// Os padrões de obstáculos por tier e o roteiro do nível (docs/ACT3_RUN_FOR_YOUR_LIFE.md, seção 3).
    /// Uma fileira por módulo, em z = 14 (o meio do segmento 3): 24 m entre fileiras, ~1,5 s a 16 m/s, e cada uma
    /// avisa a ~55 m. A dificuldade sobe pela combinação (desviar → pular → as três faixas fechadas), não pela
    /// densidade: a pressão vem do anjo. Toda fileira deixa uma faixa livre, ou dá para pular/fazer vault.
    /// Tudo sai de System.Random(seed, índice): o checkpoint recria exatamente o mesmo caminho.
    /// </summary>
    public static class ChunkPatterns
    {
        const ChaseBeat E = ChaseBeat.Entry, R = ChaseBeat.Rest, S = ChaseBeat.Seal, U = ChaseBeat.UpDown, X = ChaseBeat.Exit;
        const ChaseBeat T1 = ChaseBeat.T1, T2 = ChaseBeat.T2, T3 = ChaseBeat.T3, T4 = ChaseBeat.T4, T5 = ChaseBeat.T5;

        /// <summary>z local da fileira (centro do segmento 3: as lajes de 12 a 16 m).</summary>
        public const float RowZ = 14f;
        public const int RowSegment = 3;
        /// <summary>Quantos estilos de caminho comum existem (cenário do vale sorteado).</summary>
        public const int PathVariants = 6;
        public const int ApproachVariants = 2;

        /// <summary>34 módulos × 24 m = 816 m. A porta do templo fica no módulo 33, em z local 15,5 (807,5 m).</summary>
        public static readonly ChaseBeat[] Script =
        {
            E, R,                                   // 0-1   pouso, o anjo chega
            T1, T1, T1, T2, T1, T2, T2, T3, T2,     // 2-10  aprender (desviar, pular, buraco) + selos de luz: atirar no orbe
            S,                                      // 11    selo 1
            T3, T3, T4, T3, R, T4, T4, T3,          // 12-19 vigas, lasers, lasers que varrem, meteoros
            S,                                      // 20    selo 2
            T4, T5, T4, T5, T5, T4, T5, T5, T5, T5, // 21-30 gravidade baixa sobre vãos, a inversão, tudo junto
            U, U,                                   // 31-32 Up is Down (a subida até o templo)
            X,                                      // 33    o templo
        };

        /// <summary>
        /// Perigos novos (no máximo um por módulo), entre a fileira do módulo anterior e a deste:
        /// 0-30% selos de luz (DestructibleBarrier: atirar no orbe correndo);
        /// 30-70% vigas e lasers (SweepingLaserHazard: deslizar ou pular) + meteoros (MeteorStrikeSpawner, módulos 12-30);
        /// 70-100% gravidade baixa sobre vãos e o portal da inversão (GravityFlipZone; esses módulos não têm fileira).
        /// param: SweepLaser 0 = baixo (pular), 1 = alto (deslizar). LowGravity: sorteado (faixas das pedras).
        /// </summary>
        static readonly (int index, HazardKind kind, int param)[] HazardTable =
        {
            (5, HazardKind.Barrier, 0), (8, HazardKind.Barrier, 0),
            (12, HazardKind.StoneBeam, 0), (13, HazardKind.LaserLow, 0), (15, HazardKind.Barrier, 0),
            (17, HazardKind.LaserHigh, 0), (18, HazardKind.SweepLaser, 0), (19, HazardKind.StoneBeam, 0),
            (21, HazardKind.SweepLaser, 1), (22, HazardKind.LaserLow, 0), (23, HazardKind.Barrier, 0),
            (24, HazardKind.LowGravity, 0), (26, HazardKind.Invert, 0), (27, HazardKind.LaserLow, 0),
            (28, HazardKind.LowGravity, 0), (29, HazardKind.SweepLaser, 1), (30, HazardKind.Barrier, 0),
        };

        /// <summary>O perigo novo do módulo (z local), se houver.</summary>
        public static bool HazardAt(int index, int seed, out HazardSpec spec)
        {
            spec = default;
            foreach (var e in HazardTable)
            {
                if (e.index != index) continue;
                spec.kind = e.kind;
                spec.param = e.param;
                switch (e.kind)
                {
                    case HazardKind.SweepLaser: spec.z = 20f; break;   // acende no fim do módulo e vem na direção do jogador
                    case HazardKind.Invert: spec.z = 4f; break;
                    case HazardKind.LowGravity:
                        spec.z = 0f;   // o portal no começo; o vão de 8 a 24
                        var rng = Rng(seed, index, 3);
                        int a = rng.Next(3), b = (a + 1 + rng.Next(2)) % 3;
                        spec.param = a + 3 * b;
                        break;
                    default: spec.z = 2f; break;
                }
                return true;
            }
            return false;
        }

        public static int ExitIndex => Script.Length - 1;

        public static ChaseBeat BeatAt(int index) => index < 0 || index >= Script.Length ? ChaseBeat.Rest : Script[index];

        public static int TierOf(ChaseBeat b) => b >= ChaseBeat.T1 && b <= ChaseBeat.T5 ? b - ChaseBeat.T1 + 1 : 0;

        /// <summary>Último selo antes do índice (ou -1).</summary>
        public static int SealBefore(int index)
        {
            for (int i = Mathf.Min(index, Script.Length - 1); i >= 0; i--)
                if (Script[i] == ChaseBeat.Seal) return i;
            return -1;
        }

        static System.Random Rng(int seed, int index, int salt) => new System.Random(unchecked(seed * 7919 + index * 104729 + salt * 31337));

        /// <summary>Estilo do módulo: os especiais seguem o roteiro; os comuns sorteiam o cenário do vale.</summary>
        public static ChunkStyle StyleFor(int index, int seed, out int variant)
        {
            variant = 0;
            switch (BeatAt(index))
            {
                case ChaseBeat.Entry: return ChunkStyle.Entry;
                case ChaseBeat.Seal: return ChunkStyle.Seal;
                case ChaseBeat.UpDown: variant = Mathf.Abs(index) % ApproachVariants; return ChunkStyle.Approach;
                case ChaseBeat.Exit: return ChunkStyle.Temple;
            }
            variant = Rng(seed, index, 1).Next(PathVariants);
            return ChunkStyle.Path;
        }

        /// <summary>Quantos módulos T1 vieram antes deste (o T1 ensina um obstáculo de cada vez, em ordem).</summary>
        static int T1Ordinal(int index)
        {
            int n = 0;
            for (int i = 0; i < index && i < Script.Length; i++) if (Script[i] == ChaseBeat.T1) n++;
            return n;
        }

        /// <summary>Preenche 'into' com os obstáculos do módulo (vazio nos respiros e especiais).</summary>
        public static void Build(int index, int seed, List<ObstacleSpec> into)
        {
            int tier = TierOf(BeatAt(index));
            if (tier == 0) return;
            // os portais (gravidade baixa, inversão) ocupam o módulo inteiro: sem fileira
            if (HazardAt(index, seed, out var hz) && (hz.kind == HazardKind.LowGravity || hz.kind == HazardKind.Invert)) return;
            var rng = Rng(seed, index, 2);
            var p = new PatternBuilder(into, rng.NextDouble() < 0.5, rng);
            // depois do vão o pouso é incerto: só uma coluna subindo, numa faixa
            if (HazardAt(index - 1, seed, out var prev) && prev.kind == HazardKind.LowGravity) { p.RiseCol(p.RandomLane()); return; }
            int pick = rng.Next(4);
            switch (tier)
            {
                case 1: Teach(p, T1Ordinal(index)); break;
                case 2: Pairs(p, rng.Next(5)); break;
                case 3: Trios(p, pick); break;
                case 4: Closed(p, pick); break;
                default: Judgement(p, pick); break;
            }
        }

        // =====================================================================
        // Padrões (sem espelho: E = -1, C = 0, D = +1; o PatternBuilder espelha)
        // =====================================================================

        /// <summary>T1 · um obstáculo de cada tipo, um por vez.</summary>
        static void Teach(PatternBuilder p, int ordinal)
        {
            switch (ordinal % 4)
            {
                case 0: p.Fall(-1, false); break;                          // coluna quebrada: trocar de faixa (ou vault)
                case 1: p.Slab(-1); p.Slab(0); p.Slab(1); break;            // o chão sobe inteiro: pular
                case 2: p.Hole(p.RandomLane()); break;                     // buraco: pular ou desviar
                default: p.RiseCol(0); break;                              // coluna subindo: desviar
            }
        }

        /// <summary>T2 · duas faixas fechadas (ou o chão todo subindo).</summary>
        static void Pairs(PatternBuilder p, int v)
        {
            switch (v)
            {
                case 0: p.Fall(-1, true); break;                           // coluna inteira: E e C (vault ou D)
                case 1: p.RiseCol(-1); p.RiseCol(0); break;                // ir para D
                case 2: p.Hole(0); p.Fall(1, false); break;                // E livre, ou pular o buraco
                case 3: p.Slab(-1); p.Slab(0); p.Slab(1); break;            // pular
                default: p.Hole(-1); p.Hole(1); break;                     // C livre, ou pular
            }
        }

        /// <summary>T3 · três faixas ocupadas, uma delas passa pulando.</summary>
        static void Trios(PatternBuilder p, int v)
        {
            switch (v)
            {
                case 0: p.Fall(-1, true); p.Hole(1); break;                // vault em E/C ou pular em D
                case 1: p.RiseCol(-1); p.Slab(0); p.RiseCol(1); break;     // pular no centro
                case 2: p.Hole(-1); p.Hole(0); p.RiseCol(1); break;        // pular em E ou C
                default: p.Fall(-1, false); p.Hole(0); p.Fall(1, false); break;   // vault em E/D ou pular o buraco no centro
            }
        }

        /// <summary>T4 · fechado: só passa pulando ou numa faixa só.</summary>
        static void Closed(PatternBuilder p, int v)
        {
            switch (v)
            {
                case 0: p.Fall(-1, true); p.RiseCol(1); break;             // vault em E ou C
                case 1: p.Hole(-1); p.Hole(0); p.Hole(1); break;            // o caminho todo abre: pular
                case 2: p.RiseCol(-1); p.RiseCol(0); p.Hole(1); break;     // pular em D
                default: p.Hole(-1); p.Slab(0); p.Hole(1); break;          // pular em qualquer faixa
            }
        }

        /// <summary>T5 · Juízo: tudo junto.</summary>
        static void Judgement(PatternBuilder p, int v)
        {
            switch (v)
            {
                case 0: p.Fall(-1, true); p.Fall(1, false, 1.2f); break;   // duas colunas: vault em qualquer faixa
                case 1: p.Hole(-1); p.Hole(0); p.Slab(1); break;            // pular
                case 2: p.RiseCol(-1); p.Hole(0); p.RiseCol(1); break;     // só o centro, pulando
                default: p.Fall(1, true); p.Hole(-1); break;               // vault em C/D ou pular em E
            }
        }

        /// <summary>Monta a lista de specs com espelho opcional (troca esquerda e direita).</summary>
        class PatternBuilder
        {
            readonly List<ObstacleSpec> list;
            readonly bool mirror;
            readonly System.Random rng;

            public PatternBuilder(List<ObstacleSpec> list, bool mirror, System.Random rng)
            {
                this.list = list;
                this.mirror = mirror;
                this.rng = rng;
            }

            int M(int v) => mirror ? -v : v;

            public int RandomLane() => rng.Next(3) - 1;

            /// <summary>Coluna da beira 'side' tombando para dentro (full: cobre 2 faixas). dz afasta da fileira.</summary>
            public void Fall(int side, bool full, float dz = 0f) =>
                list.Add(new ObstacleSpec { kind = full ? ObstacleKind.Column : ObstacleKind.BrokenColumn, side = M(side), lane = M(side), segment = RowSegment, z = RowZ + dz });

            public void RiseCol(int lane) => Add(ObstacleKind.RisingColumn, lane);
            public void Slab(int lane) => Add(ObstacleKind.RisingSlab, lane);
            public void Hole(int lane) => Add(ObstacleKind.Hole, lane);

            void Add(ObstacleKind kind, int lane) =>
                list.Add(new ObstacleSpec { kind = kind, lane = M(lane), side = 0, segment = RowSegment, z = RowZ });
        }
    }
}
