using System.Collections.Generic;
using UnityEngine;
using _root.Scripts.ArtMesh.Runtime;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Передаёт маску в материалы деталей: многоугольник силуэта, матрицу «объект рендерера → оси формы», отступ.
    /// Единственная ответственность: запись в MaterialPropertyBlock рендереров. Шейдер: ArtDetailsLit.
    /// </summary>
    public sealed class ArtDetailMaskBinder
    {
        public const int MAX_POINTS = ArtMeshLimits.MASK_POINTS;

        private const int POINTS_PER_VECTOR = 2;
        private const int HASH_PRIME = 31;
        private const float QUANTIZE = 10000f;
        private const float MATRIX_EPSILON = 0.0000001f;
        private const int MATRIX_COLUMNS = 4;

        private static readonly int _idOn = Shader.PropertyToID("_MaskOn");
        private static readonly int _idCount = Shader.PropertyToID("_MaskCount");
        private static readonly int _idInset = Shader.PropertyToID("_MaskInset");
        private static readonly int _idMatrix = Shader.PropertyToID("_PartToForm");
        private static readonly int _idPoly = Shader.PropertyToID("_MaskPoly");

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector4[] _packed = new Vector4[MAX_POINTS / POINTS_PER_VECTOR];
        private readonly Dictionary<int, Applied> _applied = new Dictionary<int, Applied>();
        private int _packedGeneration = int.MinValue;
        private int _packedCount = -1;

        public void Apply(Renderer[] renderers, Vector2[] points, int count, Transform form, ArtDetailMaskSettings settings)
        {
            Apply(renderers, points, count, form, settings, int.MinValue);
        }

        public void Apply(Renderer[] renderers, Vector2[] points, int count, Transform form, ArtDetailMaskSettings settings, int generation)
        {
            if (renderers == null || renderers.Length == 0)
                return;

            bool on = settings != null && settings.Enabled && points != null && count >= SilhouetteCalculator.MIN_POINTS && form != null;

            if (on)
            {
                if (_packedGeneration != generation || _packedCount < 0)
                {
                    Pack(points, count, out count);
                    _packedGeneration = generation;
                    _packedCount = count;
                }
                else
                    count = _packedCount;
            }

            float inset = on ? settings.Inset : 0f;
            int polyStamp = on ? PolyStamp(count) : 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer == null)
                    continue;

                Matrix4x4 partToForm = on ? ArtDetailFormFrame.PartToForm(renderer.transform, form) : Matrix4x4.identity;

                if (AlreadyApplied(renderer, on, count, inset, partToForm, polyStamp))
                    continue;

                renderer.GetPropertyBlock(_block);
                _block.SetFloat(_idOn, on ? 1f : 0f);

                if (on)
                {
                    _block.SetFloat(_idCount, count);
                    _block.SetFloat(_idInset, inset);
                    _block.SetMatrix(_idMatrix, partToForm);
                    _block.SetVectorArray(_idPoly, _packed);
                }

                renderer.SetPropertyBlock(_block);
                Remember(renderer, on, count, inset, partToForm, polyStamp);
            }
        }

        public void Apply(Renderer[] renderers, Vector2[] points, int count, Matrix4x4 worldToLocal, ArtDetailMaskSettings settings)
        {
            Apply(renderers, points, count, worldToLocal, true, settings);
        }

        private void Apply(Renderer[] renderers, Vector2[] points, int count, Matrix4x4 worldToLocal, bool hasFrame, ArtDetailMaskSettings settings)
        {
            if (renderers == null || renderers.Length == 0)
                return;

            bool on = settings != null && settings.Enabled && points != null && count >= SilhouetteCalculator.MIN_POINTS && hasFrame;

            if (on)
                Pack(points, count, out count);

            float inset = on ? settings.Inset : 0f;
            int polyStamp = on ? PolyStamp(count) : 0;

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;

                if (AlreadyApplied(renderer, on, count, inset, worldToLocal, polyStamp))
                    continue;

                renderer.GetPropertyBlock(_block);
                _block.SetFloat(_idOn, on ? 1f : 0f);

                if (on)
                {
                    _block.SetFloat(_idCount, count);
                    _block.SetFloat(_idInset, inset);
                    _block.SetMatrix(_idMatrix, worldToLocal);
                    _block.SetVectorArray(_idPoly, _packed);
                }

                renderer.SetPropertyBlock(_block);
                Remember(renderer, on, count, inset, worldToLocal, polyStamp);
            }
        }

        private void Pack(Vector2[] points, int count, out int used)
        {
            int sourceCount = count;
            used = sourceCount;

            if (used > MAX_POINTS)
                used = MAX_POINTS;

            for (int packedIndex = 0; packedIndex < _packed.Length; packedIndex++)
                _packed[packedIndex] = Vector4.zero;

            for (int i = 0; i < used; i++)
            {
                int source = used == sourceCount ? i : i * sourceCount / used;
                Vector2 point = points[source];
                Vector4 packedValue = _packed[i >> 1];

                if ((i & 1) == 0)
                {
                    packedValue.x = point.x;
                    packedValue.y = point.y;
                }
                else
                {
                    packedValue.z = point.x;
                    packedValue.w = point.y;
                }

                _packed[i >> 1] = packedValue;
            }
        }

        private bool AlreadyApplied(Renderer renderer, bool on, int count, float inset, Matrix4x4 worldToLocal, int polyStamp)
        {
            Applied applied;

            if (_applied.TryGetValue(renderer.GetInstanceID(), out applied) == false || applied.Ready == false)
                return false;

            if (applied.On != on)
                return false;

            if (on == false)
                return true;

            if (applied.Count != count || applied.PolyStamp != polyStamp)
                return false;

            if (Mathf.Abs(applied.Inset - inset) > 1f / QUANTIZE)
                return false;

            return SameMatrix(applied.Matrix, worldToLocal);
        }

        private void Remember(Renderer renderer, bool on, int count, float inset, Matrix4x4 worldToLocal, int polyStamp)
        {
            int id = renderer.GetInstanceID();
            Applied applied;

            if (_applied.TryGetValue(id, out applied) == false)
            {
                applied = new Applied();
                _applied[id] = applied;
            }

            applied.On = on;
            applied.Count = count;
            applied.Inset = inset;
            applied.Matrix = worldToLocal;
            applied.PolyStamp = polyStamp;
            applied.Ready = true;
        }

        private int PolyStamp(int count)
        {
            int stamp = count;
            int used = (count + POINTS_PER_VECTOR - 1) / POINTS_PER_VECTOR;

            for (int i = 0; i < used && i < _packed.Length; i++)
            {
                Vector4 packed = _packed[i];
                stamp = HashFloat(stamp, packed.x);
                stamp = HashFloat(stamp, packed.y);
                stamp = HashFloat(stamp, packed.z);
                stamp = HashFloat(stamp, packed.w);
            }

            return stamp;
        }

        private static int HashFloat(int hash, float value)
        {
            return hash * HASH_PRIME + Mathf.RoundToInt(value * QUANTIZE);
        }

        private static bool SameMatrix(Matrix4x4 current, Matrix4x4 previous)
        {
            for (int column = 0; column < MATRIX_COLUMNS; column++)
            {
                Vector4 delta = current.GetColumn(column) - previous.GetColumn(column);

                if (delta.sqrMagnitude > MATRIX_EPSILON)
                    return false;
            }

            return true;
        }

        private sealed class Applied
        {
            public bool On;
            public int Count;
            public float Inset;
            public Matrix4x4 Matrix;
            public int PolyStamp;
            public bool Ready;
        }
    }
}
