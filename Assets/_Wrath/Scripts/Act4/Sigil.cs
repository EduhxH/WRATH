using System;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Enemies;

namespace Wrath.Act4
{
    /// <summary>
    /// Um Sigilo do Colosso: o desenho dourado (dois anéis, raios, losango), um núcleo de luz girando, rachaduras
    /// que aparecem com o dano e um gatilho (BoxCollider isTrigger) que a estocada da espada procura.
    /// Só o Sigilo atual fica aceso (os outros ficam apagados, cinza). 100 de vida: 2 estocadas cheias.
    /// Ao quebrar: estilhaço, clarão e um gêiser de luz saindo da ferida.
    /// O transform é a âncora: +Z = normal da superfície (para fora).
    /// </summary>
    public class Sigil : MonoBehaviour
    {
        public int Index { get; private set; }
        public float MaxHealth { get; private set; } = 100f;
        public float Health { get; private set; }
        public bool Active { get; private set; }
        public bool Broken { get; private set; }
        public Vector3 Normal => transform.forward;
        public Vector3 Center => transform.position;
        public float Fraction => MaxHealth > 0f ? Health / MaxHealth : 0f;

        public event Action<Sigil, float> Stabbed;
        public event Action<Sigil> Shattered;

        MeshRenderer glyph, core;
        readonly List<MeshRenderer> cracks = new List<MeshRenderer>();
        Light glow;
        BoxCollider trigger;
        float hitFlash, activeBlend;

        static readonly Color Dim = new Color(0.32f, 0.3f, 0.28f);
        static readonly Color Dead = new Color(0.12f, 0.11f, 0.11f);

        public static Sigil Create(Transform anchor, int index, float health)
        {
            var s = anchor.gameObject.AddComponent<Sigil>();
            s.Index = index;
            s.MaxHealth = health;
            s.Health = health;
            s.BuildVisual();
            s.SetActive(false);
            return s;
        }

        void BuildVisual()
        {
            glyph = AbyssKit.GlowObject(transform, "Glyph", AbyssKit.QuadXY, new Vector3(0f, 0f, 0.06f), Vector3.one * 2f, Dim, AbyssKit.SigilGlyph);
            core = AbyssKit.GlowObject(transform, "Core", AngelFX.Octahedron, new Vector3(0f, 0f, 0.35f), Vector3.one * 0.45f, Dim);
            var r = new System.Random(31 + Index * 7);
            for (int i = 0; i < 6; i++)
            {
                float ang = (float)r.NextDouble() * 180f;
                float len = 0.5f + (float)r.NextDouble() * 0.7f;
                var c = AbyssKit.GlowObject(transform, "Crack" + i, AbyssKit.Cube,
                    new Vector3(((float)r.NextDouble() - 0.5f) * 0.9f, ((float)r.NextDouble() - 0.5f) * 0.9f, 0.08f),
                    new Vector3(0.06f, len, 0.04f), AbyssKit.GoldGlow * 1.6f);
                c.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                c.enabled = false;
                cracks.Add(c);
            }
            glow = AngelFX.PointLight(transform, new Vector3(0f, 0f, 0.9f), new Color(1f, 0.8f, 0.45f), 9f, 0f);
            var tgo = new GameObject("StabTarget");
            tgo.transform.SetParent(transform, false);
            trigger = tgo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0f, 0.45f);
            trigger.size = new Vector3(1.9f, 1.9f, 1.3f);
        }

        /// <summary>O Sigilo desperta (acende, pulsa, a bússola aponta para ele) ou apaga.</summary>
        public void SetActive(bool on)
        {
            if (Broken) on = false;
            if (on && !Active) AbyssAudio.At(AbyssSfx.Reveal, transform.position, 0.8f, 1f, 160f);
            Active = on;
            if (trigger != null) trigger.enabled = on;
        }

        /// <summary>Checkpoint: já quebrado, sem efeito, som nem evento.</summary>
        public void BreakSilently()
        {
            Health = 0f;
            Broken = true;
            Active = false;
            activeBlend = 0f;
            if (trigger != null) trigger.enabled = false;
            foreach (var c in cracks) c.enabled = false;
        }

