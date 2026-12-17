using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wrath.Core;
using Wrath.Player;

namespace Wrath.Enemies.Goblins
{
    /// <summary>
    /// Fase dos servos (Ato 2, antes do Anjo descer). O Anjo fica no alto, com escudo, invulnerável, só olhando o jogador;
    /// três selos dourados giram em volta dele. Cada onda de goblins derrotada quebra um selo:
    ///   Onda 1: 4 Acólitos.
    ///   Onda 2: 3 Acólitos + 2 Lanceiros.
    ///   Onda 3: o Turiferário + 2 Acólitos + 2 Lanceiros (o mago ergue o Ossário dos cadáveres se ainda estiver vivo).
    /// Depois do 3º selo o escudo some e o Level12Flow chama boss.Begin() (o Anjo desce como antes).
    /// Ao reiniciar (R) depois de vencer os servos, Cleared = true e a fase é pulada; voltar ao título zera.
    /// Uso: yield return ServantsTrial.Create(boss, centro, raio).Run();
    /// </summary>
    public class ServantsTrial : MonoBehaviour
    {
        public static bool Cleared;

        public float watchHeight = 17f;
        public float waveGap = 2.5f;
        [Tooltip("Segundos de aviso (pilar vermelho) antes de cada goblin sair da terra.")]
        public float spawnWarning = 1.6f;

        FallenAngelBoss boss;
        AngelVisual angelVisual;
        Transform center;
        float radius;
        readonly List<Transform> seals = new List<Transform>();
        bool watching;
        int pendingSpawns;   // goblins avisados que ainda não saíram da terra
        float spin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cleared = false;

        public static ServantsTrial Create(FallenAngelBoss boss, Transform center, float radius)
        {
            var t = new GameObject("WRATH Servants Trial").AddComponent<ServantsTrial>();
            t.boss = boss;
            t.center = center;
            t.radius = radius;
            return t;
        }

        public IEnumerator Run()
        {
            GoblinWarrior.Corpses.Clear();
            BeginWatch();
            GameEvents.RaiseBigMessage("THE SERVANTS", "BREAK THE THREE SEALS");
            yield return new WaitForSeconds(1.5f);
            yield return AfterVoice();   // não corta a fala do guia
            AngelSpeaks("tongue_summon");

            yield return Wave(1, () =>
            {
                for (int i = 0; i < 4; i++) SpawnWarrior(GoblinWarrior.Kind.Acolyte, i, 4);
            });
            yield return Wave(2, () =>
            {
                for (int i = 0; i < 3; i++) SpawnWarrior(GoblinWarrior.Kind.Acolyte, i, 5);
                for (int i = 0; i < 2; i++) SpawnWarrior(GoblinWarrior.Kind.Lancer, 3 + i, 5);
            });
            yield return Wave(3, () =>
            {
                GoblinWarrior.Corpses.Clear();   // o mago só usa os mortos desta onda
                Vector3 pos = SpawnPoint(0, 1, 0.75f);
                Beacon(pos, () => GoblinThurifer.Spawn(pos, FaceCenter(pos), center.position, radius * 0.85f), true);
                for (int i = 0; i < 2; i++) SpawnWarrior(GoblinWarrior.Kind.Acolyte, i, 4);
                for (int i = 0; i < 2; i++) SpawnWarrior(GoblinWarrior.Kind.Lancer, 2 + i, 4);
            });

            Cleared = true;
            GoblinWarrior.Corpses.Clear();
            yield return EndWatch();
            Destroy(gameObject);
        }

        IEnumerator Wave(int number, System.Action spawn)
        {
            yield return new WaitForSeconds(0.4f);
            if (number == 1) yield return GuideSays("guide_servants");
            else if (number == 3) yield return GuideSays("guide_thurifer");
            spawn();   // pilares vermelhos onde cada um vai nascer; eles saem da terra spawnWarning s depois
            GameEvents.RaiseBigMessage("SEAL " + Roman(number), (number == 3 ? "THE THURIFER COMES · " : "") + pendingSpawns + " SERVANTS RISE");
            Sfx.Play2D("boss/angel_summon", 0.6f, 1.6f);
            yield return null;
            while (pendingSpawns > 0 || AnyAlive()) yield return null;
            BreakSeal();
            if (number < 3)
            {
                yield return GuideSays("guide_seal");
                yield return AfterVoice();
                AngelSpeaks(number == 1 ? "tongue_rage_01" : "tongue_rage_02");
                yield return new WaitForSeconds(waveGap);
            }
        }

        static bool AnyAlive()
        {
            foreach (var g in GoblinBase.All) if (g != null && !g.IsDead) return true;
            return false;
        }

        static string Roman(int n) => n == 1 ? "I" : n == 2 ? "II" : "III";

        // ------------------------------------------------------------- spawn
        void SpawnWarrior(GoblinWarrior.Kind kind, int index, int count)
        {
            Vector3 pos = SpawnPoint(index, count, Random.Range(0.55f, 0.8f));
            Beacon(pos, () => GoblinWarrior.Spawn(kind, pos, FaceCenter(pos)));
        }

        void Beacon(Vector3 pos, System.Action spawn, bool big = false)
        {
            pendingSpawns++;
            GoblinSpawnBeacon.Create(pos, spawnWarning + Random.Range(0f, 0.25f), () => { pendingSpawns--; spawn(); }, big);
        }

