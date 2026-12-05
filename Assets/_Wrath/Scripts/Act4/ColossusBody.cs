using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Enemies;

namespace Wrath.Act4
{
    /// <summary>
    /// O corpo do Serafim Colosso Escalável (~56 m da coroa à ponta da cauda, 6 asas, ~340 blocos).
    /// Esqueleto de ossos (cada um com Rigidbody cinemático + MovingSurface: o jogador é carregado por eles),
    /// blocos brancos/creme com contorno (WRATH/AbyssBlock), juntas escuras, acentos vermelhos e petróleo nas asas
    /// e na cauda, runas douradas onde se escala (ClimbableSurface) e placas creme de descanso.
    ///
    /// Espaço local: raiz na pelve, frente +Z, costas −Z, direita +X. Tudo é descrito no espaço da raiz em pose
    /// de repouso (todos os ossos com rotação zero) e convertido para o osso dono.
    ///
    /// Rota de escalada (lado direito; o esquerdo é decorativo). Feita para uma apresentação curta: larga, com
    /// descanso perto e sem pulos difíceis.
    ///  rampa = asa de baixo apoiada na ilha → cinto das costas (descanso, y 4,6) → faixa larga de runas à direita
    ///  das costas (x 0,6..3,5, y 4,6 → 21,4; trilho escuro do lado de fora) → Sigilo I na omoplata direita (y 17),
    ///  ao lado da faixa: estoca-se agarrado. Em cima da omoplata, descanso (y 18,7).
    ///  Depois do Sigilo I a asa de cima direita fica rígida e horizontal: ponte de descanso (y 19,6).
    ///  Sigilo II no núcleo das costas (y 12,6), num nicho entre duas barbatanas e com tampa: da placa da omoplata
    ///  desce-se uma escada de 4 placas de descanso atrás das costas (degraus de 1,5 m) até a plataforma do núcleo
    ///  (y 11,2). Quebrado o Sigilo II, a barbatana direita sai: do núcleo anda-se até a faixa de runas.
    ///  Sigilo III na coroa (y 31,5): topo da faixa → descanso na gola, à direita do pescoço (y 22,7) → runas do
    ///  lado direito da cabeça → topo da cabeça. (Ou: runas atrás do ombro direito → ombro → as mesmas runas.)
    /// A pose (bater de asas, rampa, tremor, atordoado, asa paralisada) é aplicada por Animate, chamado pelo
    /// ColossusBossController depois de mover a raiz.
    /// </summary>
    public class ColossusBody : MonoBehaviour
    {
        // ---------------- ossos ----------------
        public Transform Pelvis { get; private set; }
        public Transform Spine { get; private set; }
        public Transform Chest { get; private set; }
        public Transform Head { get; private set; }
        public MovingSurface RootSurface { get; private set; }

        readonly Transform[] shoulder = new Transform[2], forearm = new Transform[2], hand = new Transform[2];
        // asas: [par 0 = cima, 1 = meio, 2 = baixo][lado 0 = esquerda, 1 = direita], segmento interno e externo
        readonly Transform[,] wingIn = new Transform[3, 2], wingOut = new Transform[3, 2];
        static readonly float[] WingLenIn = { 12f, 9f, 10f };
        static readonly float[] WingLenOut = { 18f, 13f, 16f };
        static readonly Vector3[] WingRoot = { new Vector3(5f, 19.2f, -2.2f), new Vector3(3.5f, 11f, -3f), new Vector3(3f, 4f, -2.5f) };
        readonly List<Transform> tail = new List<Transform>();
        readonly Transform[] dorsal = new Transform[4];
        // escada de placas de descanso atrás das costas: da placa da omoplata direita (y 18,7) até a boca do nicho
        static readonly Vector3[] DorsalBase =
        {
            new Vector3(4.4f, 18.1f, -8.6f), new Vector3(2.2f, 16.6f, -10.4f),
            new Vector3(-0.4f, 15.1f, -11f), new Vector3(-2.4f, 13.6f, -9.6f),
        };
        const float DorsalSway = 0.4f;
        // faixa de runas das costas (centro e largura em x) e nicho do Sigilo II (deslocado para a esquerda)
        const float LaneX = 2.05f, LaneWidth = 2.9f, NicheX = -1.3f;
        Transform nicheFin;
        readonly List<ClimbableSurface> wingRest = new List<ClimbableSurface>();   // prancha da asa de cima direita

        /// <summary>Pose de repouso de cada osso, no espaço da raiz.</summary>
        readonly Dictionary<Transform, Vector3> restRoot = new Dictionary<Transform, Vector3>();
        readonly List<Transform> blocks = new List<Transform>(400);
        readonly List<Transform> bones = new List<Transform>(48);

        public IReadOnlyList<Transform> Blocks => blocks;
        public IReadOnlyList<Transform> Bones => bones;

        // ---------------- pontos de interesse ----------------
        public Transform EyePoint { get; private set; }
        public Transform CorePoint { get; private set; }
        public AngelVisual Angel { get; private set; }
        public Light CoreLight { get; private set; }
        readonly Transform[] sigilAnchor = new Transform[3];
        readonly MeshRenderer[] eyes = new MeshRenderer[2];

