using UnityEngine;
using Wrath.Core;

namespace Wrath.Gore
{
    /// <summary>Pedaço de carne/osso com física. Reaproveitado pelo GoreSystem (pool).</summary>
    public class Gib : MonoBehaviour
    {
        public float lifetime = 12f;

        Rigidbody body;
        Collider col;
        TrailRenderer trail;
        float dieAt;
        int splatsLeft;
        float baseScale;
        float lastSplat;
        float lastBounceSound;

        /// <param name="extraMesh">Malha opcional (ex.: gib do LibreQuake) no lugar das primitivas, com o material dela.</param>
        public static Gib Create(Transform parent, Mesh cube, Mesh sphere, Mesh capsule, int index, Mesh extraMesh = null, Material extraMaterial = null)
        {
            var go = new GameObject("Gib");
            go.transform.SetParent(parent, false);
            go.layer = 2; // Ignore Raycast: não bloqueia tiros nem mira

            // variação: 60% carne (cubo), 25% órgão (esfera), 15% osso (cápsula)
            int kind = index % 20;
            Mesh mesh; string mat;
            if (extraMesh != null) { mesh = extraMesh; mat = WrathMaterials.Gib; }
            else if (kind < 12) { mesh = cube; mat = WrathMaterials.Gib; }
            else if (kind < 17) { mesh = sphere; mat = WrathMaterials.Gib; }
            else { mesh = capsule; mat = WrathMaterials.Bone; }

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = extraMesh != null && extraMaterial != null ? extraMaterial : WrathMaterials.Get(mat);

            var gib = go.AddComponent<Gib>();
            if (extraMesh != null)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.center = extraMesh.bounds.center;
                sc.radius = Mathf.Max(0.05f, extraMesh.bounds.extents.magnitude * 0.6f);
                gib.col = sc;
            }
            else if (mesh == cube) gib.col = go.AddComponent<BoxCollider>();
            else if (mesh == sphere) gib.col = go.AddComponent<SphereCollider>();
            else gib.col = go.AddComponent<CapsuleCollider>();

            gib.body = go.AddComponent<Rigidbody>();
            gib.body.mass = 0.3f;
            gib.body.linearDamping = 0.2f;
            gib.body.angularDamping = 0.5f;
            gib.body.interpolation = RigidbodyInterpolation.Interpolate;
            gib.body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            gib.trail = go.AddComponent<TrailRenderer>();
            gib.trail.sharedMaterial = WrathMaterials.Get(WrathMaterials.Gib);
            gib.trail.time = 0.25f;
            gib.trail.startWidth = 0.12f;
            gib.trail.endWidth = 0f;
            gib.trail.minVertexDistance = 0.1f;
            gib.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            go.SetActive(false);
            return gib;
        }

        public void Launch(Vector3 pos, Vector3 velocity, float size)
        {
            gameObject.SetActive(false);
            transform.position = pos;
            transform.rotation = Random.rotation;
            baseScale = size;
            bool isBone = GetComponent<CapsuleCollider>() != null;
            transform.localScale = isBone ? new Vector3(size * 0.35f, size * 0.9f, size * 0.35f)
                                          : new Vector3(size, size * Random.Range(0.6f, 1.2f), size * Random.Range(0.7f, 1.3f));
            gameObject.SetActive(true);

            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 20f;
            trail.Clear();
            trail.emitting = true;
            trail.startWidth = size * 0.6f;
            dieAt = Time.time + lifetime * Random.Range(0.8f, 1.2f);
            splatsLeft = 2;
            lastSplat = 0f;

            var p = Player.WrathPlayer.Instance;
            if (p != null)
            {
                var cc = p.GetComponent<CharacterController>();
                if (cc != null) Physics.IgnoreCollision(col, cc, true);
            }
        }

        void Update()
        {
            if (trail.emitting && body.linearVelocity.sqrMagnitude < 1f) trail.emitting = false;

            float remaining = dieAt - Time.time;
            if (remaining < 1f)
            {
                transform.localScale *= Mathf.Clamp01(1f - Time.deltaTime * 3f);
                if (remaining <= 0f) gameObject.SetActive(false);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            float hitSpeed = c.relativeVelocity.magnitude;
            if (hitSpeed > 4f && Time.time - lastBounceSound > 0.2f)
            {
                lastBounceSound = Time.time;
                Sfx.Play("gore/gib_bounce", transform.position, Mathf.Clamp01(hitSpeed / 15f), range: 25f, pitchJitter: 0.12f, maxInstances: 3, priority: 220);
            }
            if (splatsLeft <= 0 || Time.time - lastSplat < 0.15f) return;
            if (c.relativeVelocity.sqrMagnitude < 9f) return;
            if (c.contactCount == 0) return;
            var contact = c.GetContact(0);
            if (c.collider.GetComponentInParent<IDamageable>() != null) return;
            splatsLeft--;
            lastSplat = Time.time;
            GoreSystem.Splat(contact.point, contact.normal, Random.Range(0.4f, 1.1f) * Mathf.Max(baseScale * 3f, 0.6f));
        }
    }
}