        /// <summary>Recebe uma estocada. Devolve true se quebrou.</summary>
        public bool Stab(float damage, Vector3 point)
        {
            if (!Active || Broken || damage <= 0f) return false;
            Health = Mathf.Max(0f, Health - damage);
            hitFlash = 1f;
            float lost = 1f - Fraction;
            for (int i = 0; i < cracks.Count; i++) cracks[i].enabled = lost >= (i + 1f) / (cracks.Count + 1f);
            AngelFX.Burst(point, Normal, 26, AbyssKit.SigilColor, 4f, 14f, 0.7f, 0.08f, 0.25f, 0.25f, 0.6f);
            AbyssAudio.At(AbyssSfx.Stab, point, 1f, 1f + lost * 0.15f, 60f);
            Stabbed?.Invoke(this, damage);
            if (Health <= 0f)
            {
                Shatter();
                return true;
            }
            return false;
        }

        void Shatter()
        {
            Broken = true;
            Active = false;
            if (trigger != null) trigger.enabled = false;
            Vector3 p = transform.position + Normal * 0.4f;
            AngelFX.Flash(p, 5f, AbyssKit.SigilColor, 0.45f, 14f);
            AngelFX.Burst(p, Normal, 90, AbyssKit.SigilColor, 6f, 24f, 0.6f, 0.1f, 0.4f, 0.5f, 1.4f, 0.4f);
            AngelFX.RingBurst(p, 1.2f, 40, AbyssKit.GoldGlow, 3f, 6f, 0.25f, 0.8f);
            AbyssAudio.At(AbyssSfx.Shatter, p, 1f, 1f, 200f);
            AbyssAudio.At(AbyssSfx.Geyser, p, 0.9f, 1f, 200f);
            foreach (var c in cracks) c.enabled = false;
            SpawnGeyser(p);
            Shattered?.Invoke(this);
        }

        /// <summary>Gêiser de luz: coluna dourada que sai da ferida e se apaga em ~2,5 s.</summary>
        void SpawnGeyser(Vector3 p)
        {
            var go = new GameObject("LightGeyser");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.forward * 0.3f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
            var col = AbyssKit.GlowObject(go.transform, "Column", AbyssKit.Cube, Vector3.zero, new Vector3(0.5f, 0.01f, 0.5f), AbyssKit.SigilColor * 1.4f);
            var halo = AbyssKit.GlowObject(go.transform, "Sheath", AbyssKit.Cube, Vector3.zero, new Vector3(1.1f, 0.01f, 1.1f), AbyssKit.GoldGlow * 0.5f);
            var g = go.AddComponent<GeyserFX>();
            g.core = col;
            g.sheath = halo;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            activeBlend = Mathf.MoveTowards(activeBlend, Active ? 1f : 0f, dt * 1.5f);
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 3f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3.2f);
            Color c = Broken ? Dead : Color.Lerp(Dim, AbyssKit.SigilColor * pulse, activeBlend);
            c += AbyssKit.SigilColor * hitFlash * 1.5f;
            if (glyph != null) AbyssKit.SetColor(glyph, c);
            if (core != null)
            {
                AbyssKit.SetColor(core, Broken ? Dead : c * 1.3f);
                core.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f) * Quaternion.Euler(Time.time * 25f, Time.time * 33f, 0f);
                core.enabled = !Broken;
            }
            if (glow != null) glow.intensity = Broken ? 0f : (activeBlend * 3.2f * pulse + hitFlash * 8f);
        }
    }

    /// <summary>A coluna de luz do Sigilo quebrado: sobe rápido, engrossa e some.</summary>
    public class GeyserFX : MonoBehaviour
    {
        public MeshRenderer core, sheath;
        float t;
        const float Life = 2.6f;

        void Update()
        {
            t += Time.deltaTime;
            float k = t / Life;
            if (k >= 1f) { Destroy(gameObject); return; }
            float h = 70f * AbyssKit.EaseOutCubic(Mathf.Clamp01(k * 3f));
            float fade = 1f - Mathf.Clamp01((k - 0.35f) / 0.65f);
            if (core != null)
            {
                core.transform.localScale = new Vector3(0.5f * fade + 0.05f, h, 0.5f * fade + 0.05f);
                core.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                AbyssKit.SetColor(core, AbyssKit.SigilColor * (1.4f * fade));
            }
            if (sheath != null)
            {
                float w = Mathf.Lerp(0.6f, 2.2f, k);
                sheath.transform.localScale = new Vector3(w, h * 0.8f, w);
                sheath.transform.localPosition = new Vector3(0f, h * 0.4f, 0f);
                AbyssKit.SetColor(sheath, AbyssKit.GoldGlow * (0.45f * fade * fade));
            }
        }
    }
}
