using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtConnections.Runtime;
using _Project._root.Scripts.ArtMesh.ArtDetails.Runtime;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Project._root.Scripts.ArtMesh.Legacy
{
    /// <summary>
    /// Собирает меши персонажа из ассетов. Поза формы, части и точки соединения — кости.
    /// Вид — угол между forward персонажа и forward камеры. Картинка висит на билборде.
    /// Трубка висит на кости соединения: её масштаб утолщает радиус, как у исходного превью.
    /// </summary>
    public sealed class ArtCharacterAssembler
    {
        private const float FLAT_EPSILON = 0.0001f;
        private const float FACE_YAW = 180f;
        private const int INDEX_16_LIMIT = 65535;
        private const string BAKED_PROPERTY = "_Baked";
        private const string CONNECTION_SHADER = "ArtConnections/Unlit";
        private const string CONNECTION_MESH_SUFFIX = " Mesh";
        private const int DEBUG_SAMPLE_FIRST_FRAME = 12;
        private const int DEBUG_SAMPLE_SECOND_FRAME = 13;
        private const int DEBUG_PROBE_SECOND_FRAME = 2;
        private const int DEBUG_PROBE_THIRD_FRAME = 14;
        private const int DEBUG_SECTIONS_FRAME = 15;
        private const int DEBUG_CLEAN_FRAME = 16;
        private const int DEBUG_SPLIT_FRAME = 17;
        private const int GC_PROBE_CAPACITY = 4096;
        private const int GC_WINDOW_CAPACITY = 256;
        private const int SECTION_CANARY_BYTE_COUNT = 128;
        private const int PROBE_CANARY_BYTE_COUNT = 64;
        private const int BIG_ALLOCATION_BYTES = 512;

        private static readonly int _bakedId = Shader.PropertyToID(BAKED_PROPERTY);

        private readonly List<Bucket> _buckets = new List<Bucket>();
        private readonly ArtFormsViewBlender _formBlender = new ArtFormsViewBlender();
        private readonly ArtDetailPoseBlender _poseBlender = new ArtDetailPoseBlender();
        private readonly ArtConnectionMeshBuilder _connectionBuilder = new ArtConnectionMeshBuilder();
        private readonly ArtConnectionChain _connectionChain = new ArtConnectionChain();
        private readonly List<ConnectionDraw> _connectionDraws = new List<ConnectionDraw>();
        private readonly SilhouetteCalculator _silhouette = new SilhouetteCalculator();
        private readonly Vector2[] _silhouetteBuffer = new Vector2[SilhouetteCalculator.MAX_POINTS];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly ArtDetailMaskBinder _maskBinder = new ArtDetailMaskBinder();
        private readonly ArtDetailMaskSettings _maskSettings = new ArtDetailMaskSettings();
        private readonly Renderer[] _maskTargets = new Renderer[1];
        private readonly Dictionary<int, MeshCopy> _meshCopies = new Dictionary<int, MeshCopy>();

        private ArtFormsState[] _states = new ArtFormsState[0];
        private float[] _yaws = new float[0];
        private float[] _pitches = new float[0];
        private bool[] _ready = new bool[0];
        private Vector3[][] _lattices = new Vector3[0][];

        // #region agent log
        private int _debugFrame;
        private bool _debugSample;
        private long _debugMeshCopyBytes;
        private long _debugMirrorBytes;
        private int _debugFormUvVerts;
        private int _debugPartVerts;
        private ProfilerRecorder _debugGcAlloc;
        private bool _debugGcAllocReady;
        private ProfilerRecorder _debugCleanRecorder;
        private ProfilerRecorder _debugPoseRecorder;
        private ProfilerRecorder _debugPartRecorder;
        private bool _debugPoseReady;
        private bool _debugPartReady;
        private int _debugFlipParts;
        // #endregion

        public void Rebuild(
            Transform facing,
            Transform billboard,
            Camera camera,
            ArtBakedCharacter.Form[] forms,
            ArtBakedCharacter.Detail[] details,
            ArtBakedCharacter.Connection[] connections)
        {
            if (facing == null)
                return;

            Transform root = billboard != null ? billboard : facing;
            // #region agent log
            _debugFrame++;
            _debugSample = _debugFrame == DEBUG_SAMPLE_FIRST_FRAME || _debugFrame == DEBUG_SAMPLE_SECOND_FRAME;
            _debugMeshCopyBytes = 0;
            _debugMirrorBytes = 0;
            _debugFormUvVerts = 0;
            _debugPartVerts = 0;
            // #region agent log
            bool debugProbe = _debugFrame == 1 || _debugFrame == DEBUG_PROBE_SECOND_FRAME || _debugFrame == DEBUG_PROBE_THIRD_FRAME;
            bool debugClean = _debugFrame == DEBUG_CLEAN_FRAME;
            bool debugSplit = _debugFrame == DEBUG_SPLIT_FRAME;
            int debugViewSamples = 0;
            long debugViewBytes = 0;
            int debugBlendLoopSamples = 0;
            long debugBlendLoopBytes = 0;
            _debugFlipParts = 0;
            int debugCleanBlendSamples = 0;
            long debugCleanBlendBytes = 0;
            int debugCleanFormSamples = 0;
            long debugCleanFormBytes = 0;
            int debugCleanDetailSamples = 0;
            long debugCleanDetailBytes = 0;
            int debugCleanUploadSamples = 0;
            long debugCleanUploadBytes = 0;
            int debugCleanCanarySamples = 0;
            long debugCleanCanaryBytes = 0;

            if (debugProbe)
                EnsureDebugGcRecorder();

            long debugProbeStart = debugProbe ? System.GC.GetAllocatedBytesForCurrentThread() : 0;

            if (debugProbe)
                _debugGcAlloc.Start();

            // #endregion
            long debugStamp = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() : 0;
            // #endregion
            // #region agent log
            bool debugSections = _debugFrame == DEBUG_SECTIONS_FRAME;

            if (debugSections)
            {
                EnsureDebugGcRecorder();
                _debugGcAlloc.Start();
            }

            if (debugClean || debugSplit)
                DebugCleanBegin();

            // #endregion
            EnsureStates(forms);
            ClearBuckets();
            Vector3 direction = ViewDirection(facing, camera);

            // #region agent log
            if (debugSplit)
            {
                DebugCleanRead(out debugViewSamples, out debugViewBytes);
                DebugCleanBegin();
            }

            // #endregion

            for (int i = 0; i < _ready.Length; i++)
                _ready[i] = BlendForm(forms, i, direction);

            // #region agent log
            if (debugSplit)
                DebugCleanRead(out debugBlendLoopSamples, out debugBlendLoopBytes);

            // #endregion

            // #region agent log
            if (debugSections)
                DebugSection("blend");

            if (debugSections)
                _debugGcAlloc.Start();

            if (debugClean)
            {
                DebugCleanRead(out debugCleanBlendSamples, out debugCleanBlendBytes);
                DebugCleanBegin();
            }

            // #endregion

            // #region agent log
            long debugBlendBytes = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() - debugStamp : 0;

            if (_debugSample)
                debugStamp = System.GC.GetAllocatedBytesForCurrentThread();

            // #endregion

            for (int i = 0; i < _ready.Length; i++)
            {
                if (_ready[i])
                    AppendForm(root, forms[i], i);
            }

            // #region agent log
            if (debugSections)
                DebugSection("forms");

            if (debugSections)
                _debugGcAlloc.Start();

            if (debugClean)
            {
                DebugCleanRead(out debugCleanFormSamples, out debugCleanFormBytes);
                DebugCleanBegin();
            }

            // #endregion

            // #region agent log
            long debugFormBytes = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() - debugStamp : 0;

            if (_debugSample)
                debugStamp = System.GC.GetAllocatedBytesForCurrentThread();

            // #endregion

            AppendDetails(root, forms, details);
            AppendConnections(facing, connections);

            // #region agent log
            if (debugSections)
                DebugSection("details");

            if (debugSections)
                _debugGcAlloc.Start();

            if (debugClean)
            {
                DebugCleanRead(out debugCleanDetailSamples, out debugCleanDetailBytes);
                DebugCleanBegin();
            }

            // #endregion

            // #region agent log
            long debugDetailBytes = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() - debugStamp : 0;

            if (_debugSample)
                debugStamp = System.GC.GetAllocatedBytesForCurrentThread();

            // #endregion

            Upload(root, forms);

            // #region agent log
            if (debugSections)
                DebugSection("upload");

            if (debugSections)
            {
                _debugGcAlloc.Start();
                byte[] sectionCanary = new byte[SECTION_CANARY_BYTE_COUNT];
                DebugSection("canary", sectionCanary != null);
            }

            if (debugClean)
            {
                DebugCleanRead(out debugCleanUploadSamples, out debugCleanUploadBytes);
                DebugCleanBegin();
                byte[] cleanCanary = new byte[SECTION_CANARY_BYTE_COUNT];
                DebugCleanRead(out debugCleanCanarySamples, out debugCleanCanaryBytes);
                DebugCleanLog(
                    debugCleanBlendSamples,
                    debugCleanBlendBytes,
                    debugCleanFormSamples,
                    debugCleanFormBytes,
                    debugCleanDetailSamples,
                    debugCleanDetailBytes,
                    debugCleanUploadSamples,
                    debugCleanUploadBytes,
                    debugCleanCanarySamples,
                    debugCleanCanaryBytes,
                    cleanCanary != null);
            }

            if (debugSplit)
            {
                int poseSamples;
                long poseBytes;
                int partSamples;
                long partBytes;
                DebugWindowRead(_debugPoseRecorder, _debugPoseReady, out poseSamples, out poseBytes);
                DebugWindowRead(_debugPartRecorder, _debugPartReady, out partSamples, out partBytes);
                DebugSplitLog(
                    debugViewSamples,
                    debugViewBytes,
                    debugBlendLoopSamples,
                    debugBlendLoopBytes,
                    poseSamples,
                    poseBytes,
                    partSamples,
                    partBytes,
                    _debugFlipParts,
                    forms,
                    details);
            }

            // #endregion

            // #region agent log
            // #region agent log
            if (debugProbe)
            {
                long probeManaged = System.GC.GetAllocatedBytesForCurrentThread() - debugProbeStart;
                _debugGcAlloc.Stop();
                long recorderBytes = 0;
                int recorderSamples = _debugGcAlloc.Count;
                int recorded = recorderSamples;

                if (recorded > GC_PROBE_CAPACITY)
                    recorded = GC_PROBE_CAPACITY;

                for (int i = 0; i < recorded; i++)
                    recorderBytes += _debugGcAlloc.GetSample(i).Value;

                long canaryStart = System.GC.GetAllocatedBytesForCurrentThread();
                byte[] canary = new byte[PROBE_CANARY_BYTE_COUNT];
                long canaryBytes = System.GC.GetAllocatedBytesForCurrentThread() - canaryStart;
                AgentProbeLog(_debugFrame, probeManaged, recorderBytes, recorderSamples, canaryBytes, canary != null);
            }

            // #endregion

            if (_debugSample)
            {
                long debugUploadBytes = System.GC.GetAllocatedBytesForCurrentThread() - debugStamp;
                AgentLog(
                    "A-E",
                    "ArtCharacterAssembler.Rebuild",
                    "steady frame allocations",
                    debugBlendBytes,
                    debugFormBytes,
                    debugDetailBytes,
                    debugUploadBytes,
                    _debugMeshCopyBytes,
                    _debugMirrorBytes,
                    _debugFormUvVerts,
                    _debugPartVerts);
            }
            // #endregion
        }

        public void Dispose()
        {
            for (int i = 0; i < _buckets.Count; i++)
            {
                Bucket bucket = _buckets[i];

                if (bucket.Mesh != null)
                    Object.DestroyImmediate(bucket.Mesh);

                if (bucket.Renderer != null)
                    Object.DestroyImmediate(bucket.Renderer.gameObject);
            }

            _buckets.Clear();

            for (int i = 0; i < _connectionDraws.Count; i++)
                DestroyConnectionDraw(_connectionDraws[i]);

            _connectionDraws.Clear();
        }

        private void EnsureStates(ArtBakedCharacter.Form[] forms)
        {
            int count = forms != null ? forms.Length : 0;

            if (_states.Length == count)
                return;

            _states = new ArtFormsState[count];
            _yaws = new float[count];
            _pitches = new float[count];
            _ready = new bool[count];
            _lattices = new Vector3[count][];

            for (int i = 0; i < count; i++)
                _states[i] = new ArtFormsState();
        }

        private bool BlendForm(ArtBakedCharacter.Form[] forms, int index, Vector3 direction)
        {
            if (forms == null || index < 0 || index >= forms.Length)
                return false;

            ArtBakedCharacter.Form form = forms[index];

            if (form == null || form.Asset == null || form.Asset.Mesh == null || form.Material == null)
                return false;

            if (form.Asset.Views == null)
                return false;

            ArtFormsGeometry geometry = form.Asset.Geometry;

            if (geometry == null || geometry.IsValid == false || geometry.Triangles == null || geometry.Triangles.Length == 0)
                return false;

            ArtFormsState state = _states[index];
            state.Resize(form.Asset.VertexCount);
            _formBlender.Blend(form.Asset, direction, state);
            ApplyLattice(form.Asset, state, index);
            ArtFormsViewDirection.ToAngles(direction, out _yaws[index], out _pitches[index]);
            return true;
        }

        // Решётка в состоянии, чтобы меш, маска и привязка совпали с шейдером. Веса — от только что посчитанного Blend.
        private void ApplyLattice(ArtFormsAsset asset, ArtFormsState state, int index)
        {
            if (asset.Views == null || asset.Views.Count == 0)
                return;

            int count = state.VertexDelta.Length;

            if (count == 0 || index < 0 || index >= _lattices.Length)
                return;

            Vector3[] lattice = _lattices[index];

            if (lattice == null || lattice.Length != count)
            {
                lattice = new Vector3[count];
                _lattices[index] = lattice;
            }

            if (_formBlender.WriteEditorLattice(asset, lattice) == false)
                return;

            state.HasVertexDelta = true;

            for (int i = 0; i < count; i++)
                state.VertexDelta[i] += lattice[i];
        }

        private static Vector3 ViewDirection(Transform facing, Camera camera)
        {
            Camera cam = camera != null ? camera : Camera.main;

            if (cam == null)
                return Vector3.forward;

            Vector3 characterForward = facing.forward;
            characterForward.y = 0f;
            Vector3 cameraForward = cam.transform.forward;
            cameraForward.y = 0f;

            if (characterForward.sqrMagnitude <= FLAT_EPSILON || cameraForward.sqrMagnitude <= FLAT_EPSILON)
                return Vector3.forward;

            // У ArtForms yaw 0 — камера перед персонажем. SignedAngle в этом случае даёт 180.
            float yaw = Vector3.SignedAngle(characterForward, cameraForward, Vector3.up) + FACE_YAW;
            return ArtFormsViewDirection.FromAngles(yaw, 0f);
        }

        private void AppendForm(Transform character, ArtBakedCharacter.Form form, int index)
        {
            ArtFormsGeometry geometry = form.Asset.Geometry;
            int[] triangles = geometry.Triangles;
            Bucket bucket = BucketFor(character, form.Material, true, -1, 0f);
            // #region agent log
            long debugMeshStamp = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() : 0;
            // #endregion
            Vector2[] rim = CopyOf(form.Asset.Mesh).Uv;

            // #region agent log
            if (_debugSample)
            {
                _debugMeshCopyBytes += System.GC.GetAllocatedBytesForCurrentThread() - debugMeshStamp;

                if (rim != null)
                    _debugFormUvVerts += rim.Length;
            }

            // #endregion
            Vector2 palette = form.Asset.PaletteUv;
            int offset = bucket.Vertices.Count;
            ArtFormsState state = _states[index];

            for (int i = 0; i < geometry.VertexCount; i++)
            {
                Vector3 final = ArtFormsEvaluator.FinalPos(form.Asset, geometry, state, i);
                bucket.Vertices.Add(FormLocal(character, form).MultiplyPoint3x4(final));

                Vector2 rimTexel = Vector2.zero;

                if (rim != null && i < rim.Length)
                    rimTexel = rim[i];

                bucket.Uv.Add(rimTexel);
                bucket.Palette.Add(palette);
                bucket.MeshPos.Add(new Vector2(final.x, final.y));
            }

            for (int i = 0; i < triangles.Length; i++)
                bucket.Triangles.Add(triangles[i] + offset);
        }

        private void AppendDetails(Transform character, ArtBakedCharacter.Form[] forms, ArtBakedCharacter.Detail[] details)
        {
            if (details == null)
                return;

            for (int i = 0; i < details.Length; i++)
                AppendDetail(character, forms, details[i]);
        }

        private void AppendDetail(Transform character, ArtBakedCharacter.Form[] forms, ArtBakedCharacter.Detail detail)
        {
            if (detail == null || detail.Asset == null || detail.Asset.Parts == null)
                return;

            int formIndex = detail.Form;

            if (forms == null || formIndex < 0 || formIndex >= forms.Length || _ready[formIndex] == false)
                return;

            ArtBakedCharacter.Form form = forms[formIndex];
            Vector3 anchor;
            // #region agent log
            bool debugWindows = _debugFrame == DEBUG_SPLIT_FRAME;

            if (debugWindows)
                DebugWindowStart(ref _debugPoseRecorder, ref _debugPoseReady);

            // #endregion

            if (ArtDetailAnchorResolver.TryResolve(form.Asset, _states[formIndex], detail.Binding, null, out anchor) == false)
            {
                // #region agent log
                if (debugWindows)
                    _debugPoseRecorder.Stop();

                // #endregion
                return;
            }

            ArtDetailPose pose = _poseBlender.Blend(detail.Asset, _yaws[formIndex], _pitches[formIndex]);
            Matrix4x4 detailToForm = Matrix4x4.TRS(anchor + pose.Position, pose.Rotation, pose.Scale);
            DriveDetailRoot(form, detail, anchor, pose);

            // #region agent log
            if (debugWindows)
            {
                _debugPoseRecorder.Stop();
                DebugWindowStart(ref _debugPartRecorder, ref _debugPartReady);
            }

            // #endregion

            for (int i = 0; i < detail.Asset.Parts.Count; i++)
                AppendPart(character, form, formIndex, detail, detailToForm, detail.Asset.Parts[i], i);

            // #region agent log
            if (debugWindows)
                _debugPartRecorder.Stop();
            // #endregion
        }

        private void AppendPart(
            Transform character,
            ArtBakedCharacter.Form form,
            int formIndex,
            ArtBakedCharacter.Detail detail,
            Matrix4x4 detailToForm,
            ArtDetailPart part,
            int partIndex)
        {
            if (part == null || part.Mesh == null || part.Material == null)
                return;

            // #region agent log
            if (_debugFrame == DEBUG_SPLIT_FRAME && (part.LocalScale.x < 0f || part.LocalScale.y < 0f))
                _debugFlipParts++;
            // #endregion

            // #region agent log
            long debugMeshStamp = _debugSample ? System.GC.GetAllocatedBytesForCurrentThread() : 0;
            // #endregion
            MeshCopy sourceMesh = CopyOf(part.Mesh);
            Vector3[] source = sourceMesh.Vertices;
            int[] triangles = sourceMesh.Triangles;
            Vector2[] rawUv = sourceMesh.Uv;

            // #region agent log
            if (_debugSample)
            {
                _debugMeshCopyBytes += System.GC.GetAllocatedBytesForCurrentThread() - debugMeshStamp;
                _debugPartVerts += source != null ? source.Length : 0;
            }

            // #endregion

            if (source == null || source.Length == 0 || triangles == null || triangles.Length == 0)
                return;

            ArtDetailMaskSettings mask = detail.Mask;
            bool masked = mask != null && mask.Enabled;
            int maskForm = masked ? formIndex : -1;
            float inset = masked ? mask.Inset : 0f;
            Bucket bucket = BucketFor(character, part.Material, false, maskForm, inset);

            if (bucket.PartCount == 0)
                bucket.SortingOrder = part.SortingOrder;
            else if (part.SortingOrder > bucket.SortingOrder)
                bucket.SortingOrder = part.SortingOrder;

            bucket.PartCount++;
            Matrix4x4 partToSpace = PartToSpace(character, form, detail, detailToForm, part, partIndex);
            bool flipX = part.LocalScale.x < 0f;
            bool flipY = part.LocalScale.y < 0f;
            bool reverseWinding = flipX != flipY;
            int offset = bucket.Vertices.Count;

            for (int i = 0; i < source.Length; i++)
            {
                Vector3 vertex = source[i];

                if (flipX)
                    vertex.x = -vertex.x;

                if (flipY)
                    vertex.y = -vertex.y;

                bucket.Vertices.Add(partToSpace.MultiplyPoint3x4(vertex));

                Vector2 texel = Vector2.zero;

                if (rawUv != null && i < rawUv.Length)
                    texel = rawUv[i];

                bucket.Uv.Add(texel);
            }

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                bucket.Triangles.Add(triangles[i] + offset);

                if (reverseWinding)
                {
                    bucket.Triangles.Add(triangles[i + 2] + offset);
                    bucket.Triangles.Add(triangles[i + 1] + offset);
                    continue;
                }

                bucket.Triangles.Add(triangles[i + 1] + offset);
                bucket.Triangles.Add(triangles[i + 2] + offset);
            }
        }

        private void Upload(Transform character, ArtBakedCharacter.Form[] forms)
        {
            for (int i = 0; i < _buckets.Count; i++)
            {
                Bucket bucket = _buckets[i];
                UploadMesh(bucket);

                if (bucket.Vertices.Count == 0)
                    continue;

                if (bucket.IsForm)
                {
                    ApplyBaked(bucket.Renderer);
                    continue;
                }

                ApplyMask(character, forms, bucket);
            }
        }

        private void UploadMesh(Bucket bucket)
        {
            Mesh mesh = bucket.Mesh;
            mesh.Clear();
            bucket.Renderer.sharedMaterial = bucket.Material;

            if (bucket.Vertices.Count == 0)
            {
                bucket.Renderer.enabled = false;
                return;
            }

            bucket.Renderer.enabled = true;
            bucket.Renderer.sortingOrder = bucket.SortingOrder;

            if (bucket.Vertices.Count > INDEX_16_LIMIT)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(bucket.Vertices);
            mesh.SetUVs(0, bucket.Uv);

            if (bucket.IsForm)
            {
                mesh.SetUVs(1, bucket.Palette);
                mesh.SetUVs(2, bucket.MeshPos);
            }

            mesh.SetTriangles(bucket.Triangles, 0);
            mesh.RecalculateBounds();
        }

        private void ApplyBaked(Renderer renderer)
        {
            renderer.GetPropertyBlock(_block);
            _block.SetFloat(_bakedId, 1f);
            renderer.SetPropertyBlock(_block);
        }

        private void ApplyMask(Transform character, ArtBakedCharacter.Form[] forms, Bucket bucket)
        {
            _maskTargets[0] = bucket.Renderer;

            if (forms == null || bucket.MaskForm < 0 || bucket.MaskForm >= forms.Length || _ready[bucket.MaskForm] == false)
            {
                _maskSettings.Enabled = false;
                _maskBinder.Apply(_maskTargets, _silhouetteBuffer, 0, null, _maskSettings);
                return;
            }

            ArtBakedCharacter.Form form = forms[bucket.MaskForm];
            int count = _silhouette.Compute(form.Asset, _states[bucket.MaskForm], _silhouetteBuffer, null);
            _maskSettings.Enabled = true;
            _maskSettings.Inset = bucket.MaskInset;
            Matrix4x4 worldToLocal = FormWorld(character, form).inverse;
            _maskBinder.Apply(_maskTargets, _silhouetteBuffer, count, worldToLocal, _maskSettings);
        }

        // #region agent log
        private void EnsureDebugGcRecorder()
        {
            if (_debugGcAllocReady)
                return;

            _debugGcAlloc = new ProfilerRecorder(
                ProfilerCategory.Memory,
                "GC.Alloc",
                GC_PROBE_CAPACITY,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
            _debugGcAllocReady = true;
        }

        private void DebugCleanBegin()
        {
            if (_debugCleanRecorder.Valid)
                _debugCleanRecorder.Dispose();

            _debugCleanRecorder = new ProfilerRecorder(
                ProfilerCategory.Memory,
                "GC.Alloc",
                GC_WINDOW_CAPACITY,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
            _debugCleanRecorder.Start();
        }

        private void DebugCleanRead(out int samples, out long bytes)
        {
            _debugCleanRecorder.Stop();
            samples = _debugCleanRecorder.Count;
            bytes = 0;
            int recorded = samples;

            if (recorded > GC_WINDOW_CAPACITY)
                recorded = GC_WINDOW_CAPACITY;

            for (int i = 0; i < recorded; i++)
                bytes += _debugCleanRecorder.GetSample(i).Value;
        }

        private static void DebugWindowStart(ref ProfilerRecorder recorder, ref bool ready)
        {
            if (ready == false)
            {
                recorder = new ProfilerRecorder(
                    ProfilerCategory.Memory,
                    "GC.Alloc",
                    GC_WINDOW_CAPACITY,
                    ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                ready = true;
            }

            recorder.Start();
        }

        private static void DebugWindowRead(ProfilerRecorder recorder, bool ready, out int samples, out long bytes)
        {
            samples = 0;
            bytes = 0;

            if (ready == false || recorder.Valid == false)
                return;

            samples = recorder.Count;
            int recorded = samples;

            if (recorded > GC_WINDOW_CAPACITY)
                recorded = GC_WINDOW_CAPACITY;

            for (int i = 0; i < recorded; i++)
                bytes += recorder.GetSample(i).Value;
        }

        private static void DebugSplitLog(
            int setupSamples,
            long setupBytes,
            int blendLoopSamples,
            long blendLoopBytes,
            int poseSamples,
            long poseBytes,
            int partSamples,
            long partBytes,
            int flipParts,
            ArtBakedCharacter.Form[] forms,
            ArtBakedCharacter.Detail[] details)
        {
            long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string line = "{\"sessionId\":\"996056\",\"runId\":\"post-fix\",\"hypothesisId\":\"I\",\"location\":\"ArtCharacterAssembler.Rebuild\",\"message\":\"split remaining gc\",\"data\":{\"playing\":"
                + (Application.isPlaying ? "true" : "false")
                + ",\"setupSamples\":" + setupSamples
                + ",\"setupBytes\":" + setupBytes
                + ",\"blendLoopSamples\":" + blendLoopSamples
                + ",\"blendLoopBytes\":" + blendLoopBytes
                + ",\"poseSamples\":" + poseSamples
                + ",\"poseBytes\":" + poseBytes
                + ",\"partSamples\":" + partSamples
                + ",\"partBytes\":" + partBytes
                + ",\"flipParts\":" + flipParts
                + ",\"formViews\":\"" + FormViewCounts(forms)
                + "\",\"detailViews\":\"" + DetailViewCounts(details)
                + "\"},\"timestamp\":" + timestamp + "}\n";
            System.IO.File.AppendAllText(
                @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                line);
        }

        private static string FormViewCounts(ArtBakedCharacter.Form[] forms)
        {
            if (forms == null)
                return "";

            string text = "";
            int previous = int.MinValue;
            int changes = 0;

            for (int i = 0; i < forms.Length; i++)
            {
                int count = 0;

                if (forms[i] != null && forms[i].Asset != null && forms[i].Asset.Views != null)
                    count = forms[i].Asset.Views.Count;

                if (i > 0 && count != previous)
                    changes++;

                previous = count;

                if (i > 0)
                    text += ",";

                text += count;
            }

            return changes + ":" + text;
        }

        private static string DetailViewCounts(ArtBakedCharacter.Detail[] details)
        {
            if (details == null)
                return "";

            string text = "";
            int previous = int.MinValue;
            int changes = 0;

            for (int i = 0; i < details.Length; i++)
            {
                int count = 0;
                int mode = -1;

                if (details[i] != null && details[i].Asset != null && details[i].Asset.Views != null)
                {
                    count = details[i].Asset.Views.Count;
                    mode = (int)details[i].Asset.BlendMode;
                }

                if (i > 0 && count != previous)
                    changes++;

                previous = count;

                if (i > 0)
                    text += ",";

                text += mode + "x" + count;
            }

            return changes + ":" + text;
        }

        private static void DebugCleanLog(
            int blendSamples,
            long blendBytes,
            int formSamples,
            long formBytes,
            int detailSamples,
            long detailBytes,
            int uploadSamples,
            long uploadBytes,
            int canarySamples,
            long canaryBytes,
            bool canaryKept)
        {
            long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string line = "{\"sessionId\":\"996056\",\"runId\":\"post-fix\",\"hypothesisId\":\"H\",\"location\":\"ArtCharacterAssembler.Rebuild\",\"message\":\"clean section gc\",\"data\":{\"playing\":"
                + (Application.isPlaying ? "true" : "false")
                + ",\"blendSamples\":" + blendSamples
                + ",\"blendBytes\":" + blendBytes
                + ",\"formSamples\":" + formSamples
                + ",\"formBytes\":" + formBytes
                + ",\"detailSamples\":" + detailSamples
                + ",\"detailBytes\":" + detailBytes
                + ",\"uploadSamples\":" + uploadSamples
                + ",\"uploadBytes\":" + uploadBytes
                + ",\"canarySamples\":" + canarySamples
                + ",\"canaryBytes\":" + canaryBytes
                + ",\"canaryKept\":" + (canaryKept ? "true" : "false")
                + "},\"timestamp\":" + timestamp + "}\n";
            System.IO.File.AppendAllText(
                @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                line);
        }

        private void DebugSection(string section, bool canaryKept = false)
        {
            _debugGcAlloc.Stop();
            long sum = 0;
            long max = 0;
            long big = 0;
            int bigCount = 0;
            int samples = _debugGcAlloc.Count;
            int recorded = samples;

            if (recorded > GC_PROBE_CAPACITY)
                recorded = GC_PROBE_CAPACITY;

            for (int i = 0; i < recorded; i++)
            {
                long value = _debugGcAlloc.GetSample(i).Value;
                sum += value;

                if (value > max)
                    max = value;

                if (value >= BIG_ALLOCATION_BYTES)
                {
                    big += value;
                    bigCount++;
                }
            }

            long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string line = "{\"sessionId\":\"996056\",\"hypothesisId\":\"H\",\"location\":\"ArtCharacterAssembler.Rebuild\",\"message\":\"section gc\",\"data\":{\"frame\":"
                + _debugFrame
                + ",\"playing\":" + (Application.isPlaying ? "true" : "false")
                + ",\"section\":\"" + section
                + "\",\"samples\":" + samples
                + ",\"bytes\":" + sum
                + ",\"max\":" + max
                + ",\"bigBytes\":" + big
                + ",\"bigCount\":" + bigCount
                + ",\"canaryKept\":" + (canaryKept ? "true" : "false")
                + "},\"timestamp\":" + timestamp + "}\n";
            System.IO.File.AppendAllText(
                @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                line);
        }

        private static void AgentProbeLog(
            int frame,
            long managedBytes,
            long recorderBytes,
            int recorderSamples,
            long canaryBytes,
            bool canaryKept)
        {
            long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string line = "{\"sessionId\":\"996056\",\"hypothesisId\":\"F-G\",\"location\":\"ArtCharacterAssembler.Rebuild\",\"message\":\"profiler gc probe\",\"data\":{\"frame\":"
                + frame
                + ",\"playing\":" + (Application.isPlaying ? "true" : "false")
                + ",\"managedBytes\":" + managedBytes
                + ",\"recorderBytes\":" + recorderBytes
                + ",\"recorderSamples\":" + recorderSamples
                + ",\"canaryBytes\":" + canaryBytes
                + ",\"canaryKept\":" + (canaryKept ? "true" : "false")
                + "},\"timestamp\":" + timestamp + "}\n";
            System.IO.File.AppendAllText(
                @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                line);
        }

        private static void AgentLog(
            string hypothesisId,
            string location,
            string message,
            long blendBytes,
            long formBytes,
            long detailBytes,
            long uploadBytes,
            long meshCopyBytes,
            long mirrorBytes,
            int formUvVerts,
            int partVerts)
        {
            long timestamp = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string line = "{\"sessionId\":\"996056\",\"hypothesisId\":\"" + hypothesisId
                + "\",\"location\":\"" + location
                + "\",\"message\":\"" + message
                + "\",\"data\":{\"blendBytes\":" + blendBytes
                + ",\"formBytes\":" + formBytes
                + ",\"detailBytes\":" + detailBytes
                + ",\"uploadBytes\":" + uploadBytes
                + ",\"meshCopyBytes\":" + meshCopyBytes
                + ",\"mirrorBytes\":" + mirrorBytes
                + ",\"formUvVerts\":" + formUvVerts
                + ",\"partVerts\":" + partVerts
                + "},\"timestamp\":" + timestamp + "}\n";
            System.IO.File.AppendAllText(
                @"c:\Users\ethan\Documents\UnityProjects\Zhmyh\.cursor\debug-996056.log",
                line);
        }
        // #endregion

        private MeshCopy CopyOf(Mesh mesh)
        {
            int id = mesh.GetInstanceID();
            int vertexCount = mesh.vertexCount;
            MeshCopy copy;
            bool found = _meshCopies.TryGetValue(id, out copy);

            if (found && copy.VertexCount == vertexCount && copy.Uv != null && copy.Vertices != null && copy.Triangles != null)
                return copy;

            if (found == false || copy.VertexCount != vertexCount)
                copy = new MeshCopy { VertexCount = vertexCount };

            if (copy.Uv == null)
                copy.Uv = mesh.uv;

            if (copy.Vertices == null)
                copy.Vertices = mesh.vertices;

            if (copy.Triangles == null)
                copy.Triangles = mesh.triangles;

            _meshCopies[id] = copy;
            return copy;
        }

        private static Matrix4x4 FormLocal(Transform space, ArtBakedCharacter.Form form)
        {
            if (form.Bone != null && space != null)
                return space.worldToLocalMatrix * form.Bone.localToWorldMatrix;

            return Matrix4x4.TRS(form.Position, form.Rotation, form.Scale);
        }

        private static Matrix4x4 FormWorld(Transform space, ArtBakedCharacter.Form form)
        {
            if (form.Bone != null)
                return form.Bone.localToWorldMatrix;

            return space.localToWorldMatrix * Matrix4x4.TRS(form.Position, form.Rotation, form.Scale);
        }

        private static void DriveDetailRoot(ArtBakedCharacter.Form form, ArtBakedCharacter.Detail detail, Vector3 anchor, ArtDetailPose pose)
        {
            if (detail.Root == null || form.Bone == null || detail.Root.parent != form.Bone)
                return;

            detail.Root.localPosition = anchor + pose.Position;
            detail.Root.localRotation = pose.Rotation;
            detail.Root.localScale = pose.Scale;
        }

        private static Matrix4x4 PartToSpace(
            Transform space,
            ArtBakedCharacter.Form form,
            ArtBakedCharacter.Detail detail,
            Matrix4x4 detailToForm,
            ArtDetailPart part,
            int partIndex)
        {
            Transform bone = PartBone(detail, partIndex);
            Matrix4x4 partLocal = PartLocal(bone, part);
            bool rootDriven = detail.Root != null && form.Bone != null && detail.Root.parent == form.Bone;
            bool boneOnRoot = bone != null && detail.Root != null && bone.parent == detail.Root;

            if (rootDriven && (bone == null || boneOnRoot))
                return FormLocal(space, form) * RootLocal(detail.Root) * partLocal;

            if (bone != null)
                return space.worldToLocalMatrix * bone.localToWorldMatrix;

            if (detail.Root != null)
                return space.worldToLocalMatrix * detail.Root.localToWorldMatrix * partLocal;

            return FormLocal(space, form) * detailToForm * partLocal;
        }

        private static Matrix4x4 PartLocal(Transform bone, ArtDetailPart part)
        {
            if (bone != null)
                return Matrix4x4.TRS(bone.localPosition, bone.localRotation, bone.localScale);

            return Matrix4x4.TRS(
                part.LocalPosition,
                Quaternion.Euler(part.LocalEuler),
                ArtDetailUvMirror.SceneScale(part.LocalScale));
        }

        private static Matrix4x4 RootLocal(Transform root)
        {
            return Matrix4x4.TRS(root.localPosition, root.localRotation, root.localScale);
        }

        private static Transform PartBone(ArtBakedCharacter.Detail detail, int partIndex)
        {
            if (detail.Parts == null || partIndex < 0 || partIndex >= detail.Parts.Length)
                return null;

            return detail.Parts[partIndex];
        }

        private void AppendConnections(Transform character, ArtBakedCharacter.Connection[] connections)
        {
            if (character == null)
                return;

            int count = connections != null ? connections.Length : 0;
            EnsureConnectionDraws(character, count);

            for (int i = 0; i < count; i++)
            {
                ConnectionDraw draw = _connectionDraws[i];
                ArtBakedCharacter.Connection connection = connections[i];
                PlaceConnectionDraw(character, draw, connection);

                if (connection == null || TryFillConnection(character, connection) == false)
                {
                    draw.Mesh.Clear();
                    draw.Renderer.enabled = false;
                    continue;
                }

                _connectionBuilder.Build(_connectionChain, connection.Asset.Sides, draw.Mesh);
                Material material = ConnectionMaterial(draw, connection);
                draw.Renderer.sharedMaterial = material;
                draw.Renderer.enabled = draw.Mesh.vertexCount > 0 && material != null;
            }
        }

        private bool TryFillConnection(Transform character, ArtBakedCharacter.Connection connection)
        {
            ArtConnectionAsset asset = connection.Asset;

            if (asset == null || asset.Points == null || asset.Points.Count < ArtConnectionAsset.MIN_POINTS)
                return false;

            int count = asset.Points.Count;
            _connectionChain.Resize(count);
            bool useBones = connection.Points != null && connection.Points.Length == count;

            if (useBones)
            {
                for (int i = 0; i < count; i++)
                {
                    if (connection.Points[i] == null)
                    {
                        useBones = false;
                        break;
                    }
                }
            }

            if (useBones)
            {
                Transform space = ConnectionSpace(character, connection);
                Quaternion inverseRotation = Quaternion.Inverse(space.rotation);

                for (int i = 0; i < count; i++)
                {
                    Transform point = connection.Points[i];
                    _connectionChain.Positions[i] = space.InverseTransformPoint(point.position);
                    _connectionChain.Rotations[i] = inverseRotation * point.rotation;
                    _connectionChain.Radii[i] = asset.Points[i].Radius;
                }
            }
            else
            {
                asset.CopyWorldPose(_connectionChain.Positions, _connectionChain.Rotations);

                for (int i = 0; i < count; i++)
                    _connectionChain.Radii[i] = asset.Points[i].Radius;
            }

            for (int i = 0; i < count - 1; i++)
            {
                if (asset.SingleColor)
                    _connectionChain.SegmentPalette[i] = asset.PaletteUv;
                else if (asset.Segments != null && i < asset.Segments.Count && asset.Segments[i] != null)
                    _connectionChain.SegmentPalette[i] = asset.Segments[i].PaletteUv;
                else
                    _connectionChain.SegmentPalette[i] = ArtConnectionAsset.DefaultPaletteUv;
            }

            return true;
        }

        private void EnsureConnectionDraws(Transform character, int count)
        {
            while (_connectionDraws.Count > count)
            {
                int last = _connectionDraws.Count - 1;
                DestroyConnectionDraw(_connectionDraws[last]);
                _connectionDraws.RemoveAt(last);
            }

            while (_connectionDraws.Count < count)
                _connectionDraws.Add(CreateConnectionDraw(character));
        }

        private static ConnectionDraw CreateConnectionDraw(Transform character)
        {
            GameObject child = new GameObject("Connection");
            child.transform.SetParent(character, false);
            child.hideFlags = HideFlags.DontSave;
            child.transform.hideFlags = HideFlags.DontSave;
            MeshFilter filter = child.AddComponent<MeshFilter>();
            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            Mesh mesh = new Mesh
            {
                name = "Connection",
                hideFlags = HideFlags.DontSave
            };
            filter.sharedMesh = mesh;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;

            return new ConnectionDraw
            {
                Object = child,
                Mesh = mesh,
                Renderer = renderer
            };
        }

        private static Transform ConnectionSpace(Transform character, ArtBakedCharacter.Connection connection)
        {
            if (connection != null && connection.Root != null)
                return connection.Root;

            return character;
        }

        private static void PlaceConnectionDraw(Transform character, ConnectionDraw draw, ArtBakedCharacter.Connection connection)
        {
            Transform meshTransform = draw.Object.transform;
            Transform parent = ConnectionSpace(character, connection);

            if (meshTransform.parent != parent)
                meshTransform.SetParent(parent, false);

            if (meshTransform.localPosition != Vector3.zero)
                meshTransform.localPosition = Vector3.zero;

            if (meshTransform.localRotation != Quaternion.identity)
                meshTransform.localRotation = Quaternion.identity;

            if (meshTransform.localScale != Vector3.one)
                meshTransform.localScale = Vector3.one;

            string sourceName = connection != null && connection.Root != null ? connection.Root.name : "Connection";
            string meshName = sourceName + CONNECTION_MESH_SUFFIX;

            if (draw.Object.name != meshName)
                draw.Object.name = meshName;
        }

        private static Material ConnectionMaterial(ConnectionDraw draw, ArtBakedCharacter.Connection connection)
        {
            if (connection.Material != null)
                return connection.Material;

            if (draw.RuntimeMaterial != null)
                return draw.RuntimeMaterial;

            Shader shader = Shader.Find(CONNECTION_SHADER);

            if (shader == null)
                return null;

            draw.RuntimeMaterial = new Material(shader);
            draw.RuntimeMaterial.name = CONNECTION_SHADER;
            draw.RuntimeMaterial.hideFlags = HideFlags.DontSave;
            return draw.RuntimeMaterial;
        }

        private static void DestroyConnectionDraw(ConnectionDraw draw)
        {
            if (draw.RuntimeMaterial != null)
                Object.DestroyImmediate(draw.RuntimeMaterial);

            if (draw.Mesh != null)
                Object.DestroyImmediate(draw.Mesh);

            if (draw.Object != null)
                Object.DestroyImmediate(draw.Object);
        }

        private Bucket BucketFor(Transform character, Material material, bool isForm, int maskForm, float inset)
        {
            for (int i = 0; i < _buckets.Count; i++)
            {
                Bucket bucket = _buckets[i];

                if (bucket.IsForm != isForm || bucket.Material != material || bucket.MaskForm != maskForm)
                    continue;

                if (maskForm >= 0 && Mathf.Approximately(bucket.MaskInset, inset) == false)
                    continue;

                return bucket;
            }

            return CreateBucket(character, material, isForm, maskForm, inset);
        }

        private Bucket CreateBucket(Transform character, Material material, bool isForm, int maskForm, float inset)
        {
            GameObject child = new GameObject(material != null ? material.name : "Mesh");
            child.transform.SetParent(character, false);
            child.hideFlags = HideFlags.DontSave;
            child.transform.hideFlags = HideFlags.DontSave;
            MeshFilter filter = child.AddComponent<MeshFilter>();
            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            Mesh mesh = new Mesh
            {
                name = child.name,
                hideFlags = HideFlags.DontSave
            };
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;

            Bucket bucket = new Bucket
            {
                Material = material,
                IsForm = isForm,
                MaskForm = maskForm,
                MaskInset = inset,
                Mesh = mesh,
                Renderer = renderer
            };
            _buckets.Add(bucket);
            return bucket;
        }

        private void ClearBuckets()
        {
            for (int i = 0; i < _buckets.Count; i++)
                _buckets[i].Clear();
        }

        private struct MeshCopy
        {
            public int VertexCount;
            public Vector3[] Vertices;
            public int[] Triangles;
            public Vector2[] Uv;
        }

        private sealed class ConnectionDraw
        {
            public GameObject Object;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Material RuntimeMaterial;
        }

        private sealed class Bucket
        {
            public Material Material;
            public bool IsForm;
            public int MaskForm;
            public float MaskInset;
            public int SortingOrder;
            public int PartCount;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Vector2> Palette = new List<Vector2>();
            public readonly List<Vector2> MeshPos = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            public void Clear()
            {
                Vertices.Clear();
                Uv.Clear();
                Palette.Clear();
                MeshPos.Clear();
                Triangles.Clear();
                PartCount = 0;
                SortingOrder = 0;
            }
        }
    }
}
