using UnityEngine;
using Wrath.Act4;
using Wrath.Player;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Som do vale, sem música: água do riacho (3D, segue o trecho mais perto de quem escuta), brisa (2D, em rajadas
    /// que também balançam mais as folhas nos shaders) e pássaros distantes cantando nas copas a 25-80 m, às vezes
    /// um respondendo ao outro. Tudo sintetizado pelo AbyssSynth (Warmup(true) gera antes de precisar).
    /// </summary>
    public class EpilogueAmbience : MonoBehaviour
    {
        [Range(0f, 1f)] public float streamVolume = 0.75f;
        [Range(0f, 1f)] public float breezeVolume = 0.32f;
        [Range(0f, 1f)] public float birdVolume = 0.7f;
        [Tooltip("Intervalo entre cantos (s).")]
        public Vector2 birdInterval = new Vector2(2f, 7f);
        [Tooltip("Distância dos pássaros (m).")]
        public Vector2 birdDistance = new Vector2(25f, 80f);

        /// <summary>Volume geral (o diretor sobe no acordar e desce na saída).</summary>
        public float Master { get; set; } = 1f;

        ValleyBuilder valley;
        AudioSource stream, streamFar, breeze;
        AudioSource[] birds;
        int nextBird;
        float birdTimer = 1.5f, replyTimer = -1f, gustSeed;
        Vector3 lastSinger;

        public static EpilogueAmbience Create(ValleyBuilder valley)
        {
            var go = new GameObject("[EpilogueAmbience]");
            var a = go.AddComponent<EpilogueAmbience>();
            a.valley = valley;
            a.Init();
            return a;
        }

        void Init()
        {
            AbyssSynth.Warmup(true);
            gustSeed = Random.value * 100f;
            stream = Source("Stream", AbyssSynth.StreamLoop, true, 1f, 4f, 60f);
            streamFar = Source("StreamFar", AbyssSynth.StreamLoop, true, 1f, 4f, 60f);
            streamFar.pitch = 0.93f;
            breeze = Source("Breeze", AbyssSynth.BreezeLoop, true, 0f, 1f, 2f);
            stream.Play();
            streamFar.Play();
            // a segunda água começa no meio do loop: as duas não somam em fase
            if (streamFar.clip != null) streamFar.timeSamples = streamFar.clip.samples / 2;
            breeze.Play();
            birds = new AudioSource[4];
            for (int i = 0; i < birds.Length; i++) birds[i] = Source("Bird" + i, null, false, 1f, 8f, 150f);
        }

        AudioSource Source(string name, AudioClip clip, bool loop, float spatial, float minDist, float maxDist)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            return s;
        }

        /// <summary>Para tudo na hora (antes de trocar de cena).</summary>
        public void StopAll()
        {
            stream.Stop();
            streamFar.Stop();
            breeze.Stop();
            foreach (var b in birds) b.Stop();
            enabled = false;
        }

        Vector3 ListenerPosition()
        {
            var p = WrathPlayer.Instance;
            if (p != null) return p.EyePosition;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        void Update()
        {
            if (valley == null) return;
            Vector3 L = ListenerPosition();
            float dt = Time.deltaTime;
            float master = Mathf.Clamp01(Master);

            // riacho: a fonte fica no ponto mais perto; a segunda, um trecho adiante (largura no estéreo)
            var pts = valley.StreamPoints;
            if (pts.Count > 0)
            {
                int best = 0;
                float bestD = float.MaxValue;
                for (int i = 0; i < pts.Count; i++)
                {
                    float d = (pts[i] - L).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                stream.transform.position = pts[best];
                streamFar.transform.position = pts[Mathf.Min(pts.Count - 1, best + 3)];
                stream.volume = streamVolume * master;
                streamFar.volume = streamVolume * 0.55f * master;
            }

            // brisa em rajadas, e as folhas acompanham
            float gust = Smooth(0.35f, 0.75f, Mathf.PerlinNoise(Time.time * 0.11f, gustSeed));
            breeze.volume = breezeVolume * master * (0.55f + 0.75f * gust);
            breeze.pitch = 0.95f + 0.1f * gust;
            valley.SetWind(valley.windStrength * (0.7f + 0.9f * gust));

            // pássaros
            birdTimer -= dt;
            if (birdTimer <= 0f)
            {
                birdTimer = Random.Range(birdInterval.x, birdInterval.y);
                if (Sing(L, Vector3.zero) && Random.value < 0.3f) replyTimer = Random.Range(0.8f, 1.8f);
            }
            if (replyTimer > 0f)
            {
                replyTimer -= dt;
                if (replyTimer <= 0f) Sing(L, lastSinger);
            }
        }

        /// <summary>Um canto numa copa distante. avoid = não cantar da mesma árvore (resposta).</summary>
        bool Sing(Vector3 listener, Vector3 avoid)
        {
            var tops = valley.TreeTops;
            if (tops.Count == 0 || Silent) return false;
            Vector3 spot = Vector3.zero;
            bool found = false;
            for (int i = 0; i < 14 && !found; i++)
            {
                Vector3 t = tops[Random.Range(0, tops.Count)];
                float d = Vector3.Distance(t, listener);
                if (d < birdDistance.x || d > birdDistance.y) continue;
                if (avoid != Vector3.zero && Vector3.Distance(t, avoid) < 10f) continue;
                spot = t;
                found = true;
            }
            if (!found) return false;
            var src = birds[nextBird++ % birds.Length];
            src.transform.position = spot;
            src.clip = AbyssSynth.Bird(Random.Range(0, 3));
            src.pitch = Random.Range(0.9f, 1.15f);
            src.volume = birdVolume * Mathf.Clamp01(Master) * Random.Range(0.6f, 1f);
            src.Play();
            lastSinger = spot;
            return true;
        }

        bool Silent => Master <= 0.01f;

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
