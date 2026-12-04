using UnityEngine;
using UnityEngine.Rendering;
using Wrath.Core;

namespace Wrath.Act3
{
    /// <summary>
    /// Partículas do Ato 3, todas por código e em pool global: poeira clara (aviso, surgimento, desmoronamento),
    /// estilhaços de mármore (malha, quicam no chão), linhas de velocidade e os detritos e luzes que flutuam
    /// na zona Up is Down.
    /// </summary>
    public class ChaseFx : MonoBehaviour
    {
        static ChaseFx instance;
        static Mesh shardMesh;

        ParticleSystem dustPS, shardPS;
        Transform floorPlane;
        ParticleSystem speedLines;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            shardMesh = null;
        }

        static ChaseFx I
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("[ChaseFx]");
                instance = go.AddComponent<ChaseFx>();
                instance.Build();
                return instance;
            }
        }

        static readonly ParticleSystem.EmitParams Ep = new ParticleSystem.EmitParams();

        public static Mesh ShardMesh
        {
            get
            {
                if (shardMesh != null) return shardMesh;
                var b = new MeshBuilder();
                b.Box(TempleKit.Mat(TempleKit.Shard), Vector3.zero, new Vector3(1f, 0.7f, 0.85f), 0f);
                shardMesh = b.Build("Act3_ShardMesh");
                return shardMesh;
            }
        }

        void Build()
        {
            floorPlane = new GameObject("FloorPlane").transform;
            floorPlane.SetParent(transform, false);

            dustPS = NewSystem("Dust", transform, TempleKit.Mat(TempleKit.Dust), 1500);
            var col = dustPS.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sol = dustPS.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var lv = dustPS.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 2.6f;
            lv.limit = 50f;
            var rot = dustPS.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            shardPS = NewSystem("Shards", transform, TempleKit.Mat(TempleKit.Shard), 900);
            var main = shardPS.main;
            main.gravityModifier = 2.2f;
            main.startRotation3D = true;
            var sr = shardPS.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Mesh;
            sr.mesh = ShardMesh;
            var srot = shardPS.rotationOverLifetime;
            srot.enabled = true;
            srot.separateAxes = true;
            srot.x = new ParticleSystem.MinMaxCurve(-9f, 9f);
            srot.y = new ParticleSystem.MinMaxCurve(-9f, 9f);
            srot.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            var ssol = shardPS.sizeOverLifetime;
            ssol.enabled = true;
            ssol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            var c = shardPS.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.Planes;
            c.AddPlane(floorPlane);
            c.bounce = 0.35f;
            c.dampen = 0.45f;
            c.lifetimeLoss = 0f;
            c.radiusScale = 0.5f;
        }

        static ParticleSystem NewSystem(string name, Transform parent, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Poeira (clara: aviso, surgimento, desmoronamento). dir = de onde sai (normal da superfície).</summary>
        public static void Dust(Vector3 pos, Vector3 dir, int count, Color color, float speed = 2f, float spread = 0.6f, float size = 0.5f)
        {
            if (count <= 0) return;
            var ps = I.dustPS;
            var ep = Ep;
            Vector3 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                ep.position = pos + Random.insideUnitSphere * 0.25f;
                ep.velocity = (d + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.5f, 1.2f);
                ep.startSize = size * Random.Range(0.6f, 1.3f);
                ep.startLifetime = Random.Range(0.7f, 1.4f);
                ep.startColor = color;
                ep.rotation = Random.Range(0f, 360f);
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Estilhaços de mármore (pedaços de malha que giram e quicam no chão).</summary>
        public static void Shards(Vector3 pos, Vector3 dir, int count, float speed, Color color, float size = 0.15f, Vector3 extents = default)
        {
            if (count <= 0) return;
            var ps = I.shardPS;
            var ep = Ep;
            Vector3 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 off = new Vector3(Random.Range(-1f, 1f) * extents.x, Random.Range(-1f, 1f) * extents.y, Random.Range(-1f, 1f) * extents.z);
                ep.position = pos + off + Random.insideUnitSphere * 0.1f;
                ep.velocity = (d + Random.insideUnitSphere * 0.75f).normalized * speed * Random.Range(0.4f, 1.2f);
                float s = size * Random.Range(0.5f, 1.6f);
                ep.startSize3D = new Vector3(s, s * Random.Range(0.6f, 1.2f), s * Random.Range(0.7f, 1.3f));
                ep.startLifetime = Random.Range(1.2f, 2.2f);
                float k = Random.Range(0.75f, 1.05f);
                ep.startColor = new Color(color.r * k, color.g * k, color.b * k, 1f);
                ep.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Linhas de velocidade subindo em volta do jogador (queda pelo túnel). rate 0 desliga.</summary>
        public static void SpeedLines(Transform body, float rate)
        {
            var fx = I;
            if (fx.speedLines == null)
            {
                if (body == null || rate <= 0f) return;
                fx.speedLines = BuildSpeedLines(body);
            }
            var em = fx.speedLines.emission;
            em.rateOverTime = Mathf.Max(0f, rate);
            if (rate > 0f && !fx.speedLines.isPlaying) fx.speedLines.Play();
        }

        static ParticleSystem BuildSpeedLines(Transform body)
        {
            var go = new GameObject("SpeedLines");
            go.transform.SetParent(body, false);
            go.transform.localPosition = new Vector3(0f, -14f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // forma de círculo deitada (plano XZ)
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(70f, 95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.85f, 1f, 0.4f), new Color(1f, 1f, 1f, 0.7f));
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            // cone de ângulo 0: nasce num anel e voa ao longo de +Z local (com a rotação -90 em X, para cima)
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 3.2f;
            shape.radiusThickness = 0.45f;
            shape.arc = 360f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WrathMaterials.Get(WrathMaterials.Tracer);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>
        /// Up is Down: pedaços de mármore e luzes douradas que sobem devagar dentro do módulo (espaço local, em loop, pré-aquecido).
        /// Usado pelo TempleKit dentro do template (inativo): começa a tocar quando o módulo é ativado.
        /// </summary>
        public static ParticleSystem CreateFloaters(Transform parent, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject("Floaters");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            var debris = go.AddComponent<ParticleSystem>();
            debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = debris.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.duration = 4f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.26f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.68f, 0.7f), new Color(0.9f, 0.89f, 0.87f));
            var em = debris.emission;
            em.rateOverTime = 6f;
            var shape = debris.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            Rise(debris, 0.2f, 0.7f, 0.1f);
            var rot = debris.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            rot.y = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var sol = debris.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            var dr = go.GetComponent<ParticleSystemRenderer>();
            dr.sharedMaterial = TempleKit.Mat(TempleKit.Shard);
            dr.renderMode = ParticleSystemRenderMode.Mesh;
            dr.mesh = ShardMesh;
            dr.shadowCastingMode = ShadowCastingMode.Off;
            dr.receiveShadows = false;

            // luzes douradas subindo (a gravidade falhando perto do templo)
            var mgo = new GameObject("RisingEmbers");
            mgo.transform.SetParent(go.transform, false);
            var embers = mgo.AddComponent<ParticleSystem>();
            embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var mm = embers.main;
            mm.playOnAwake = true;
            mm.loop = true;
            mm.prewarm = true;
            mm.duration = 4f;
            mm.maxParticles = 160;
            mm.simulationSpace = ParticleSystemSimulationSpace.Local;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.7f, 1.5f, 1.1f, 1f), new Color(1.2f, 1.1f, 0.85f, 1f));
            var mem = embers.emission;
            mem.rateOverTime = 16f;
            var ms = embers.shape;
            ms.enabled = true;
            ms.shapeType = ParticleSystemShapeType.Box;
            ms.scale = new Vector3(size.x, 0.2f, size.z);
            ms.position = new Vector3(0f, -size.y * 0.5f, 0f);
            Rise(embers, 0.6f, 1.8f, 0.15f);
            var noise = embers.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.5f;
            var mcol = embers.colorOverLifetime;
            mcol.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            mcol.color = new ParticleSystem.MinMaxGradient(g);
            var mr = mgo.GetComponent<ParticleSystemRenderer>();
            mr.sharedMaterial = WrathMaterials.Get(WrathMaterials.HolyFire);
            mr.renderMode = ParticleSystemRenderMode.Billboard;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return debris;
        }

        /// <summary>Velocidade para cima (espaço local) com um pouco de deriva lateral. Os três eixos no mesmo modo.</summary>
        static void Rise(ParticleSystem ps, float upMin, float upMax, float drift)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            vel.y = new ParticleSystem.MinMaxCurve(upMin, upMax);
            vel.z = new ParticleSystem.MinMaxCurve(-drift, drift);
        }
    }
}
