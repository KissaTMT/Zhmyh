using System;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Contour
{
    /// <summary>Кэширует контур спрайта (извлечение дорогое), в том числе неудачу. Единственная ответственность: выдать контур по спрайту.</summary>
    public sealed class ContourProvider
    {
        private const int MIRROR_STAMP = 2;

        private Contour _cached;
        private int _stamp;
        private int _failStamp = int.MinValue;
        private string _failError;

        public void Invalidate()
        {
            _cached = null;
            _failStamp = int.MinValue;
        }

        public Contour Get(Sprite sprite, bool mirror, float alphaThreshold, bool force, out string error)
        {
            error = null;

            if (sprite == null)
            {
                error = "Assign a contour sample sprite.";
                return null;
            }

            int stamp = sprite.GetInstanceID() * MIRROR_STAMP + (mirror ? 1 : 0);

            if (force == false)
            {
                if (_cached != null && _stamp == stamp)
                    return _cached;

                if (_failStamp == stamp)
                {
                    error = _failError;
                    return null;
                }
            }

            Contour contour;

            try
            {
                contour = ContourExtractor.Extract(sprite, alphaThreshold);
            }
            catch (Exception exception)
            {
                _failStamp = stamp;
                _failError = exception.Message;
                error = _failError;
                return null;
            }

            if (contour == null)
            {
                _failStamp = stamp;
                _failError = "No contour was found in the sprite (empty alpha?).";
                error = _failError;
                return null;
            }

            if (mirror)
                contour = contour.Mirrored();

            _cached = contour;
            _stamp = stamp;
            _failStamp = int.MinValue;
            return contour;
        }
    }
}