        public Transform SigilAnchor(int i) => sigilAnchor[Mathf.Clamp(i, 0, 2)];
        /// <summary>Raiz da asa de baixo (rampa). side: −1 esquerda, +1 direita.</summary>
        public Transform LowerWing(int side) => wingIn[2, side > 0 ? 1 : 0];
        public static Vector3 LowerWingRootLocal(int side) => new Vector3(WingRoot[2].x * side, WingRoot[2].y, WingRoot[2].z);
        public static float LowerWingLength => WingLenIn[2] + WingLenOut[2];

        // ---------------- controle da pose (o controlador escreve, Animate aplica) ----------------
        /// <summary>0..1: amplitude do bater de asas.</summary>
        public float Flap { get; set; } = 1f;
        public float FlapRate { get; set; } = 0.55f;
        /// <summary>0..1: a asa de baixo do lado PlantSide aponta para PlantPoint (rampa).</summary>
        public float Plant { get; set; }
        public int PlantSide { get; set; } = 1;
        public Vector3 PlantPoint { get; set; }
        /// <summary>0..1: tremor violento.</summary>
        public float Shake { get; set; }
        /// <summary>0..1: atordoado (corpo arqueia, asas caem).</summary>
        public float Stagger { get; set; }
        /// <summary>A asa de cima direita foi paralisada pelo Sigilo I (fica horizontal: ponte de descanso).</summary>
        public bool WingParalysed { get; private set; }
        /// <summary>A barbatana direita do nicho saiu (Sigilo II destruído): do núcleo se anda até a faixa de runas.</summary>
        public bool NicheOpen { get; private set; }
        /// <summary>Peso do olhar da cabeça (0 com o jogador em cima da cabeça).</summary>
        public float HeadLook { get; set; } = 1f;
        public Vector3? LookTarget { get; set; }
        /// <summary>Brilho dos olhos (o reflexo da espada aumenta).</summary>
        public float EyeGlow { get; set; } = 1f;

        float flapPhase, paralyse, plantSmooth;
        /// <summary>Fase do bater de asas (radianos, cresce sempre): o controlador toca o som a cada batida.</summary>
        public float FlapPhase => flapPhase;
        bool built;
        System.Random rng;

        // =====================================================================
        // Montagem
        // =====================================================================

        /// <summary>Cria ossos e blocos (na pose final). hidden: blocos invisíveis até Assemble.</summary>
        public void Build(int seed)
        {
            if (built) return;
            built = true;
            rng = new System.Random(seed);
            RootSurface = MovingSurface.Setup(gameObject, null, true);
            RootSurface.airborneFollow = 60f;
            RootSurface.domainRadius = 46f;
            RootSurface.domainCenter = new Vector3(0f, 12f, 0f);

            Pelvis = Bone("Pelvis", transform, Vector3.zero);
            Spine = Bone("Spine", Pelvis, new Vector3(0f, 4f, 0f));
            Chest = Bone("Chest", Spine, new Vector3(0f, 14f, 0f));
            Head = Bone("Head", Chest, new Vector3(0f, 22f, 0f));
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -1f : 1f;
                shoulder[s] = Bone("Shoulder" + Side(s), Chest, new Vector3(7f * x, 19f, 0f));
                forearm[s] = Bone("Forearm" + Side(s), shoulder[s], new Vector3(7.2f * x, 11f, 0.2f));
                hand[s] = Bone("Hand" + Side(s), forearm[s], new Vector3(7.4f * x, 4f, 0.5f));
                for (int p = 0; p < 3; p++)
                {
                    Transform parent = p == 0 ? Chest : p == 1 ? Spine : Pelvis;
                    Vector3 root = new Vector3(WingRoot[p].x * x, WingRoot[p].y, WingRoot[p].z);
                    wingIn[p, s] = Bone("Wing" + p + Side(s), parent, root);
                    wingOut[p, s] = Bone("Wing" + p + Side(s) + "_Out", wingIn[p, s], root + new Vector3(WingLenIn[p] * x, 0f, 0f));
                }
            }
            Transform prev = Pelvis;
            Vector3 tp = new Vector3(0f, -2.5f, -1.5f);
            for (int i = 0; i < 10; i++)
            {
                var t = Bone("Tail" + i, prev, tp);
                tail.Add(t);
                prev = t;
                tp += new Vector3(0f, -2.4f, -0.25f);
            }
            for (int i = 0; i < 4; i++) dorsal[i] = Bone("Dorsal" + i, Spine, DorsalBase[i]);

            BuildTorso();
            BuildHead();
            for (int s = 0; s < 2; s++)
            {
                BuildArm(s);
                for (int p = 0; p < 3; p++) BuildWing(p, s);
            }
            BuildTail();
            BuildDorsal();
            BuildCore();
            Physics.SyncTransforms();
        }

        static string Side(int s) => s == 0 ? "L" : "R";

