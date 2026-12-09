using System;
using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Общее состояние окна: цель и то, что помнят вкладки между переключениями.</summary>
    [Serializable]
    public sealed class ArtConnectionEditorContext
    {
        [SerializeField] private ArtConnectionPreview _preview;
        [SerializeField] private int _segment;
        [SerializeField] private ArtConnectionPointMode _mode = ArtConnectionPointMode.Chain;
        [SerializeField] private int _point = 1;
        [SerializeField] private Vector3 _step = ArtConnectionAsset.DefaultStep;
        [SerializeField] private bool _radiusWhole = true;
        [SerializeField] private int _radiusFrom;
        [SerializeField] private int _radiusTo = 1;
        [SerializeField] private float _radiusStart = ArtConnectionAsset.DEFAULT_RADIUS;
        [SerializeField] private float _radiusEnd = ArtConnectionAsset.DEFAULT_RADIUS;

        public ArtConnectionPreview Preview
        {
            get { return _preview; }
        }

        public int Segment
        {
            get { return _segment; }
            set { _segment = value; }
        }

        public ArtConnectionPointMode Mode
        {
            get { return _mode; }
            set { _mode = value; }
        }

        public int Point
        {
            get { return _point; }
            set { _point = value; }
        }

        public Vector3 Step
        {
            get { return _step; }
            set { _step = value; }
        }

        public bool RadiusWhole
        {
            get { return _radiusWhole; }
            set { _radiusWhole = value; }
        }

        public int RadiusFrom
        {
            get { return _radiusFrom; }
            set { _radiusFrom = value; }
        }

        public int RadiusTo
        {
            get { return _radiusTo; }
            set { _radiusTo = value; }
        }

        public float RadiusStart
        {
            get { return _radiusStart; }
            set { _radiusStart = value; }
        }

        public float RadiusEnd
        {
            get { return _radiusEnd; }
            set { _radiusEnd = value; }
        }

        public void SetPreview(ArtConnectionPreview preview)
        {
            _preview = preview;
        }
    }
}