        /// <summary>Pontos num arco do lado oposto ao jogador (ninguém nasce nas costas dele).</summary>
        Vector3 SpawnPoint(int index, int count, float radiusFrac)
        {
            Vector3 c = center.position;
            var player = WrathPlayer.Instance;
            Vector3 toPlayer = player != null ? player.transform.position - c : Vector3.back;
            toPlayer.y = 0f;
            float baseAngle = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg + 180f;
            float spread = 140f;
            float a = baseAngle + (count > 1 ? Mathf.Lerp(-spread / 2f, spread / 2f, index / (float)(count - 1)) : 0f) + Random.Range(-8f, 8f);
            Vector3 p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * radiusFrac;
            p.y = c.y + 0.05f;
            return p;
        }

        Quaternion FaceCenter(Vector3 pos)
        {
            Vector3 d = center.position - pos; d.y = 0f;
            return d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity;
        }

        // ------------------------------------------------------------- o Anjo observa
        void BeginWatch()
        {
            if (boss == null) return;
            angelVisual = boss.GetComponent<AngelVisual>();
            if (angelVisual == null) angelVisual = boss.GetComponentInChildren<AngelVisual>();
            var h = boss.GetComponent<EnemyHealth>();
            if (h != null) h.Invulnerable = true;   // atirar nele lá em cima não conta
            boss.transform.position = center.position + Vector3.up * 35f;
            if (angelVisual != null)
            {
                angelVisual.SetShield(true);
                angelVisual.SetPose(AngelVisual.Pose.Idle, 6f);
            }
            for (int i = 0; i < 3; i++) seals.Add(MakeSeal());
            watching = true;
            StartCoroutine(Descend());
        }

        IEnumerator Descend()
        {
            Vector3 from = boss.transform.position, to = center.position + Vector3.up * watchHeight;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                if (boss == null) yield break;
                float k = 1f - Mathf.Pow(1f - t / 2.5f, 3f);
                boss.transform.position = Vector3.Lerp(from, to, k);
                yield return null;
            }
        }

        Transform MakeSeal()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Seal";
            go.transform.localScale = Vector3.one * 0.9f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.EyeGlow);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", GoblinRig.Gold * 4f);
            r.SetPropertyBlock(mpb);
            AngelFX.PointLight(go.transform, Vector3.zero, GoblinRig.Gold, 6f, 2.5f);
            return go.transform;
        }

        void BreakSeal()
        {
            if (seals.Count == 0) return;
            var s = seals[seals.Count - 1];
            seals.RemoveAt(seals.Count - 1);
            if (s != null)
            {
                AngelFX.Flash(s.position, 4f, GoblinRig.Gold, 0.5f, 16f);
                AngelFX.Burst(s.position, Vector3.up, 40, GoblinRig.Gold, 4f, 14f, 1f);
                Sfx.Play("boss/angel_judgement_shatter", s.position, 1f, 1.2f, 90f, spatial: 0.5f, maxInstances: 2, priority: 20);
                Destroy(s.gameObject);
            }
            if (angelVisual != null) angelVisual.Flash(0.3f);
            GameEvents.RaiseStyle("SEAL BROKEN", 150);
        }

        void LateUpdate()
        {
            // o guia lembra que o sangue cura quando a vida está baixa (no máximo uma vez por minuto)
            var p = WrathPlayer.Instance;
            if (p != null && !p.Health.IsDead && p.Health.Health < p.Health.maxHealth * 0.35f)
                VoiceLines.Say("guide_heal", false, 60f);

            if (!watching || boss == null) return;
            var player = WrathPlayer.Instance;
            Vector3 c = boss.transform.position;
            if (player != null)
            {
                Vector3 d = player.transform.position - c; d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                    boss.transform.rotation = Quaternion.RotateTowards(boss.transform.rotation, Quaternion.LookRotation(d), 60f * Time.deltaTime);
            }
            spin += Time.deltaTime * 50f;
            for (int i = 0; i < seals.Count; i++)
            {
                if (seals[i] == null) continue;
                float a = spin + i * 120f;
                seals[i].position = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 3.2f + Vector3.up * (0.4f + Mathf.Sin((spin + i * 90f) * 0.05f) * 0.3f);
            }
        }

        IEnumerator EndWatch()
        {
            watching = false;
            AngelSpeaks("tongue_judgement");
            if (angelVisual != null) { angelVisual.SetShield(false); angelVisual.Flash(0.5f); }
            if (boss != null) AngelFX.Flash(boss.transform.position, 6f, GoblinRig.Gold, 0.6f, 20f);
            yield return new WaitForSeconds(1.2f);
            // volta para cima: o boss.Begin() começa a descida dele a 35 m do centro
            if (boss == null) yield break;
            Vector3 from = boss.transform.position, to = center.position + Vector3.up * 35f;
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                boss.transform.position = Vector3.Lerp(from, to, t * t);
                yield return null;
            }
            boss.transform.position = to;
        }

        /// <summary>Espera quem estiver falando terminar (no máximo 8 s).</summary>
        static IEnumerator AfterVoice()
        {
            float until = Time.time + 8f;
            while (VoiceLines.Busy && Time.time < until) yield return null;
        }

        /// <summary>O guia fala sem cortar ninguém; a onda continua enquanto ele fala.</summary>
        static IEnumerator GuideSays(string key)
        {
            yield return AfterVoice();
            VoiceLines.Say(key);
        }

        void AngelSpeaks(string key)
        {
            if (boss == null) return;
            if (VoiceLines.SayTongue(key, boss.bossName, Glossolalia.Line()) <= 0f)
                GameEvents.RaiseSubtitle(boss.bossName, Glossolalia.Line(), 3f);
        }

        void OnDestroy()
        {
            foreach (var s in seals) if (s != null) Destroy(s.gameObject);
        }
    }
}