        Transform Bone(string name, Transform parent, Vector3 rootPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 parentRoot = parent == transform ? Vector3.zero : restRoot[parent];
            go.transform.localPosition = rootPos - parentRoot;
            restRoot[go.transform] = rootPos;
            var s = MovingSurface.Setup(go, RootSurface, true);
            s.airborneFollow = 0f;
            bones.Add(go.transform);
            return go.transform;
        }

        /// <summary>Bloco descrito no espaço da raiz (pose de repouso), filho do osso.</summary>
        Transform B(Transform bone, Vector3 rootPos, Vector3 size, string mat, bool collider = true, Quaternion? rot = null, string name = "Block")
        {
            // ±5% de variação no tamanho de partes decorativas: as runas e painéis não se repetem iguais
            var t = AbyssKit.Block(bone, rootPos - restRoot[bone], size, rot ?? Quaternion.identity, mat, collider, true, name);
            blocks.Add(t);
            return t;
        }

        Transform Rune(Transform bone, Vector3 rootPos, Vector3 size)
        {
            var t = B(bone, rootPos, size, AbyssKit.Rune, true, null, "Rune");
            t.gameObject.AddComponent<ClimbableSurface>();
            return t;
        }

        Transform Rest(Transform bone, Vector3 rootPos, Vector3 size)
        {
            var t = B(bone, rootPos, size, AbyssKit.RestPlate, true, null, "Rest");
            var c = t.gameObject.AddComponent<ClimbableSurface>();
            c.climbable = false;
            c.restSpot = true;
            return t;
        }

        float J(float v, float amount = 0.05f) => v * (1f + ((float)rng.NextDouble() * 2f - 1f) * amount);

