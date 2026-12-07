using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Runtime;
using System.Collections.Generic;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtMotion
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
        public const int EXECUTION_ORDER = -15;
        public const int GESTURE_ORDER = 30;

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
        private Transform _jacket;
        private ArtMeshViewBone _bodyBone;
        private ArtMeshViewBone _headBone;
        private Transform _bodySpace;
        private Transform _headSpace;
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
        private float _blinkAmount;

        public void PlayIdle()
        {
            _slot = ArtMeshSlot.Idle;
        }

        public void PlayWalk()
        {
            _slot = ArtMeshSlot.Walk;
        }

        public void ApplyGesture()
        {
            if (Application.isPlaying == false || _driving == false)
                return;

            ApplyBlink(_blinkAmount);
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

            if (Application.isPlaying)
                EnsureGesture();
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
            _blinkAmount = blink;
            ApplyBody(clip, normalized);
            ApplyHead(clip, normalized, ear);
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
            _bodyBone = ViewBoneOf(_jacket);
            _bodySpace = ViewSpaceOf(_jacket);
            Transform face = FindNamed(transform, FACE);
            _headBone = ViewBoneOf(face);
            _headSpace = ViewSpaceOf(face);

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

            if (_bodyBone != null)
                _bodyBone.SetAngles(_bodySpace, 0f, clip.Evaluate(ArtMeshChannel.BodyPitch, normalized));
        }

        private void ApplyHead(ArtMeshClip clip, float normalized, float ear)
        {
            if (_headBone != null)
                _headBone.SetAngles(_headSpace, 0f, clip.Evaluate(ArtMeshChannel.HeadNod, normalized));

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

            if (_bodyBone != null)
                _bodyBone.SetAngles(_bodySpace, 0f, 0f);

            if (_headBone != null)
                _headBone.SetAngles(_headSpace, 0f, 0f);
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
            ArtConnectionPreview[] previews = GetComponentsInChildren<ArtConnectionPreview>(true);
            List<ChainBinding> chains = new List<ChainBinding>();

            for (int i = 0; i < previews.Length; i++)
            {
                ArtConnectionPreview preview = previews[i];

                if (preview == null || preview.Asset == null || preview.Asset.Points == null)
                    continue;

                ChainBinding binding;

                if (TryBind(preview.name, out binding) == false)
                    continue;

                int count = preview.Asset.Points.Count;

                if (count < ArtConnectionAsset.MIN_POINTS)
                    continue;

                binding.Preview = preview;
                binding.LocalRotations = new Quaternion[count];
                binding.Positions = new Vector3[count];
                binding.Rotations = new Quaternion[count];
                binding.RestDepth = new float[count];
                preview.Asset.CopyWorldPose(binding.Positions, binding.Rotations);

                for (int point = 0; point < count; point++)
                    binding.RestDepth[point] = binding.Positions[point].z;

                chains.Add(binding);
            }

            return chains.ToArray();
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
            ArtConnectionPreview preview = binding.Preview;

            if (preview == null || preview.Asset == null || preview.Asset.Points == null)
                return;

            int count = preview.Asset.Points.Count;

            if (binding.LocalRotations == null || binding.LocalRotations.Length < count || binding.Positions.Length < count)
                return;

            float bend = clip.Evaluate(binding.Bend, normalized);
            Vector3 bendAxis = binding.Kind == ChainKind.Arm ? Vector3.down : Vector3.right;

            for (int i = 0; i < count; i++)
                binding.LocalRotations[i] = preview.Asset.Points[i].Rotation;

            if (count > HIP_POINT)
            {
                Quaternion swing = Quaternion.AngleAxis(clip.Evaluate(binding.Swing, normalized), Vector3.right);
                Quaternion drop = Quaternion.AngleAxis(clip.ArmHang * binding.HangSign, Vector3.forward);
                binding.LocalRotations[HIP_POINT] = swing * drop * binding.LocalRotations[HIP_POINT];
            }

            if (count > BEND_POINT)
                binding.LocalRotations[BEND_POINT] = binding.LocalRotations[BEND_POINT] * Quaternion.AngleAxis(bend, bendAxis);

            preview.Asset.CopyWorldPose(binding.LocalRotations, binding.Positions, binding.Rotations);
            preview.SetPose(binding.Positions, binding.Rotations, count);
        }

        private void PoseTail(ChainBinding binding, ArtMeshClip clip, float normalized)
        {
            ArtConnectionPreview preview = binding.Preview;

            if (preview == null || preview.Asset == null || preview.Asset.Points == null)
                return;

            int count = preview.Asset.Points.Count;

            if (binding.LocalRotations == null || binding.LocalRotations.Length < count || binding.RestDepth.Length < count)
                return;

            float last = count - 1;

            for (int i = 0; i < count; i++)
            {
                float along = last > 0f ? i / last : 0f;
                float weight = Mathf.Lerp(TAIL_ROOT_WEIGHT, 1f, along);
                float shifted = Mathf.Repeat(normalized - TAIL_LAG * along, 1f);
                float sway = clip.Evaluate(ArtMeshChannel.TailSway, shifted) * weight;
                binding.LocalRotations[i] = preview.Asset.Points[i].Rotation * Quaternion.AngleAxis(sway, Vector3.up);
            }

            preview.Asset.CopyWorldPose(binding.LocalRotations, binding.Positions, binding.Rotations);

            for (int i = 0; i < count; i++)
            {
                Vector3 position = binding.Positions[i];
                position.z = binding.RestDepth[i];
                binding.Positions[i] = position;
            }

            preview.SetPose(binding.Positions, binding.Rotations, count);
        }

        private void RestoreChains()
        {
            for (int i = 0; i < _chains.Length; i++)
            {
                if (_chains[i].Preview != null)
                    _chains[i].Preview.ClearPose();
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

        private void EnsureGesture()
        {
            ArtMeshPlayerGesture gesture = GetComponent<ArtMeshPlayerGesture>();

            if (gesture == null)
                gesture = gameObject.AddComponent<ArtMeshPlayerGesture>();

            gesture.Bind(this);
            gesture.hideFlags = HideFlags.HideAndDontSave;
        }

        private static ArtMeshViewBone ViewBoneOf(Transform form)
        {
            if (form == null)
                return null;

            return form.GetComponentInParent<ArtMeshViewBone>(true);
        }

        private static Transform ViewSpaceOf(Transform form)
        {
            if (form == null)
                return null;

            ArtFormsRenderer renderer = form.GetComponent<ArtFormsRenderer>();

            if (renderer == null)
                return null;

            return renderer.ViewSpace;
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

        private struct ChainBinding
        {
            public ArtConnectionPreview Preview;
            public Quaternion[] LocalRotations;
            public Vector3[] Positions;
            public Quaternion[] Rotations;
            public float[] RestDepth;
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

    /// <summary>Моргание после детали: деталь успевает вернуть частям позу ассета.</summary>
    [DefaultExecutionOrder(ArtMeshPlayer.GESTURE_ORDER)]
    internal sealed class ArtMeshPlayerGesture : MonoBehaviour
    {
        private ArtMeshPlayer _player;

        public void Bind(ArtMeshPlayer player)
        {
            _player = player;
        }

        private void LateUpdate()
        {
            if (_player == null)
                return;

            _player.ApplyGesture();
        }
    }
}
