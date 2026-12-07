using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Передаёт маску в материалы деталей: многоугольник силуэта, матрицу «мир → оси ArtForms-детали», отступ.
    /// Единственная ответственность: запись в MaterialPropertyBlock рендереров. Шейдер: ArtDetails/MaskedUnlit.
    /// </summary>
    public sealed class ArtDetailMaskBinder
    {
        public const int MAX_POINTS = 32;

        private const int POINTS_PER_VECTOR = 2;

        private static readonly int _idOn = Shader.PropertyToID("_MaskOn");
        private static readonly int _idCount = Shader.PropertyToID("_MaskCount");
        private static readonly int _idInset = Shader.PropertyToID("_MaskInset");
        private static readonly int _idMatrix = Shader.PropertyToID("_PartWorldToLocal");
        private static readonly int _idPoly = Shader.PropertyToID("_MaskPoly");

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector4[] _packed = new Vector4[MAX_POINTS / POINTS_PER_VECTOR];

        public void Apply(Renderer[] renderers, Vector2[] points, int count, Transform part, ArtDetailMaskSettings settings)
        {
            Matrix4x4 worldToLocal = part != null ? part.worldToLocalMatrix : Matrix4x4.identity;
            Apply(renderers, points, count, worldToLocal, part != null, settings);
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
            {
                int sourceCount = count;
                int used = sourceCount;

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

                count = used;
            }

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(_block);
                _block.SetFloat(_idOn, on ? 1f : 0f);

                if (on)
                {
                    _block.SetFloat(_idCount, count);
                    _block.SetFloat(_idInset, settings.Inset);
                    _block.SetMatrix(_idMatrix, worldToLocal);
                    _block.SetVectorArray(_idPoly, _packed);
                }

                renderer.SetPropertyBlock(_block);
            }
        }
    }
}