        void BuildTorso()
        {
            // pelve
            B(Pelvis, new Vector3(0f, 1f, 0f), new Vector3(8f, 4f, 5.5f), AbyssKit.Shell);
            B(Pelvis, new Vector3(4.6f, 1f, 0f), new Vector3(1.4f, 3.2f, 5f), AbyssKit.ShellDark);
            B(Pelvis, new Vector3(-4.6f, 1f, 0f), new Vector3(1.4f, 3.2f, 5f), AbyssKit.ShellDark);
            B(Pelvis, new Vector3(0f, -1.6f, 2.4f), new Vector3(6f, 2.6f, 0.8f), AbyssKit.Shell, false, Quaternion.Euler(-12f, 0f, 0f));
            B(Pelvis, new Vector3(0f, 2.2f, -3f), new Vector3(6f, 3.6f, 1.2f), AbyssKit.ShellDark);
            // cinto das costas: onde a rampa chega (descanso)
            Rest(Pelvis, new Vector3(0f, 4.2f, -3.9f), new Vector3(5.6f, 0.8f, 2.6f));

            // abdômen (osso Spine, y 4..14)
            B(Spine, new Vector3(0f, 9f, 0f), new Vector3(6f, 10f, 4.6f), AbyssKit.Shell);
            B(Spine, new Vector3(0f, 7f, 2.5f), new Vector3(J(4.6f), 2.6f, 0.6f), AbyssKit.Shell, false);
            B(Spine, new Vector3(0f, 10.2f, 2.5f), new Vector3(J(4.4f), 2.6f, 0.6f), AbyssKit.Shell, false);
            B(Spine, new Vector3(0f, 9f, -2.6f), new Vector3(4f, 10f, 1f), AbyssKit.ShellDark);
            // faixa de runas à direita das costas (parte de baixo): x 0,6..3,5, face de trás em z = −3,35
            for (int i = 0; i < 4; i++) Rune(Spine, new Vector3(LaneX, 5.8f + 2.4f * i, -2.75f), new Vector3(LaneWidth, 2.4f, 1.2f));
            // trilho escuro do lado de fora da faixa: a lateral das runas não agarra (quem sobe a rampa agarra a face de trás)
            B(Spine, new Vector3(3.65f, 9.4f, -2.75f), new Vector3(0.3f, 9.6f, 1.2f), AbyssKit.ShellDark, true, null, "LaneRail");
            // barbatanas em volta do núcleo (Sigilo II) e a plataforma do núcleo. A plataforma passa por baixo da
            // barbatana direita até x 1,25: quando ela sai (Sigilo II quebrado), do núcleo se anda até a faixa.
            nicheFin = B(Spine, new Vector3(NicheX + 2.1f, 11.5f, -5.5f), new Vector3(0.9f, 8f, 3.8f), AbyssKit.ShellDark, true, null, "NicheFinR");
            B(Spine, new Vector3(NicheX - 2.1f, 11.5f, -5.5f), new Vector3(0.9f, 8f, 3.8f), AbyssKit.ShellDark, true, null, "NicheFinL");
            Rest(Spine, new Vector3(-0.85f, 10.9f, -5.2f), new Vector3(4.2f, 0.6f, 3.6f));
            // tampa do nicho: ninguém cai de cima direto no núcleo (o caminho é a escada de placas dorsais)
            B(Spine, new Vector3(NicheX, 16.6f, -5.2f), new Vector3(3.3f, 0.6f, 3.6f), AbyssKit.ShellDark);
            sigilAnchor[1] = Anchor("SigilII", Spine, new Vector3(NicheX, 12.6f, -3.16f), Vector3.back);

            // peito: caixa aberta na frente (o Anjo brilha entre as costelas)
            B(Chest, new Vector3(0f, 18f, -2.3f), new Vector3(9f, 8f, 1.4f), AbyssKit.Shell);
            B(Chest, new Vector3(4f, 18f, 0f), new Vector3(1.2f, 8f, 4f), AbyssKit.Shell);
            B(Chest, new Vector3(-4f, 18f, 0f), new Vector3(1.2f, 8f, 4f), AbyssKit.Shell);
            B(Chest, new Vector3(0f, 21.6f, 0f), new Vector3(9.5f, 1.2f, 5.2f), AbyssKit.Shell);
            B(Chest, new Vector3(0f, 14.4f, 0f), new Vector3(8f, 0.8f, 4.6f), AbyssKit.ShellDark);
            float[] ribs = { 15.8f, 17.4f, 19f, 20.4f };
            foreach (float y in ribs) B(Chest, new Vector3(0f, y, 2f), new Vector3(J(7.2f), 0.6f, 0.8f), AbyssKit.ShellDark, false);
            // faixa de runas (parte de cima): até a gola (y 21,4), todas com a face de trás em z = −3,35; trilho de fora
            // abaixo e acima da omoplata (que cobre a lateral no meio)
            for (int i = 0; i < 3; i++) Rune(Chest, new Vector3(LaneX, 15.4f + 2.4f * i, -2.75f), new Vector3(LaneWidth, 2.4f, 1.2f));
            B(Chest, new Vector3(3.65f, 15f, -2.75f), new Vector3(0.3f, 1.6f, 1.2f), AbyssKit.ShellDark, true, null, "LaneRail");
            B(Chest, new Vector3(3.65f, 20.05f, -2.75f), new Vector3(0.3f, 2.7f, 1.2f), AbyssKit.ShellDark, true, null, "LaneRail");
            // omoplata direita (junta da asa de cima) com o Sigilo I na face de trás, alinhada com a faixa
            B(Chest, new Vector3(4.4f, 17f, -2.8f), new Vector3(2f, 2.4f, 1.1f), AbyssKit.ShellDark, true, null, "ShoulderBladeR");
            B(Chest, new Vector3(-4.4f, 17f, -2.8f), new Vector3(2f, 2.4f, 1.1f), AbyssKit.ShellDark, true, null, "ShoulderBladeL");
            sigilAnchor[0] = Anchor("SigilI", Chest, new Vector3(4.4f, 17f, -3.37f), new Vector3(0.1f, 0.15f, -1f));
            // em cima da omoplata: descanso e largada para as placas dorsais
            Rest(Chest, new Vector3(4.6f, 18.45f, -4f), new Vector3(2.4f, 0.5f, 3.4f));
            // gola, à direita do pescoço: descanso no topo da faixa e pé das runas do lado da cabeça (Sigilo III)
            Rest(Chest, new Vector3(4f, 22.45f, -1.85f), new Vector3(1.4f, 0.5f, 1.5f));
            // ombros (descanso em cima)
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -1f : 1f;
                B(shoulder[s], new Vector3(7.2f * x, 20f, 0f), new Vector3(3.6f, 3f, 4f), AbyssKit.Shell);
                Rest(shoulder[s], new Vector3(7.2f * x, 21.75f, 0f), new Vector3(3.4f, 0.5f, 3.8f));
                // runas atrás do ombro: da asa paralisada / da omoplata sobe-se para o ombro
                if (s == 1) Rune(shoulder[s], new Vector3(7.2f, 20.2f, -2.6f), new Vector3(2.4f, 2.4f, 1.2f));
            }
        }

        void BuildHead()
        {
            B(Head, new Vector3(0f, 23.2f, -0.4f), new Vector3(3.6f, 2.4f, 3.4f), AbyssKit.ShellDark);   // pescoço
            B(Head, new Vector3(0f, 27f, 0.3f), new Vector3(6f, 7.6f, 6f), AbyssKit.Shell);              // crânio
            B(Head, new Vector3(0f, 26.6f, 3.45f), new Vector3(4.6f, 4.4f, 0.6f), AbyssKit.ShellDark, false);
            B(Head, new Vector3(0f, 28.7f, 3.7f), new Vector3(5.4f, 0.7f, 1f), AbyssKit.Shell, false);    // sobrancelha
            B(Head, new Vector3(0f, 25.2f, 3.9f), new Vector3(1.4f, 1.6f, 0.8f), AbyssKit.Shell, false);   // "nariz"
            // olhos (luz pura)
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -1.1f : 1.1f;
                eyes[s] = AbyssKit.GlowObject(Head, "Eye" + Side(s), AbyssKit.Cube, new Vector3(x, 27.3f, 3.82f) - restRoot[Head], new Vector3(1f, 0.45f, 0.3f), AbyssKit.EyeColor);
                blocks.Add(eyes[s].transform);
            }
            EyePoint = Anchor("EyePoint", Head, new Vector3(0f, 27.3f, 4f), Vector3.forward);
            // runas na nuca e no topo (Sigilo III)
            for (int i = 0; i < 3; i++) Rune(Head, new Vector3(0f, 24.6f + 2.4f * i, -3.15f), new Vector3(2.6f, 2.4f, 1f));
            Rune(Head, new Vector3(0f, 31.1f, -1.5f), new Vector3(3.2f, 0.6f, 3f));
            Rune(Head, new Vector3(0f, 31.1f, 1.3f), new Vector3(3.2f, 0.6f, 2.6f));
            // runas do lado direito da cabeça (x 3,3..4,5, fora do alcance do crânio): da gola até o topo
            for (int i = 0; i < 3; i++) Rune(Head, new Vector3(3.9f, 24.6f + 2.4f * i, 0.3f), new Vector3(1.2f, 2.4f, 2.6f));
            B(Head, new Vector3(3.15f, 27f, 0.3f), new Vector3(0.3f, 7.2f, 2.4f), AbyssKit.ShellDark, false);   // junta com o crânio
            sigilAnchor[2] = Anchor("SigilIII", Head, new Vector3(0f, 31.45f, 1.7f), new Vector3(0f, 0.85f, 0.5f));
            // coroa: anel de blocos creme e a auréola acima
            for (int i = 1; i < 10; i++)   // sem o bloco 0 (+X): é onde as runas do lado da cabeça chegam no topo
            {
                float a = i * 36f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * 3.9f, 31.2f + (i % 2) * 0.5f, 0.3f + Mathf.Sin(a) * 3.9f);
                B(Head, p, new Vector3(J(1.1f), J(1.6f + (i % 2) * 0.8f), J(1.1f)), i % 5 == 0 ? AbyssKit.Red : AbyssKit.Cream, false,
                  Quaternion.Euler(0f, -i * 36f, 0f), "Crown");
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                var g = AbyssKit.GlowObject(Head, "Halo" + i, AbyssKit.Cube,
                    new Vector3(Mathf.Cos(a) * 5.6f, 34.6f, -1.5f + Mathf.Sin(a) * 5.6f) - restRoot[Head],
                    new Vector3(0.9f, 0.35f, 0.35f), AbyssKit.GoldGlow * 0.8f);
                g.transform.localRotation = Quaternion.Euler(0f, -i * 22.5f, 0f);
                blocks.Add(g.transform);
            }
        }

        void BuildArm(int s)
        {
            float x = s == 0 ? -1f : 1f;
            B(shoulder[s], new Vector3(7.6f * x, 15f, 0.2f), new Vector3(2.6f, 8f, 2.6f), AbyssKit.Shell);
            B(forearm[s], new Vector3(7.6f * x, 11f, 0.2f), new Vector3(3f, 2f, 3f), AbyssKit.ShellDark);
            B(forearm[s], new Vector3(7.6f * x, 7.4f, 0.4f), new Vector3(2.4f, 6.8f, 2.4f), AbyssKit.Shell);
            B(forearm[s], new Vector3(7.6f * x, 6f, 0.4f), new Vector3(2.8f, 1.4f, 2.8f), AbyssKit.Teal, false);
            B(hand[s], new Vector3(7.6f * x, 2.8f, 0.6f), new Vector3(2.2f, 2.4f, 1.3f), AbyssKit.Shell);
            for (int f = 0; f < 3; f++)
                B(hand[s], new Vector3(7.6f * x + (f - 1) * 0.7f * x, 0.9f, 0.7f), new Vector3(0.5f, J(1.6f), 0.5f), AbyssKit.ShellDark, false);
        }

        void BuildWing(int pair, int s)
        {
            float x = s == 0 ? -1f : 1f;
            Vector3 root = new Vector3(WingRoot[pair].x * x, WingRoot[pair].y, WingRoot[pair].z);
            // junta (na asa de baixo fica embaixo da prancha: não pode barrar quem sobe a rampa)
            if (pair == 2) B(wingIn[pair, s], root + new Vector3(0f, -0.8f, 0f), new Vector3(2f, 1.6f, 2f), AbyssKit.ShellDark, false);
            else B(wingIn[pair, s], root, new Vector3(2.2f, 2.2f, 2f), AbyssKit.ShellDark, false);

            string edgeMat = pair == 0 ? AbyssKit.Red : AbyssKit.Teal;
            float total = WingLenIn[pair] + WingLenOut[pair];
            for (int seg = 0; seg < 2; seg++)
            {
                Transform bone = seg == 0 ? wingIn[pair, s] : wingOut[pair, s];
                float len = seg == 0 ? WingLenIn[pair] : WingLenOut[pair];
                Vector3 segRoot = restRoot[bone];
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                float pl = len / n;
                for (int i = 0; i < n; i++)
                {
                    float along = pl * (i + 0.5f);
                    float tAll = (seg == 0 ? along : WingLenIn[pair] + along) / total;
                    float width = Mathf.Lerp(2.8f, 1.6f, tAll);
                    // prancha (anda-se nela: rampa e ponte de descanso). As do par do meio não têm colisor: batem ao lado
                    // da faixa de runas e só atrapalhariam quem sobe.
                    var plank = B(bone, segRoot + new Vector3(along * x, 0f, 0f), new Vector3(pl, 0.8f, width), AbyssKit.Shell, pair != 1, null, "Plank");
                    if (pair == 0 && s == 1)
                    {
                        var c = plank.gameObject.AddComponent<ClimbableSurface>();
                        c.climbable = false;
                        c.restSpot = false;   // vira descanso quando a asa é paralisada
                        wingRest.Add(c);
                    }
                    // borda de ataque colorida
                    B(bone, segRoot + new Vector3(along * x, 0.15f, width * 0.5f + 0.25f), new Vector3(pl, 0.5f, 0.5f), edgeMat, false, null, "Edge");
                    // penas: lâminas para trás, mais longas para fora, em leque
                    float fl = Mathf.Lerp(3f, pair == 2 ? 7f : 10f, tAll);
                    float fan = Mathf.Lerp(-4f, -26f, tAll) * x;
                    string fm = (i + seg * 7 + pair) % 4 == 0 ? (pair == 1 ? AbyssKit.Teal : pair == 0 ? AbyssKit.Red : AbyssKit.Cream)
                              : (i % 2 == 0 ? AbyssKit.White : AbyssKit.Cream);
                    Quaternion q = Quaternion.Euler(0f, fan, 0f);
                    Vector3 fp = segRoot + new Vector3(along * x, -0.3f, -width * 0.5f) + q * new Vector3(0f, 0f, -fl * 0.5f);
                    B(bone, fp, new Vector3(pl * 0.8f, 0.35f, fl), fm, false, q, "Feather");
                }
            }
        }

        void BuildTail()
        {
            for (int i = 0; i < tail.Count; i++)
            {
                float s = Mathf.Lerp(2.4f, 0.9f, i / (float)(tail.Count - 1));
                Vector3 p = restRoot[tail[i]] + new Vector3(0f, -1.2f, 0f);
                B(tail[i], p, new Vector3(s, 2.2f, s), i % 2 == 0 ? AbyssKit.Red : AbyssKit.Teal, false, Quaternion.Euler(0f, i * 25f, 0f), "Tail");
                if (i % 3 == 1)
                    B(tail[i], p + new Vector3(0f, 0f, -s * 0.6f), new Vector3(0.4f, 1.4f, s * 0.9f), AbyssKit.ShellDark, false, null, "TailSpine");
            }
        }

        void BuildDorsal()
        {
            for (int i = 0; i < dorsal.Length; i++)
            {
                Vector3 c = restRoot[dorsal[i]];
                Rest(dorsal[i], c, new Vector3(2.4f, 0.6f, 2.4f)).name = "DorsalPlate";
                B(dorsal[i], c + new Vector3(0f, -0.6f, 0f), new Vector3(1.2f, 0.6f, 1.2f), i % 2 == 0 ? AbyssKit.Red : AbyssKit.Teal, false, null, "DorsalKeel");
            }
        }

        void BuildCore()
        {
            CorePoint = Anchor("Core", Chest, new Vector3(0f, 17.8f, 0.6f), Vector3.forward);
            var go = new GameObject("AngelCore");
            go.transform.SetParent(CorePoint, false);
            go.transform.localScale = Vector3.one * 1.15f;
            Angel = go.AddComponent<AngelVisual>();
            Angel.EnsureBuilt();
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            Angel.SetPose(AngelVisual.Pose.WingsSpread, 4f);
            CoreLight = AngelFX.PointLight(CorePoint, Vector3.zero, new Color(1f, 0.82f, 0.55f), 26f, 3f);
        }

        Transform Anchor(string name, Transform bone, Vector3 rootPos, Vector3 normal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.localPosition = rootPos - restRoot[bone];
            go.transform.localRotation = Quaternion.LookRotation(normal.normalized, Mathf.Abs(normal.normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            return go.transform;
        }

        // =====================================================================
        // Absorção dos blocos (transformação)
        // =====================================================================

        /// <summary>
        /// O Anjo absorve os blocos: cada bloco (já na pose final) voa de uma fonte (espirais/ilhas) até o corpo,
        /// do núcleo para fora, ao longo de 'duration' segundos.
        /// </summary>
        public void Assemble(float duration, System.Func<System.Random, Vector3> source)
        {
            var asm = BlockAssembler.Get();
            Vector3 core = CorePoint.position;
            float maxD = 1f;
            foreach (var b in blocks) if (b != null) maxD = Mathf.Max(maxD, Vector3.Distance(b.position, core));
            var r = new System.Random(911);
            foreach (var b in blocks)
            {
                if (b == null) continue;
                float k = Vector3.Distance(b.position, core) / maxD;
                float delay = k * duration * 0.75f + (float)r.NextDouble() * duration * 0.12f;
                Vector3 from = source != null ? source(r) : core + Random.onUnitSphere * 80f;
                Vector3 fromLocal = b.parent.InverseTransformPoint(from);
                asm.Fly(b, delay, Mathf.Lerp(1.1f, 1.8f, (float)r.NextDouble()), fromLocal, 8f, r.Next(4) == 0 ? r.Next(AbyssSynth.ChimeNotes) : -1);
            }
        }

        /// <summary>Esconde todos os blocos (antes da transformação).</summary>
        public void SetBlocksVisible(bool on)
        {
            foreach (var b in blocks)
                if (b != null && b.TryGetComponent(out Renderer r)) r.enabled = on;
        }

        /// <summary>
        /// Antes da transformação o corpo não existe: esconde os blocos E os enfeites de luz (halo, brilhos),
        /// sem tocar no Anjo nem nos Sigilos (o controlador cuida deles).
        /// </summary>
        public void SetBodyVisible(bool on)
        {
            SetBlocksVisible(on);
            var blockSet = new HashSet<Transform>(blocks);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (blockSet.Contains(r.transform)) continue;
                if (Angel != null && r.transform.IsChildOf(Angel.transform)) continue;
                if (r.GetComponentInParent<Sigil>(true) != null) continue;
                r.enabled = on;
            }
        }

        /// <summary>O Anjo no núcleo (e a luz dele) aparece/some.</summary>
        public void SetAngelVisible(bool on)
        {
            if (Angel != null) Angel.gameObject.SetActive(on);
            if (CoreLight != null) CoreLight.enabled = on;
        }

        /// <summary>
        /// Liga/desliga os colisores sólidos do corpo: antes e durante a transformação ele não tem chão nem paredes
        /// (o corpo é montado no Init, longe e invisível). Os gatilhos dos Sigilos e os colisores do Anjo ficam como estão.
        /// </summary>
        public void SetSolid(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                if (Angel != null && c.transform.IsChildOf(Angel.transform)) continue;
                c.enabled = on;
            }
        }

        // =====================================================================
        // Sigilo I: asa paralisada
        // =====================================================================

        public void ParalyseWing()
        {
            WingParalysed = true;
            foreach (var c in wingRest) if (c != null) c.restSpot = true;
        }

        // =====================================================================
        // Sigilo II: o nicho abre
        // =====================================================================

        /// <summary>
        /// Sigilo II destruído: a barbatana direita do nicho se recolhe (silent = some na hora: checkpoint) e do
        /// núcleo se anda até a faixa de runas, o caminho para a coroa.
        /// </summary>
        public void OpenNiche(bool silent)
        {
            if (NicheOpen) return;
            NicheOpen = true;
            if (nicheFin == null) return;
            if (nicheFin.TryGetComponent(out Collider c)) c.enabled = false;
            blocks.Remove(nicheFin);
            if (silent) Destroy(nicheFin.gameObject);
            else BlockAssembler.Get().Shrink(nicheFin, 0f, 0.35f, true);
            nicheFin = null;
        }

        // =====================================================================
        // Pose
        // =====================================================================

        /// <summary>Aplica a pose de todos os ossos (chamar no Update, depois de mover a raiz).</summary>
        public void Animate(float dt, float time)
        {
            if (!built) return;
            flapPhase += dt * FlapRate * Mathf.PI * 2f * Mathf.Lerp(1f, 0.45f, Stagger);
            paralyse = Mathf.MoveTowards(paralyse, WingParalysed ? 1f : 0f, dt * 0.6f);
            plantSmooth = Plant;
            float shake = Shake;
            float st = Stagger;

            Quaternion Noise(float amp, float seed)
            {
                if (shake <= 0f) return Quaternion.identity;
                float tt = time * 9f;
                return Quaternion.Euler(
                    (Mathf.PerlinNoise(seed, tt) * 2f - 1f) * amp * shake,
                    (Mathf.PerlinNoise(seed + 3.1f, tt) * 2f - 1f) * amp * shake * 0.6f,
                    (Mathf.PerlinNoise(seed + 6.7f, tt) * 2f - 1f) * amp * shake);
            }

            // tronco: respiração, atordoado (curva para a frente) e tremor
            float breathe = Mathf.Sin(time * 0.9f) * 1.2f;
            Pelvis.localRotation = Noise(2.5f, 1f);
            Spine.localRotation = Quaternion.Euler(breathe + st * 16f, 0f, 0f) * Noise(3.5f, 2f);
            Chest.localRotation = Quaternion.Euler(-breathe * 0.5f + st * 10f, 0f, 0f) * Noise(3f, 3f);

            // cabeça: olha para o jogador (limitado), cai quando atordoado
            Quaternion look = Quaternion.identity;
            if (LookTarget.HasValue && HeadLook > 0.01f)
            {
                Vector3 d = Chest.InverseTransformDirection(LookTarget.Value - Head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -35f, 35f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -20f, 25f);
                look = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(pitch, yaw, 0f), HeadLook);
            }
            Head.localRotation = Quaternion.Slerp(Head.localRotation, look * Quaternion.Euler(st * 20f, 0f, 0f), 1f - Mathf.Exp(-3f * dt)) * Noise(4f, 4f);

            // braços pendurados, balançando com o voo
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -1f : 1f;
                float swing = Mathf.Sin(flapPhase + 1.2f) * 6f * Flap;
                shoulder[s].localRotation = Quaternion.Euler(swing - st * 12f, 0f, -8f * x + st * 10f * x) * Noise(4f, 5f + s);
                forearm[s].localRotation = Quaternion.Euler(-18f + swing * 0.5f, 0f, 0f);
                hand[s].localRotation = Quaternion.Euler(-10f, 0f, 0f);
            }

            // asas
            for (int p = 0; p < 3; p++)
                for (int s = 0; s < 2; s++)
                    PoseWing(p, s, time);

            // cauda: onda que desce
            for (int i = 0; i < tail.Count; i++)
            {
                float a = Mathf.Sin(time * 1.3f - i * 0.55f) * 7f;
                float b = Mathf.Cos(time * 0.9f - i * 0.45f) * 5f;
                tail[i].localRotation = Quaternion.Euler(a - 4f + st * 6f, 0f, b) * Noise(6f, 10f + i);
            }

            // placas dorsais: escada fixa atrás das costas, só um balanço leve de lado (defasado)
            for (int i = 0; i < dorsal.Length; i++)
            {
                Vector3 c = DorsalBase[i] + new Vector3(Mathf.Sin(time * 0.5f + i * 1.7f) * DorsalSway, 0f, 0f);
                dorsal[i].localPosition = c - restRoot[Spine];
                dorsal[i].localRotation = Quaternion.identity;
            }

            // olhos
            float glow = EyeGlow * (1f - 0.6f * st);
            for (int s = 0; s < 2; s++) if (eyes[s] != null) AbyssKit.SetColor(eyes[s], AbyssKit.EyeColor * glow);
        }

        void PoseWing(int p, int s, float time)
        {
            float x = s == 0 ? -1f : 1f;
            Transform win = wingIn[p, s], wout = wingOut[p, s];
            // pose base: aberta, varrida para trás; cada par bate defasado
            float sweep = p == 0 ? -14f : p == 1 ? -26f : -34f;
            float lift = p == 0 ? 16f : p == 1 ? 2f : -14f;
            float amp = p == 0 ? 26f : p == 1 ? 20f : 15f;
            float phase = flapPhase - p * 0.65f;
            float flap = Mathf.Sin(phase) * amp * Flap;
            float droop = Stagger * (p == 0 ? -30f : -22f);
            float noise = Shake > 0f ? (Mathf.PerlinNoise(p * 3.3f + s, time * 8f) * 2f - 1f) * 8f * Shake : 0f;

            // rotação Z positiva sobe a ponta da asa direita (+X); na esquerda o sinal inverte
            Quaternion inner = Quaternion.Euler(0f, -sweep * x, (lift + flap + droop + noise) * x);
            Quaternion outer = Quaternion.Euler(0f, -6f * x, (Mathf.Sin(phase - 0.8f) * amp * 0.6f * Flap + droop * 0.5f) * x);

            if (p == 0 && s == 1 && paralyse > 0f)
            {
                // Sigilo I destruído: rígida, horizontal e reta — uma ponte
                inner = Quaternion.Slerp(inner, Quaternion.identity, paralyse);
                outer = Quaternion.Slerp(outer, Quaternion.identity, paralyse);
            }

            if (p == 2 && ((PlantSide > 0) == (s == 1)) && plantSmooth > 0f)
            {
                // rampa: a asa inteira aponta para o ponto de apoio, reta (a prancha vira chão)
                Transform parent = win.parent;
                Vector3 to = parent.InverseTransformPoint(PlantPoint) - win.localPosition;
                if (to.sqrMagnitude > 0.01f)
                {
                    Quaternion aim = Quaternion.FromToRotation(new Vector3(x, 0f, 0f), to.normalized);
                    // mantém a prancha "de face para cima" (sem rolar em volta do próprio eixo)
                    Vector3 up = aim * Vector3.up;
                    Vector3 axis = to.normalized;
                    Vector3 wantUp = Vector3.ProjectOnPlane(parent.InverseTransformDirection(Vector3.up), axis).normalized;
                    if (wantUp.sqrMagnitude > 0.01f) aim = Quaternion.FromToRotation(up, wantUp) * aim;
                    inner = Quaternion.Slerp(inner, aim, plantSmooth);
                    outer = Quaternion.Slerp(outer, Quaternion.identity, plantSmooth);
                }
            }
            win.localRotation = inner;
            wout.localRotation = outer;
        }

        // =====================================================================
        // Fim
        // =====================================================================

        /// <summary>Solta os blocos do corpo (o fim os puxa para o buraco negro). Devolve os blocos.</summary>
        public List<Transform> DetachBlocks(Transform newParent)
        {
            var list = new List<Transform>(blocks.Count);
            foreach (var b in blocks)
            {
                if (b == null) continue;
                if (b.TryGetComponent(out Collider c)) c.enabled = false;
                b.SetParent(newParent, true);
                list.Add(b);
            }
            return list;
        }
    }
}
