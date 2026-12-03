using System;
using UnityEngine;

namespace Wrath.Quake
{
    /// <summary>
    /// Toca as animações por vértice de um .mdl importado (armas, monstros, gibs do LibreQuake).
    /// O Quake roda as animações a 10 fps; com "interpolate" ligado fica suave, desligado fica retrô.
    /// Ex.: mdlAnimator.Play("shot");   // anima o tiro da escopeta v_shot.mdl
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class MdlAnimator : MonoBehaviour
    {
        public MdlAnimationSet animationSet;
        public string defaultClip = "";
        public float framesPerSecond = 10f;
        public bool interpolate = true;
        public bool playDefaultOnStart = true;
        [Tooltip("Frame mostrado quando nada está tocando. Nas armas do Quake o frame 0 é o repouso e 1..N é o tiro.")]
        public int idleFrame = 0;
        [Tooltip("Ao fim de uma animação sem loop, volta para o idleFrame (senão fica no último frame).")]
        public bool returnToIdle = true;

        public string CurrentClip => current.name;
        public bool IsPlaying => playing;

        Mesh mesh;
        Vector3[] verts;
        Vector3[] norms;
        MdlAnimationSet.Clip current;
        float time;
        bool loop;
        bool playing;
        float fps;
        Action onComplete;
        int lastA = -1, lastB = -1;
        float lastT = -1f;

        void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null || animationSet == null) return;
            // cópia própria da malha para poder deformar sem mexer no asset
            mesh = Instantiate(mf.sharedMesh);
            mesh.name = mf.sharedMesh.name + "_Anim";
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            verts = new Vector3[animationSet.vertexCount];
            norms = new Vector3[animationSet.vertexCount];
            mesh.bounds = animationSet.bounds;
        }

        void Start()
        {
            if (playDefaultOnStart && !string.IsNullOrEmpty(defaultClip)) Play(defaultClip, true);
            else if (animationSet != null) ApplyFrame(idleFrame, idleFrame, 0f);
        }

        /// <summary>Toca uma clip pelo nome. Retorna false se não existir.</summary>
        public bool Play(string clipName, bool looping = false, float overrideFps = -1f, Action completed = null)
        {
            if (animationSet == null || !animationSet.TryGetClip(clipName, out var clip)) return false;
            Begin(clip, looping, overrideFps, completed);
            return true;
        }

        /// <summary>Toca uma faixa de frames (índices globais). length &lt;= 0 = até o último frame.</summary>
        public bool PlayFrames(int start, int length, bool looping = false, float overrideFps = -1f, Action completed = null)
        {
            if (animationSet == null || animationSet.frameCount <= 0) return false;
            start = Mathf.Clamp(start, 0, animationSet.frameCount - 1);
            if (length <= 0 || start + length > animationSet.frameCount) length = animationSet.frameCount - start;
            Begin(new MdlAnimationSet.Clip { name = "frames " + start + "-" + (start + length - 1), start = start, length = length }, looping, overrideFps, completed);
            return true;
        }

        void Begin(MdlAnimationSet.Clip clip, bool looping, float overrideFps, Action completed)
        {
            current = clip;
            loop = looping;
            time = 0f;
            playing = true;
            fps = overrideFps > 0f ? overrideFps : framesPerSecond;
            onComplete = completed;
        }

        public void Stop() => playing = false;

        /// <summary>Para a animação e volta para a clip padrão (se houver) ou para o frame de repouso.</summary>
        public void StopAndIdle()
        {
            playing = false;
            onComplete = null;
            if (!string.IsNullOrEmpty(defaultClip) && Play(defaultClip, true)) return;
            ApplyFrame(idleFrame, idleFrame, 0f);
        }

        /// <summary>Mostra um frame específico (índice global).</summary>
        public void SetFrame(int frame)
        {
            playing = false;
            ApplyFrame(frame, frame, 0f);
        }

        void LateUpdate()
        {
            if (!playing || animationSet == null || mesh == null || current.length <= 0) return;
            time += Time.deltaTime * fps;
            float f = time;
            if (f >= current.length - (loop ? 0f : 1f))
            {
                if (loop) { time %= current.length; f = time; }
                else
                {
                    int last = current.start + current.length - 1;
                    playing = false;
                    var cb = onComplete; onComplete = null;
                    bool toDefault = !string.IsNullOrEmpty(defaultClip) && current.name != defaultClip && Play(defaultClip, true);
                    if (!toDefault)
                    {
                        int rest = returnToIdle ? idleFrame : last;
                        ApplyFrame(rest, rest, 0f);
                    }
                    cb?.Invoke();
                    return;
                }
            }
            int a = Mathf.FloorToInt(f);
            int b = loop ? (a + 1) % current.length : Mathf.Min(a + 1, current.length - 1);
            float t = interpolate ? f - a : 0f;
            ApplyFrame(current.start + a, current.start + b, t);
        }

        void ApplyFrame(int frameA, int frameB, float t)
        {
            if (mesh == null || animationSet == null) return;
            int n = animationSet.vertexCount;
            frameA = Mathf.Clamp(frameA, 0, animationSet.frameCount - 1);
            frameB = Mathf.Clamp(frameB, 0, animationSet.frameCount - 1);
            if (frameA == lastA && frameB == lastB && Mathf.Abs(t - lastT) < 0.001f) return;
            lastA = frameA; lastB = frameB; lastT = t;

            var pos = animationSet.positions;
            var nor = animationSet.normals;
            int oa = frameA * n, ob = frameB * n;
            bool hasNormals = nor != null && nor.Length == pos.Length;
            for (int i = 0; i < n; i++)
            {
                verts[i] = Vector3.LerpUnclamped(pos[oa + i], pos[ob + i], t);
                if (hasNormals) norms[i] = Vector3.LerpUnclamped(nor[oa + i], nor[ob + i], t);
            }
            mesh.vertices = verts;
            if (hasNormals) mesh.normals = norms;
        }
    }
}
