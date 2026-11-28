using System.Collections.Generic;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtMotion.Runtime
{
    public enum ArtMeshSlot
    {
        Idle,
        Walk
    }

    /// <summary>
    /// Проигрывает idle и walk на собранном персонаже.
    /// Поза пишется в кости на один кадр и не трогает ассеты.
    /// Глубина частей — их Z. Руки и ноги по Z ходят, корпус, голова и хвост нет.
    /// Плюс по X уводит конец конечности к -Z, это сторона от хвоста.
    /// Моргание и уши живут отдельно от клипа и случаются не каждый цикл.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ArtMeshPlayer.EXECUTION_ORDER)]
    [AddComponentMenu("ArtMesh/Player")]
    public sealed class ArtMeshPlayer : MonoBehaviour
    {
        public const int EXECUTION_ORDER = 40;

        private const int HIP_POINT = 0;
        private const int BEND_POINT = 2;
        private const float MIN_SPAN = 0.01f;
        private const float TAIL_LAG = 0.28f;
        private const float TAIL_ROOT_WEIGHT = 0.15f;
        private const float LEFT_HANG_SIGN = -1f;
        private const float RIGHT_HANG_SIGN = 1f;
        private const float BLINK_FIRST = 0.7f;
        private const float BLINK_GAP_MIN = 2.4f;
        private const float BLINK_GAP_MAX = 5.2f;
        private const float BLINK_DURATION = 0.2f;
        private const float BLINK_CLOSE = 0.38f;
        private const float BLINK_HOLD = 0.55f;
        private const float BLINK_DOUBLE_CHANCE = 0.35f;
        private const float BLINK_DOUBLE_GAP = 0.09f;
        private const float EYE_CLOSED_SCALE = 0.05f;
        private const float LID_CLOSED_SCALE = 0.65f;
        private const float LID_DROP = 0.98f;
        private const float BROW_DROP = 0.2f;
        private const float EAR_FIRST = 1.3f;
        private const float EAR_GAP_MIN = 2.8f;
        private const float EAR_GAP_MAX = 6.2f;
        private const float EAR_DURATION = 0.5f;
        private const float EAR_ANGLE = 20f;
        private const float EAR_WIGGLES = 2f;
        private const float EAR_BOTH_CHANCE = 0.45f;
        private const float EAR_SINGLE_LEFT_CHANCE = 0.5f;
        private const string LEFT_LEG = "Left leg";
        private const string RIGHT_LEG = "Right leg";
        private const string LEFT_ARM = "Left hand";
        private const string RIGHT_ARM = "Right hand";
        private const string TAIL = "Tail";
        private const string CONNECTIONS = "Connections";
        private const string POINT_PREFIX = "Point";
        private const string JACKET = "Jacket";
        private const string FACE = "Face";
        private const string HAIR_FRONT = "Hair front";
        private const string HAIR_BACK = "Hair back";
        private const string NECK = "Neck";
        private const string LEFT_HEAR = "Left Hear";
        private const string RIGHT_HEAR = "Right Hear";
        private const string LEFT_INSIDE = "Inside";
        private const string RIGHT_INSIDE = "Inside (1)";
        private const string LEFT_EYE = "Left eye";
        private const string RIGHT_EYE = "Right eye";
        private const string EYEBROW_PREFIX = "Eyebrow";
        private const string EYELASH_PREFIX = "Eyelash";
        private const string EYEWHITE_PREFIX = "Eyewhite";
        private const string PUPIL_PREFIX = "Pupil";

        [SerializeField] private ArtMeshClip _idle;
        [SerializeField] private ArtMeshClip _walk;
        [Tooltip("Play mode: 1 plays idle, 2 plays walk.")]
        [SerializeField] private ArtMeshSlot _slot = ArtMeshSlot.Idle;

        private ChainBinding[] _chains = new ChainBinding[0];
        private PoseBone[] _headBones = new PoseBone[0];
        private BlinkPart[] _blinkParts = new BlinkPart[0];
        private Vector3[] _flatPoints = new Vector3[0];
        private Transform _jacket;
        private Vector3 _rootRest;
        private Quaternion _jacketRest;
        private ArtMeshSlot _appliedSlot;
        private float _time;
        private bool _driving;
        private bool _blinking;
        private int _blinksRemaining;
        private float _blinkClock;
        private float _blinkTime;
        private bool _earPlaying;
        private float _earClock;
        private float _earTime;
        private float _leftEar;
        private float _rightEar;

        public void PlayIdle()
        {
            _slot = ArtMeshSlot.Idle;
        }

        public void PlayWalk()
        {
            _slot = ArtMeshSlot.Walk;
        }

        private void OnEnable()
        {
            CaptureBody();
            _chains = CollectChains();
            _headBones = CollectHead();
            _blinkParts = CollectBlinkParts();
            _appliedSlot = _slot;
            _time = 0f;
            _driving = false;
            ResetGestures();
        }

        private void OnDisable()
        {
            StopDriving();
        }

        private void Update()
        {
            if (Application.isPlaying == false)
                return;

            if (Input.GetKeyDown(KeyCode.Alpha1))
                _slot = ArtMeshSlot.Idle;

            if (Input.GetKeyDown(KeyCode.Alpha2))
                _slot = ArtMeshSlot.Walk;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying == false)
            {
                StopDriving();
                return;
            }

            ArtMeshClip clip = Current();

            if (clip == null)
            {
                StopDriving();
                return;
            }

            TrackSlot();
            _time += Time.deltaTime;
            _driving = true;
            float normalized = Normalized(clip);
            float blink = AdvanceBlink(Time.deltaTime);
            float ear = AdvanceEar(Time.deltaTime);
            ApplyBody(clip, normalized);
            ApplyHead(clip, normalized, ear);
            ApplyBlink(blink);
            PoseChains(clip, normalized);
        }

        private ArtMeshClip Current()
        {
            if (_slot == ArtMeshSlot.Walk)
                return _walk;

            return _idle;
        }

        private void TrackSlot()
        {
            if (_slot == _appliedSlot)
                return;

            _appliedSlot = _slot;
            _time = 0f;
        }

        private float Normalized(ArtMeshClip clip)
        {
            float span = clip.Duration;

            if (span < MIN_SPAN)
                span = MIN_SPAN;

            float cursor = _time * clip.PlaybackSpeed;

            if (clip.Loop)
                return Mathf.Repeat(cursor / span, 1f);

            return Mathf.Clamp01(cursor / span);
        }

        private void CaptureBody()
        {
            _rootRest = transform.localPosition;
            _jacket = FindNamed(transform, JACKET);

            if (_jacket != null)
                _jacketRest = _jacket.localRotation;
        }

        private void ApplyBody(ArtMeshClip clip, float normalized)
        {
            float bob = clip.Evaluate(ArtMeshChannel.RootBob, normalized);
            Vector3 root = _rootRest;
            root.y += bob;
            transform.localPosition = root;

            if (_jacket == null)
                return;

            float roll = clip.Evaluate(ArtMeshChannel.BodyRoll, normalized);
            _jacket.localRotation = Quaternion.AngleAxis(roll, Vector3.forward) * _jacketRest;
        }

        private void ApplyHead(ArtMeshClip clip, float normalized, float ear)
        {
            float bob = clip.Evaluate(ArtMeshChannel.HeadBob, normalized);

            for (int i = 0; i < _headBones.Length; i++)
            {
                PoseBone bone = _headBones[i];

                if (bone.Bone == null)
                    continue;

                float flick = ear * EAR_ANGLE * EarGain(bone.Ear);
                Vector3 position = bone.Position;
                position.y += bob;
                bone.Bone.localRotation = Quaternion.AngleAxis(flick, Vector3.forward) * bone.Rotation;
                bone.Bone.localPosition = position;
            }
        }

        private float EarGain(EarSide ear)
        {
            if (ear == EarSide.Left)
                return _leftEar;

            if (ear == EarSide.Right)
                return _rightEar;

            return 0f;
        }

        private void RestoreBody()
        {
            transform.localPosition = _rootRest;

            if (_jacket != null)
                _jacket.localRotation = _jacketRest;
        }

        private void RestoreHead()
        {
            for (int i = 0; i < _headBones.Length; i++)
            {
                PoseBone bone = _headBones[i];

                if (bone.Bone == null)
                    continue;

                bone.Bone.localPosition = bone.Position;
                bone.Bone.localRotation = bone.Rotation;
            }
        }

        private ChainBinding[] CollectChains()
        {
            Transform folder = FindNamed(transform, CONNECTIONS);
            List<ChainBinding> chains = new List<ChainBinding>();

            if (folder == null)
                return new ChainBinding[0];

            for (int i = 0; i < folder.childCount; i++)
            {
                Transform chain = folder.GetChild(i);
                ChainBinding binding;

                if (TryBind(chain.name, out binding) == false)
                    continue;

                binding.Root = chain;
                binding.Points = CapturePoints(chain);

                if (binding.Points.Length == 0)
                    continue;

                chains.Add(binding);
            }

            return chains.ToArray();
        }

        private static PointRest[] CapturePoints(Transform root)
        {
            List<PointRest> points = new List<PointRest>();
            Transform cursor = NextPoint(root);

            while (cursor != null)
            {
                PointRest point = new PointRest();
                point.Bone = cursor;
                point.LocalPosition = cursor.localPosition;
                point.Rotation = cursor.localRotation;
                point.Depth = root.InverseTransformPoint(cursor.position).z;
                points.Add(point);
                cursor = NextPoint(cursor);
            }

            return points.ToArray();
        }

        private static Transform NextPoint(Transform bone)
        {
            for (int i = 0; i < bone.childCount; i++)
            {
                Transform child = bone.GetChild(i);

                if (child.name.StartsWith(POINT_PREFIX))
                    return child;
            }

            return null;
        }

        private void PoseChains(ArtMeshClip clip, float normalized)
        {
            for (int i = 0; i < _chains.Length; i++)
            {
                ChainBinding binding = _chains[i];

                if (binding.Kind == ChainKind.Tail)
                    PoseTail(binding, clip, normalized);
                else
                    PoseLimb(binding, clip, normalized);
            }
        }

        private void PoseLimb(ChainBinding binding, ArtMeshClip clip, float normalized)
        {
            PointRest[] points = binding.Points;
            int count = points.Length;
            float bend = clip.Evaluate(binding.Bend, normalized);
            Vector3 bendAxis = binding.Kind == ChainKind.Arm ? Vector3.down : Vector3.right;

            for (int i = 0; i < count; i++)
            {
                if (points[i].Bone == null)
                    continue;

                Quaternion rotation = points[i].Rotation;

                if (i == HIP_POINT)
                {
                    Quaternion swing = Quaternion.AngleAxis(clip.Evaluate(binding.Swing, normalized), Vector3.right);
                    Quaternion drop = Quaternion.AngleAxis(clip.ArmHang * binding.HangSign, Vector3.forward);
                    rotation = swing * drop * rotation;
                }
                else if (i == BEND_POINT)
                {
                    rotation = rotation * Quaternion.AngleAxis(bend, bendAxis);
                }

                points[i].Bone.localPosition = points[i].LocalPosition;
                points[i].Bone.localRotation = rotation;
            }
        }

        private void PoseTail(ChainBinding binding, ArtMeshClip clip, float normalized)
        {
            PointRest[] points = binding.Points;
            int count = points.Length;
            float last = count - 1;

            for (int i = 0; i < count; i++)
            {
                if (points[i].Bone == null)
                    continue;

                float along = last > 0f ? i / last : 0f;
                float weight = Mathf.Lerp(TAIL_ROOT_WEIGHT, 1f, along);
                float shifted = Mathf.Repeat(normalized - TAIL_LAG * along, 1f);
                float sway = clip.Evaluate(ArtMeshChannel.TailSway, shifted) * weight;
                Quaternion rotation = points[i].Rotation * Quaternion.AngleAxis(sway, Vector3.up);
                points[i].Bone.localPosition = points[i].LocalPosition;
                points[i].Bone.localRotation = rotation;
            }

            KeepDepth(binding);
        }

        private void KeepDepth(ChainBinding binding)
        {
            Transform space = binding.Root;
            PointRest[] points = binding.Points;

            if (space == null || points == null)
                return;

            int count = points.Length;
            EnsureFlat(count);

            for (int i = 0; i < count; i++)
            {
                if (points[i].Bone == null)
                    continue;

                Vector3 posed = space.InverseTransformPoint(points[i].Bone.position);
                posed.z = points[i].Depth;
                _flatPoints[i] = posed;
            }

            for (int i = 0; i < count; i++)
            {
                if (points[i].Bone == null)
                    continue;

                points[i].Bone.position = space.TransformPoint(_flatPoints[i]);
            }
        }

        private void EnsureFlat(int count)
        {
            if (_flatPoints.Length < count)
                _flatPoints = new Vector3[count];
        }

        private void RestoreChains()
        {
            for (int i = 0; i < _chains.Length; i++)
            {
                PointRest[] points = _chains[i].Points;

                for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                {
                    if (points[pointIndex].Bone == null)
                        continue;

                    points[pointIndex].Bone.localPosition = points[pointIndex].LocalPosition;
                    points[pointIndex].Bone.localRotation = points[pointIndex].Rotation;
                }
            }
        }

        private PoseBone[] CollectHead()
        {
            List<PoseBone> bones = new List<PoseBone>();
            AddHead(bones, FACE, EarSide.None);
            AddHead(bones, HAIR_FRONT, EarSide.None);
            AddHead(bones, HAIR_BACK, EarSide.None);
            AddHead(bones, NECK, EarSide.None);
            AddHead(bones, LEFT_HEAR, EarSide.Left);
            AddHead(bones, LEFT_INSIDE, EarSide.Left);
            AddHead(bones, RIGHT_HEAR, EarSide.Right);
            AddHead(bones, RIGHT_INSIDE, EarSide.Right);
            return bones.ToArray();
        }

        private void AddHead(List<PoseBone> bones, string name, EarSide ear)
        {
            Transform found = FindNamed(transform, name);

            if (found == null)
                return;

            PoseBone bone = new PoseBone();
            bone.Bone = found;
            bone.Position = found.localPosition;
            bone.Rotation = found.localRotation;
            bone.Ear = ear;
            bones.Add(bone);
        }

        private BlinkPart[] CollectBlinkParts()
        {
            List<BlinkPart> parts = new List<BlinkPart>();
            CollectEye(FindNamed(transform, LEFT_EYE), parts);
            CollectEye(FindNamed(transform, RIGHT_EYE), parts);
            return parts.ToArray();
        }

        private static void CollectEye(Transform eye, List<BlinkPart> parts)
        {
            if (eye == null)
                return;

            for (int i = 0; i < eye.childCount; i++)
            {
                Transform child = eye.GetChild(i);
                BlinkKind kind = BlinkKindOf(child.name);

                if (kind == BlinkKind.None)
                    continue;

                BlinkPart part = new BlinkPart();
                part.Bone = child;
                part.Position = child.localPosition;
                part.Scale = child.localScale;
                part.Kind = kind;
                parts.Add(part);
            }
        }

        private static BlinkKind BlinkKindOf(string name)
        {
            if (name.StartsWith(EYEBROW_PREFIX))
                return BlinkKind.Brow;

            if (name.StartsWith(EYELASH_PREFIX))
                return BlinkKind.Lid;

            if (name.StartsWith(EYEWHITE_PREFIX) || name.StartsWith(PUPIL_PREFIX))
                return BlinkKind.Eye;

            return BlinkKind.None;
        }

        private void ApplyBlink(float amount)
        {
            for (int i = 0; i < _blinkParts.Length; i++)
            {
                BlinkPart part = _blinkParts[i];

                if (part.Bone == null)
                    continue;

                Vector3 scale = part.Scale;
                Vector3 position = part.Position;

                if (part.Kind == BlinkKind.Eye)
                    scale.y = part.Scale.y * Mathf.Lerp(1f, EYE_CLOSED_SCALE, amount);

                if (part.Kind == BlinkKind.Lid)
                {
                    scale.y = part.Scale.y * Mathf.Lerp(1f, LID_CLOSED_SCALE, amount);
                    position.y = part.Position.y - LID_DROP * amount;
                }

                if (part.Kind == BlinkKind.Brow)
                    position.y = part.Position.y - BROW_DROP * amount;

                part.Bone.localScale = scale;
                part.Bone.localPosition = position;
            }
        }

        private void ResetGestures()
        {
            _blinking = false;
            _blinksRemaining = 0;
            _blinkClock = BLINK_FIRST;
            _blinkTime = 0f;
            _earPlaying = false;
            _earClock = EAR_FIRST;
            _earTime = 0f;
            _leftEar = 0f;
            _rightEar = 0f;
        }

        private float AdvanceBlink(float delta)
        {
            if (_blinking == false)
            {
                _blinkClock -= delta;

                if (_blinkClock > 0f)
                    return 0f;

                if (_blinksRemaining > 0)
                    BeginBlink();
                else
                    BeginBlinkSequence();
            }

            _blinkTime += delta;
            float u = _blinkTime / BLINK_DURATION;

            if (u >= 1f)
            {
                _blinking = false;
                _blinksRemaining -= 1;

                if (_blinksRemaining > 0)
                    _blinkClock = BLINK_DOUBLE_GAP;
                else
                    _blinkClock = Random.Range(BLINK_GAP_MIN, BLINK_GAP_MAX);

                return 0f;
            }

            return BlinkShape(u);
        }

        private void BeginBlinkSequence()
        {
            _blinksRemaining = Random.value < BLINK_DOUBLE_CHANCE ? 2 : 1;
            BeginBlink();
        }

        private void BeginBlink()
        {
            _blinking = true;
            _blinkTime = 0f;
        }

        private static float BlinkShape(float u)
        {
            if (u < BLINK_CLOSE)
                return Mathf.SmoothStep(0f, 1f, u / BLINK_CLOSE);

            if (u < BLINK_HOLD)
                return 1f;

            return Mathf.SmoothStep(1f, 0f, (u - BLINK_HOLD) / (1f - BLINK_HOLD));
        }

        private float AdvanceEar(float delta)
        {
            if (_earPlaying == false)
            {
                _earClock -= delta;

                if (_earClock > 0f)
                    return 0f;

                BeginEar();
            }

            _earTime += delta;
            float u = _earTime / EAR_DURATION;

            if (u >= 1f)
            {
                _earPlaying = false;
                _earClock = Random.Range(EAR_GAP_MIN, EAR_GAP_MAX);
                _leftEar = 0f;
                _rightEar = 0f;
                return 0f;
            }

            float envelope = Mathf.Sin(u * Mathf.PI);
            return Mathf.Sin(u * Mathf.PI * EAR_WIGGLES) * envelope;
        }

        private void BeginEar()
        {
            _earPlaying = true;
            _earTime = 0f;
            float pick = Random.value;

            if (pick < EAR_BOTH_CHANCE)
            {
                _leftEar = 1f;
                _rightEar = -1f;
                return;
            }

            if (Random.value < EAR_SINGLE_LEFT_CHANCE)
            {
                _leftEar = 1f;
                _rightEar = 0f;
                return;
            }

            _leftEar = 0f;
            _rightEar = -1f;
        }

        private void StopDriving()
        {
            if (_driving == false)
                return;

            RestoreBody();
            RestoreHead();
            ApplyBlink(0f);
            RestoreChains();
            _driving = false;
        }

        private static bool TryBind(string chainName, out ChainBinding binding)
        {
            binding = new ChainBinding();

            if (chainName == LEFT_LEG)
            {
                binding.Kind = ChainKind.Leg;
                binding.Swing = ArtMeshChannel.LeftHip;
                binding.Bend = ArtMeshChannel.LeftKnee;
                return true;
            }

            if (chainName == RIGHT_LEG)
            {
                binding.Kind = ChainKind.Leg;
                binding.Swing = ArtMeshChannel.RightHip;
                binding.Bend = ArtMeshChannel.RightKnee;
                return true;
            }

            if (chainName == LEFT_ARM)
            {
                binding.Kind = ChainKind.Arm;
                binding.Swing = ArtMeshChannel.LeftArm;
                binding.Bend = ArtMeshChannel.LeftElbow;
                binding.HangSign = LEFT_HANG_SIGN;
                return true;
            }

            if (chainName == RIGHT_ARM)
            {
                binding.Kind = ChainKind.Arm;
                binding.Swing = ArtMeshChannel.RightArm;
                binding.Bend = ArtMeshChannel.RightElbow;
                binding.HangSign = RIGHT_HANG_SIGN;
                return true;
            }

            if (chainName == TAIL)
            {
                binding.Kind = ChainKind.Tail;
                return true;
            }

            return false;
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null)
                return null;

            if (root.name == name)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindNamed(root.GetChild(i), name);

                if (found != null)
                    return found;
            }

            return null;
        }

        private enum ChainKind
        {
            Leg,
            Arm,
            Tail
        }

        private enum EarSide
        {
            None,
            Left,
            Right
        }

        private enum BlinkKind
        {
            None,
            Eye,
            Lid,
            Brow
        }

        private struct PointRest
        {
            public Transform Bone;
            public Vector3 LocalPosition;
            public Quaternion Rotation;
            public float Depth;
        }

        private struct ChainBinding
        {
            public Transform Root;
            public PointRest[] Points;
            public ChainKind Kind;
            public ArtMeshChannel Swing;
            public ArtMeshChannel Bend;
            public float HangSign;
        }

        private struct PoseBone
        {
            public Transform Bone;
            public Vector3 Position;
            public Quaternion Rotation;
            public EarSide Ear;
        }

        private struct BlinkPart
        {
            public Transform Bone;
            public Vector3 Position;
            public Vector3 Scale;
            public BlinkKind Kind;
        }
    }
}
