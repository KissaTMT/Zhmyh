using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using NUnit.Framework;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Tests
{
    public sealed class ArtConnectionTubeTests
    {
        private const float TOLERANCE = 0.00001f;
        private const int SIDES = 4;

        [Test]
        public void StraightTubeMatchesHandFrame()
        {
            ArtConnectionChain chain = Chain(
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 1f));
            chain.Radii[0] = 1f;
            chain.Radii[1] = 1f;
            Mesh mesh = Build(chain);
            Vector3[] vertices = mesh.vertices;

            try
            {
                Assert.AreEqual(SIDES * 2 + 2, vertices.Length);
                AssertClose(new Vector3(-1f, 0f, 0f), vertices[0]);
                AssertClose(new Vector3(0f, -1f, 0f), vertices[1]);
                AssertClose(new Vector3(1f, 0f, 0f), vertices[2]);
                AssertClose(new Vector3(0f, 1f, 0f), vertices[3]);
                AssertClose(new Vector3(-1f, 0f, 1f), vertices[SIDES]);
                AssertClose(Vector3.zero, vertices[SIDES * 2]);
                AssertClose(new Vector3(0f, 0f, 1f), vertices[SIDES * 2 + 1]);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ShortMiddleSegmentDropsThatSpanAndCapsTheRuns()
        {
            ArtConnectionChain chain = Chain(
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 1f),
                new Vector3(0f, 0f, 1.00005f),
                new Vector3(0f, 0f, 2f));
            Mesh mesh = Build(chain);
            Vector3[] vertices = mesh.vertices;

            try
            {
                int liveSegments = 2;
                int expected = liveSegments * (SIDES * 2 + 2);
                Assert.AreEqual(expected, vertices.Length);
                AssertClose(Vector3.zero, vertices[SIDES * 2]);
                AssertClose(new Vector3(0f, 0f, 1f), vertices[SIDES * 2 + 1]);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void LayoutMatchesBuilderIncludingGapAndTurn()
        {
            ArtConnectionChain straight = Chain(
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f));
            ArtConnectionChain gap = Chain(
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, 1.00002f, 0f),
                new Vector3(0f, 2f, 0.5f));
            ArtConnectionChain turn = Chain(
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 1f),
                new Vector3(1f, 0.25f, 1f));

            try
            {
                AssertSame(straight, 8);
                AssertSame(gap, 6);
                AssertSame(turn, 5);
            }
            finally
            {
                // chains hold no Unity objects
            }
        }

        private static void AssertSame(ArtConnectionChain chain, int sides)
        {
            Mesh mesh = Build(chain, sides);
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> triangles = new List<int>();
            ArtConnectionTubeLayout.Collect(chain, sides, vertices, normals, triangles);

            try
            {
                Vector3[] built = mesh.vertices;
                Vector3[] builtNormals = mesh.normals;
                int[] builtTriangles = mesh.triangles;
                Assert.AreEqual(built.Length, vertices.Count);
                Assert.AreEqual(builtNormals.Length, normals.Count);
                Assert.AreEqual(builtTriangles.Length, triangles.Count);

                for (int i = 0; i < built.Length; i++)
                {
                    AssertClose(built[i], vertices[i]);
                    AssertClose(builtNormals[i], normals[i]);
                }

                for (int i = 0; i < builtTriangles.Length; i++)
                    Assert.AreEqual(builtTriangles[i], triangles[i]);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        private static ArtConnectionChain Chain(params Vector3[] positions)
        {
            ArtConnectionChain chain = new ArtConnectionChain();
            chain.Resize(positions.Length);

            for (int i = 0; i < positions.Length; i++)
            {
                chain.Positions[i] = positions[i];
                chain.Rotations[i] = Quaternion.identity;
                chain.Radii[i] = 0.1f;
            }

            for (int i = 0; i < positions.Length - 1; i++)
                chain.SegmentPalette[i] = new Vector2(0.25f, 0.75f);

            return chain;
        }

        private static Mesh Build(ArtConnectionChain chain)
        {
            return Build(chain, SIDES);
        }

        private static Mesh Build(ArtConnectionChain chain, int sides)
        {
            Mesh mesh = new Mesh();
            ArtConnectionMeshBuilder builder = new ArtConnectionMeshBuilder();
            builder.Build(chain, sides, mesh);
            return mesh;
        }

        private static void AssertClose(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, TOLERANCE);
            Assert.AreEqual(expected.y, actual.y, TOLERANCE);
            Assert.AreEqual(expected.z, actual.z, TOLERANCE);
        }
    }
}
