using System;
using UnityEngine;

namespace Wrath.Quake
{
    /// <summary>
    /// Animação por vértices de um modelo .mdl (Quake 1). Gerado pelo importador (QuakeMdlImporter).
    /// Guarda as posições/normais de todos os frames e as "clips" agrupadas pelo nome dos frames
    /// (ex.: shot1..shot6 => clip "shot").
    /// </summary>
    public class MdlAnimationSet : ScriptableObject
    {
        [Serializable]
        public struct Clip
        {
            public string name;
            public int start;
            public int length;
        }

        public int vertexCount;
        public int frameCount;
        public string[] frameNames = Array.Empty<string>();
        public Clip[] clips = Array.Empty<Clip>();
        [HideInInspector] public Vector3[] positions = Array.Empty<Vector3>();  // frameCount * vertexCount
        [HideInInspector] public Vector3[] normals = Array.Empty<Vector3>();
        public Bounds bounds;

        public bool TryGetClip(string clipName, out Clip clip)
        {
            foreach (var c in clips)
            {
                if (string.Equals(c.name, clipName, StringComparison.OrdinalIgnoreCase)) { clip = c; return true; }
            }
            clip = default;
            return false;
        }
    }
}
