using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Передаёт маску в материалы деталей: многоугольник силуэта, матрицу «мир → оси ArtForms-детали», отступ.
    /// Единственная ответственность: запись в MaterialPropertyBlock рендереров. Шейдер: ArtDetails/MaskedUnlit.
    /// </summary>
    public sealed class ArtDetailMaskBinder
    {
        private const int POINTS_PER_VECTOR = 2;

        private static readonly int _idOn = Shader.PropertyToID("_MaskOn");
        private static readonly int _idCount = Shader.PropertyToID("_MaskCount");
        private static readonly int _idInset = Shader.PropertyToID("_MaskInset");
        private static readonly int _idMatrix = Shader.PropertyToID("_PartWorldToLocal");
        private static readonly int _idPoly = Shader.PropertyToID("_MaskPoly");

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector4[] _packed = new Vector4[SilhouetteCalculator.MAX_POINTS / POINTS_PER_VECTOR];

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
                // две точки в одном Vector4: чётная = xy, нечётная = zw
                for (int i = 0; i < count; i++)
                {
                    Vector4 packedValue = _packed[i >> 1];

                    if ((i & 1) == 0)
                    {
                        packedValue.x = points[i].x;
                        packedValue.y = points[i].y;
                    }
                    else
                    {
                        packedValue.z = points[i].x;
                        packedValue.w = points[i].y;
                    }

                    _packed[i >> 1] = packedValue;
                }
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
