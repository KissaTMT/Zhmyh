using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Tests
{
    public sealed class ArtFormsBlendTests
    {
        private const float TOLERANCE = 0.00001f;
        private const float YAW_STEP = 5f;
        private const float PITCH_STEP = 15f;
        private const float YAW_TURN = 360f;
        private const float PITCH_MIN = -90f;
        private const float PITCH_MAX = 90f;
        private const string FORMS_FOLDER = "Assets/_root/ArtMesh/Runtime/Models/Zhmyh/Forms";

        [Test]
        public void ExactViewKeepsScaleOffsetAndWeight()
        {
            ArtFormsAsset asset = CreateAsset();

            try
            {
                ArtFormsView front = View("front", 0f, 0f, new Vector3(2f, 3f, 4f), new Vector3(0.25f, -0.5f, 0.125f));
                ArtFormsView side = View("side", 90f, 0f, new Vector3(8f, 1f, 1f), new Vector3(1f, 0f, 0f));
                asset.Views.Add(front);
                asset.Views.Add(side);
                ArtFormsState state = Blend(asset, 0f, 0f);
                Assert.AreEqual(1, state.KeyCount);
                Assert.AreEqual(0, state.KeyIndex[0]);
                Assert.AreEqual(1f, state.KeyWeight[0], TOLERANCE);
                AssertClose(front.Scale, state.Scale);
                AssertClose(front.Offset, state.Offset);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void HalfwayYawSplitsTwoNeighbours()
        {
            ArtFormsAsset asset = CreateAsset();

            try
            {
                ArtFormsView front = View("front", 0f, 0f, new Vector3(2f, 0f, 0f), new Vector3(0f, 2f, 0f));
                ArtFormsView side = View("side", 90f, 0f, new Vector3(0f, 4f, 0f), new Vector3(0f, 0f, 4f));
                asset.Views.Add(front);
                asset.Views.Add(side);
                ArtFormsState state = Blend(asset, 45f, 0f);
                Assert.AreEqual(2, state.KeyCount);
                Assert.AreEqual(0.5f, state.KeyWeight[0], TOLERANCE);
                Assert.AreEqual(0.5f, state.KeyWeight[1], TOLERANCE);
                AssertClose(new Vector3(1f, 2f, 0f), state.Scale);
                AssertClose(new Vector3(0f, 1f, 2f), state.Offset);
                Assert.AreEqual(1f, WeightSum(state), TOLERANCE);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void HalfwayPitchSplitsTwoLayers()
        {
            ArtFormsAsset asset = CreateAsset();

            try
            {
                ArtFormsView low = View("low", 0f, -30f, new Vector3(2f, 0f, 0f), Vector3.zero);
                ArtFormsView high = View("high", 0f, 30f, new Vector3(0f, 6f, 0f), new Vector3(0f, 0f, 2f));
                asset.Views.Add(low);
                asset.Views.Add(high);
                ArtFormsState state = Blend(asset, 0f, 0f);
                Assert.AreEqual(2, state.KeyCount);
                Assert.AreEqual(0.5f, state.KeyWeight[0], TOLERANCE);
                Assert.AreEqual(0.5f, state.KeyWeight[1], TOLERANCE);
                AssertClose(new Vector3(1f, 3f, 0f), state.Scale);
                AssertClose(new Vector3(0f, 0f, 1f), state.Offset);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void SyntheticGridKeepsUnitWeightSum()
        {
            ArtFormsAsset asset = CreateAsset();

            try
            {
                float[] pitches = { -45f, 0f, 45f };

                for (int pitchIndex = 0; pitchIndex < pitches.Length; pitchIndex++)
                {
                    for (int step = 0; step < 8; step++)
                    {
                        float yaw = step * 45f;
                        Vector3 scale = new Vector3(1f + step, 1f + pitchIndex, 1f);
                        asset.Views.Add(View("v", yaw, pitches[pitchIndex], scale, new Vector3(step, pitchIndex, 0f)));
                    }
                }

                for (float yaw = 0f; yaw < YAW_TURN; yaw += YAW_STEP)
                {
                    for (float pitch = PITCH_MIN; pitch <= PITCH_MAX; pitch += PITCH_STEP)
                    {
                        ArtFormsState state = Blend(asset, yaw, pitch);
                        Assert.LessOrEqual(state.KeyCount, ArtFormsState.MAX_KEYS);
                        Assert.AreEqual(1f, WeightSum(state), TOLERANCE);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void ZhmyhFormsKeepUnitWeightSum()
        {
            string[] guids = AssetDatabase.FindAssets("t:ArtFormsAsset", new[] { FORMS_FOLDER });
            Assert.Greater(guids.Length, 0);
            ArtFormsViewBlender blender = new ArtFormsViewBlender();

            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[guidIndex]);
                ArtFormsAsset asset = AssetDatabase.LoadAssetAtPath<ArtFormsAsset>(path);

                if (asset == null || asset.Views == null || asset.Views.Count == 0)
                    continue;

                for (float yaw = 0f; yaw < YAW_TURN; yaw += YAW_STEP)
                {
                    for (float pitch = PITCH_MIN; pitch <= PITCH_MAX; pitch += PITCH_STEP)
                    {
                        ArtFormsState state = new ArtFormsState();
                        state.Resize(0);
                        blender.Blend(asset, ArtFormsViewDirection.FromAngles(yaw, pitch), state);
                        Assert.LessOrEqual(state.KeyCount, ArtFormsState.MAX_KEYS);

                        if (state.KeyCount == 0)
                            continue;

                        Assert.AreEqual(1f, WeightSum(state), TOLERANCE, path);
                    }
                }
            }
        }

        private static ArtFormsAsset CreateAsset()
        {
            ArtFormsAsset asset = ScriptableObject.CreateInstance<ArtFormsAsset>();
            asset.Views = new List<ArtFormsView>();
            return asset;
        }

        private static ArtFormsView View(string name, float yaw, float pitch, Vector3 scale, Vector3 offset)
        {
            ArtFormsView view = new ArtFormsView();
            view.Name = name;
            view.Yaw = yaw;
            view.Pitch = pitch;
            view.Scale = scale;
            view.Offset = offset;
            return view;
        }

        private static ArtFormsState Blend(ArtFormsAsset asset, float yaw, float pitch)
        {
            ArtFormsState state = new ArtFormsState();
            state.Resize(0);
            ArtFormsViewBlender blender = new ArtFormsViewBlender();
            blender.Blend(asset, ArtFormsViewDirection.FromAngles(yaw, pitch), state);
            return state;
        }

        private static float WeightSum(ArtFormsState state)
        {
            float sum = 0f;

            for (int i = 0; i < state.KeyCount; i++)
                sum += state.KeyWeight[i];

            return sum;
        }

        private static void AssertClose(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, TOLERANCE);
            Assert.AreEqual(expected.y, actual.y, TOLERANCE);
            Assert.AreEqual(expected.z, actual.z, TOLERANCE);
        }
    }
}
