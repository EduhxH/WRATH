using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Junta muitas peças pequenas (tufos, samambaias, pedras, troncos) numa malha só: um draw call por trecho do vale.
    /// Posição, normal, cor de vértice e uv0, sempre nessa ordem. Passou de 65 mil vértices → índice de 32 bits.
    /// </summary>
    public sealed class MeshBatch
    {
        public readonly List<Vector3> Positions = new List<Vector3>(1024);
        public readonly List<Vector3> Normals = new List<Vector3>(1024);
        public readonly List<Color> Colors = new List<Color>(1024);
        public readonly List<Vector2> Uvs = new List<Vector2>(1024);
        public readonly List<int> Triangles = new List<int>(2048);

        public int Count => Positions.Count;
        public bool IsEmpty => Triangles.Count == 0;

        public int Vertex(Vector3 position, Vector3 normal, Color color, Vector2 uv)
        {
            Positions.Add(position);
            Normals.Add(normal);
            Colors.Add(color);
            Uvs.Add(uv);
            return Positions.Count - 1;
        }

        /// <summary>Triângulo em sentido horário visto da frente (convenção do Unity).</summary>
        public void Tri(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>Quadrilátero a-b-c-d em sentido horário visto da frente.</summary>
        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (Positions.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(Positions);
            m.SetNormals(Normals);
            m.SetColors(Colors);
            m.SetUVs(0, Uvs);
            m.SetTriangles(Triangles, 0, true);
            return m;
        }
    }
}
