using _root.Scripts.ArtMesh.Runtime.ArtDetails;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using NUnit.Framework;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Tests
{
    public sealed class ArtFormsSilhouetteAnchorTests
    {
        private const float TOLERANCE = 0.00001f;
        private const int RAYS = 4;
        private const int RINGS = 1;

        [Test]
        public void SilhouetteUsesOuterRingScaleAndOffset()
        {
            ArtFormsAsset asset = CreateRadialAsset();
            Mesh mesh = asset.Mesh;

            try
            {
                ArtFormsState state = new ArtFormsState();
                state.Resize(asset.VertexCount);
                state.Scale = new Vector3(2f, 3f, 1f);
                state.Offset = new Vector3(0.5f, -0.25f, 0f);
                Vector2[] buffer = new Vector2[SilhouetteCalculator.MAX_POINTS];
                SilhouetteCalculator calculator = new SilhouetteCalculator();
                int count = calculator.Compute(asset, state, buffer, null);
                Assert.AreEqual(RAYS, count);

                for (int ray = 0; ray < RAYS; ray++)
                {
                    float angle = ray * Mathf.PI * 2f / RAYS;
                    float x = Mathf.Cos(angle) * state.Scale.x + state.Offset.x;
                    float y = Mathf.Sin(angle) * state.Scale.y + state.Offset.y;
                    Assert.AreEqual(x, buffer[ray].x, TOLERANCE);
                    Assert.AreEqual(y, buffer[ray].y, TOLERANCE);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void SilhouetteIgnoresEmptyVertexDelta()
        {
            ArtFormsAsset asset = CreateRadialAsset();
            Mesh mesh = asset.Mesh;

            try
            {
                ArtFormsState state = new ArtFormsState();
                state.Resize(asset.VertexCount);
                state.VertexDelta = new Vector3[0];
                state.Scale = new Vector3(2f, 2f, 1f);
                state.Offset = new Vector3(1f, 0f, 0f);
                Vector2[] buffer = new Vector2[SilhouetteCalculator.MAX_POINTS];
                SilhouetteCalculator calculator = new SilhouetteCalculator();
                int count = calculator.Compute(asset, state, buffer, null);
                Assert.AreEqual(RAYS, count);
                Assert.AreEqual(1f + 2f, buffer[0].x, TOLERANCE);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void AnchorMatchesBarycentricVertex()
        {
            ArtFormsAsset asset = CreateRadialAsset();
            Mesh mesh = asset.Mesh;

            try
            {
                ArtFormsState state = new ArtFormsState();
                state.Resize(asset.VertexCount);
                state.Scale = new Vector3(2f, 3f, 1f);
                state.Offset = new Vector3(0.5f, -0.25f, 0.125f);
                ArtDetailBinding binding = new ArtDetailBinding();
                binding.IsBound = true;
                binding.Triangle = 0;
                binding.Barycentric = new Vector3(0f, 1f, 0f);
                binding.VertexCount = asset.VertexCount;
                Vector3 anchor;
                bool resolved = ArtDetailAnchorResolver.TryResolve(asset, state, binding, null, out anchor);
                Assert.IsTrue(resolved);
                Vector3 expected = ArtFormsEvaluator.FinalPos(asset, asset.Geometry, state, 1);
                Assert.AreEqual(expected.x, anchor.x, TOLERANCE);
                Assert.AreEqual(expected.y, anchor.y, TOLERANCE);
                Assert.AreEqual(expected.z, anchor.z, TOLERANCE);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(asset);
            }
        }

        private static ArtFormsAsset CreateRadialAsset()
        {
            int count = 1 + RAYS * RINGS;
            Vector3[] vertices = new Vector3[count];

            for (int ray = 0; ray < RAYS; ray++)
            {
                float angle = ray * Mathf.PI * 2f / RAYS;
                vertices[1 + ray] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            }

            int[] triangles = new int[RAYS * 3];

            for (int ray = 0; ray < RAYS; ray++)
            {
                int next = (ray + 1) % RAYS;
                triangles[ray * 3] = 0;
                triangles[ray * 3 + 1] = 1 + ray;
                triangles[ray * 3 + 2] = 1 + next;
            }

            Mesh mesh = new Mesh();
            mesh.name = "RadialTest";
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            ArtFormsAsset asset = ScriptableObject.CreateInstance<ArtFormsAsset>();
            asset.Mesh = mesh;
            asset.Topology = new ArtFormsTopology();
            asset.Topology.Rays = RAYS;
            asset.Topology.Rings = RINGS;
            return asset;
        }
    }
}
