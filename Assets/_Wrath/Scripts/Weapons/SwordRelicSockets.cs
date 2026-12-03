using System.Collections.Generic;
using UnityEngine;

namespace Wrath.Weapons
{
    /// <summary>
    /// As 9 relíquias encravadas na lâmina da Espada do Éden (nós Relic_1 ... Relic_9 do modelo, da guarda para a ponta).
    /// Cada uma acende quando o jogador ganha o encantamento do círculo correspondente (Relic_1 = 1º círculo, o boss da demo).
    /// As que faltam ficam apagadas e escuras, como engastes vazios.
    /// </summary>
    public class SwordRelicSockets : MonoBehaviour
    {
        public const int Count = 9;

        [Tooltip("Relic_1 ... Relic_9. O índice é o círculo (0 = mais perto da guarda).")]
        public Renderer[] relics = new Renderer[Count];
        [Tooltip("Cor das relíquias ainda não conquistadas (multiplica a textura).")]
        public Color emptyTint = new Color(0.22f, 0.2f, 0.19f);
        [Tooltip("Força do brilho das relíquias acesas (a cor vem do encantamento).")]
        public float litIntensity = 1.6f;
        [Range(0f, 1f)] public float pulse = 0.25f;
        public float pulseSpeed = 2.4f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        readonly bool[] lit = new bool[Count];
        readonly Color[] litColor = new Color[Count];
        MaterialPropertyBlock mpb;
        bool anyLit;

        public int LitCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Count; i++) if (lit[i]) n++;
                return n;
            }
        }

        /// <summary>True se o modelo tem os nós das relíquias (Relic_1...).</summary>
        public static bool HasSockets(Transform root) => FindDeep(root, "Relic_1") != null;

        /// <summary>Preenche "relics" com os nós Relic_1..Relic_9 que estão abaixo deste objeto.</summary>
        public void FindRelics()
        {
            if (relics == null || relics.Length != Count) relics = new Renderer[Count];
            for (int i = 0; i < Count; i++)
            {
                var t = FindDeep(transform, "Relic_" + (i + 1));
                relics[i] = t != null ? t.GetComponent<Renderer>() : null;
            }
        }

        void Awake()
        {
            if (relics == null || relics.Length != Count || relics[0] == null) FindRelics();
            Apply(1f);
        }

        /// <summary>Acende as relíquias dos encantamentos recebidos (pelo círculo de cada um) e apaga as outras.</summary>
        public void SetEnchantments(IList<SwordEnchantment> enchantments)
        {
            System.Array.Clear(lit, 0, Count);
            anyLit = false;
            if (enchantments != null)
            {
                foreach (var e in enchantments)
                {
                    if (e == null) continue;
                    int i = Mathf.Clamp(e.circle, 0, Count - 1);
                    lit[i] = true;
                    litColor[i] = e.color;
                    anyLit = true;
                }
            }
            Apply(1f);
        }

        void Update()
        {
            if (anyLit && pulse > 0f) Apply(1f + Mathf.Sin(Time.time * pulseSpeed) * pulse);
        }

        void Apply(float strength)
        {
            if (relics == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = 0; i < Count && i < relics.Length; i++)
            {
                var r = relics[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                if (lit[i])
                {
                    mpb.SetColor(BaseColorId, Color.white);
                    mpb.SetColor(EmissionId, litColor[i] * (litIntensity * strength));
                }
                else
                {
                    mpb.SetColor(BaseColorId, emptyTint);
                    mpb.SetColor(EmissionId, Color.black);
                }
                r.SetPropertyBlock(mpb);
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var t = FindDeep(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }
    }
}
