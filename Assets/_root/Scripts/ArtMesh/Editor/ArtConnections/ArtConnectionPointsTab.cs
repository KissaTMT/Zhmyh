using _root.Scripts.ArtMesh.Runtime.ArtConnections;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using _root.Scripts.ArtMesh.Authoring.ArtConnections;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Вкладка точек: список порядка, прокси, шаг и толщина.</summary>
    public sealed class ArtConnectionPointsTab : IArtConnectionTab
    {
        private const float ELEMENT_PADDING = 2f;
        private const float POINT_LABEL_WIDTH = 72f;
        private const int POINT_FIELD_LINES = 3;

        private static readonly string[] _modeNames = { "Isolated", "With Following" };

        private ReorderableList _pointsList;
        private ArtConnectionAsset _pointsAsset;
        private ArtConnectionEditorContext _context;
        private ArtConnectionPreview _preview;
        private Vector3[] _drawnPositions = new Vector3[0];
        private Quaternion[] _drawnRotations = new Quaternion[0];
        private Vector3 _editingEuler;
        private int _editingRotationIndex = -1;
        private int _syncedPoint = -1;
        private bool _isEditingRotation;

        public string Title
        {
            get { return "Points"; }
        }

        public void OnGUI(ArtConnectionEditorContext context)
        {
            ArtConnectionPreview preview = context.Preview;

            if (preview == null)
                return;

            if (preview.Space == null)
            {
                EditorGUILayout.HelpBox("Assign a space on the Connection tab. Points live in its axes.", MessageType.Warning);
                return;
            }

            if (preview.Asset == null)
            {
                EditorGUILayout.HelpBox("Create an asset on the Connection tab.", MessageType.Warning);
                return;
            }

            DrawMode(context);
            DrawPoints(context, preview);
            DrawStep(context, preview);
            DrawRadius(context, preview);
        }

        private void DrawMode(ArtConnectionEditorContext context)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mode", EditorStyles.boldLabel);
            int mode = GUILayout.Toolbar((int)context.Mode, _modeNames);

            if (mode != (int)context.Mode)
            {
                context.Mode = (ArtConnectionPointMode)mode;
                ArtConnectionProxy.SetMode(context.Mode);
            }

            if (context.Mode == ArtConnectionPointMode.Isolated)
                EditorGUILayout.HelpBox("Only the selected point moves and rotates. The others stay in place.", MessageType.None);
            else
                EditorGUILayout.HelpBox("A point is the root for every point after it. Their offset and rotation are measured from it.", MessageType.None);
        }

        private void DrawPoints(ArtConnectionEditorContext context, ArtConnectionPreview preview)
        {
            ArtConnectionAsset asset = preview.Asset;
            asset.EnsureData();
            _context = context;
            _preview = preview;

            if (_pointsList == null || _pointsAsset != asset)
                CreatePointsList(asset);

            EditorGUILayout.Space();
            int count = asset.Points.Count;
            ArtConnectionPoint[] orderBefore = new ArtConnectionPoint[count];
            Vector3[] worldPositions = new Vector3[count];
            Quaternion[] worldRotations = new Quaternion[count];

            for (int i = 0; i < count; i++)
                orderBefore[i] = asset.Points[i];

            asset.CopyWorldPose(worldPositions, worldRotations);
            _drawnPositions = worldPositions;
            _drawnRotations = worldRotations;
            _pointsList.elementHeight = PointElementHeight();

            if (_syncedPoint != context.Point)
            {
                _pointsList.index = Mathf.Clamp(context.Point, 0, count - 1);
                _syncedPoint = context.Point;
            }

            _pointsList.DoLayoutList();

            if (GUIUtility.hotControl == 0)
                _isEditingRotation = false;

            bool reordered = false;

            if (orderBefore.Length == asset.Points.Count)
            {
                for (int i = 0; i < orderBefore.Length; i++)
                {
                    if (orderBefore[i] == asset.Points[i])
                        continue;

                    reordered = true;
                    break;
                }
            }

            if (reordered)
                CommitReorder(preview, asset, orderBefore, worldPositions, worldRotations);

            int point = Mathf.Clamp(_pointsList.index, 0, asset.Points.Count - 1);

            if (context.Point != point)
                context.Point = point;

            if (reordered)
                ArtConnectionProxy.Select(context.Point);

            _syncedPoint = context.Point;
            EditorGUILayout.HelpBox("List order is the chain order. Proxies follow it, and the points stay in place.", MessageType.None);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Point Proxies"))
                ArtConnectionProxy.Create(preview, context.Mode);

            if (ArtConnectionProxy.IsActive && GUILayout.Button("Remove Proxies"))
                ArtConnectionProxy.Destroy();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Proxies are ordinary objects. Move and rotate them with the editor tools. A proxy's own scale is not saved. Size on the Connection tab scales the whole chain.", MessageType.None);
        }

        private void DrawStep(ArtConnectionEditorContext context, ArtConnectionPreview preview)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Step", EditorStyles.boldLabel);
            context.Step = EditorGUILayout.Vector3Field("Point To Point", context.Step);
            EditorGUILayout.HelpBox("The first point stays. Each following point's offset becomes this vector, in the previous point's axes.", MessageType.None);

            if (GUILayout.Button("Place Points By Step") == false)
                return;

            Undo.RecordObject(preview.Asset, "Space connection points");
            ArtConnectionEdits.ApplyStep(preview.Asset, context.Step);
            EditorUtility.SetDirty(preview.Asset);
            ArtConnectionProxy.Reposition();
            preview.Rebuild();
        }

        private void DrawRadius(ArtConnectionEditorContext context, ArtConnectionPreview preview)
        {
            ArtConnectionAsset asset = preview.Asset;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Thickness", EditorStyles.boldLabel);
            context.RadiusWhole = EditorGUILayout.Toggle("Whole Connection", context.RadiusWhole);
            int last = asset.Points.Count - 1;

            if (context.RadiusWhole == false)
            {
                context.RadiusFrom = EditorGUILayout.IntSlider("From Point", context.RadiusFrom, 0, last);
                context.RadiusTo = EditorGUILayout.IntSlider("To Point", context.RadiusTo, 0, last);
            }

            context.RadiusStart = Mathf.Max(0f, EditorGUILayout.FloatField("Start Radius", context.RadiusStart));
            context.RadiusEnd = Mathf.Max(0f, EditorGUILayout.FloatField("End Radius", context.RadiusEnd));
            EditorGUILayout.HelpBox("Radius runs from the first point of the span to the last. Smaller at the end narrows it, and larger at the end widens it.", MessageType.None);

            if (GUILayout.Button("Apply Radius") == false)
                return;

            int from = context.RadiusWhole ? 0 : context.RadiusFrom;
            int to = context.RadiusWhole ? last : context.RadiusTo;
            Undo.RecordObject(asset, "Grade connection radius");
            ArtConnectionEdits.ApplyRadiusSpan(asset, from, to, context.RadiusStart, context.RadiusEnd);
            EditorUtility.SetDirty(asset);
            preview.Rebuild();
        }

        private static void AddPoint(ArtConnectionEditorContext context, ArtConnectionPreview preview, ArtConnectionAsset asset)
        {
            Undo.RecordObject(asset, "Add connection point");
            ArtConnectionEdits.AddPoint(asset);
            EditorUtility.SetDirty(asset);
            context.Point = asset.Points.Count - 1;
            ArtConnectionProxy.Reposition();
            preview.Rebuild();
        }

        private static void RemovePoint(ArtConnectionEditorContext context, ArtConnectionPreview preview, ArtConnectionAsset asset, int index)
        {
            if (asset.Points.Count <= ArtConnectionAsset.MIN_POINTS)
                return;

            Undo.RecordObject(asset, "Remove connection point");
            ArtConnectionEdits.RemovePointAt(asset, index);
            EditorUtility.SetDirty(asset);
            context.Point = Mathf.Clamp(index, 0, asset.Points.Count - 1);
            ArtConnectionProxy.Reposition();
            preview.Rebuild();
        }

        private void CreatePointsList(ArtConnectionAsset asset)
        {
            _pointsAsset = asset;
            _pointsList = new ReorderableList(asset.Points, typeof(ArtConnectionPoint), true, true, true, true);
            _pointsList.elementHeight = PointElementHeight();
            _pointsList.drawHeaderCallback = DrawPointsHeader;
            _pointsList.drawElementCallback = DrawPointElement;
            _pointsList.onAddCallback = OnAddPoint;
            _pointsList.onRemoveCallback = OnRemovePoint;
            _pointsList.onCanRemoveCallback = CanRemovePoint;
            _syncedPoint = -1;
        }

        private void DrawPointsHeader(Rect rect)
        {
            EditorGUI.LabelField(rect, "Points");
        }

        private void DrawPointElement(Rect rect, int index, bool active, bool focused)
        {
            if (_preview == null || _preview.Asset == null || index < 0 || index >= _preview.Asset.Points.Count)
                return;

            ArtConnectionAsset asset = _preview.Asset;
            ArtConnectionPoint point = asset.Points[index];
            float line = EditorGUIUtility.singleLineHeight;
            bool wide = EditorGUIUtility.wideMode;
            EditorGUIUtility.wideMode = true;
            bool chain = _context == null || _context.Mode == ArtConnectionPointMode.Chain;
            bool hasWorld = index < _drawnPositions.Length && index < _drawnRotations.Length;
            Vector3 position = chain || hasWorld == false ? point.Position : _drawnPositions[index];
            Quaternion rotation = chain || hasWorld == false ? point.Rotation : _drawnRotations[index];
            string positionLabel = chain ? "Offset" : "Position";
            Rect labelRect = new Rect(rect.x, rect.y, POINT_LABEL_WIDTH, line);
            Rect radiusRect = new Rect(rect.x + POINT_LABEL_WIDTH, rect.y, rect.width - POINT_LABEL_WIDTH, line);
            Rect positionRect = new Rect(rect.x, rect.y + line, rect.width, line);
            Rect rotationRect = new Rect(rect.x, rect.y + line + line, rect.width, line);
            EditorGUI.LabelField(labelRect, "Point " + index);
            EditorGUI.BeginChangeCheck();
            float radius = EditorGUI.FloatField(radiusRect, "Radius", point.Radius);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(asset, "Connection radius");
                point.Radius = Mathf.Max(0f, radius);
                EditorUtility.SetDirty(asset);
                _preview.Rebuild();
            }

            EditorGUI.BeginChangeCheck();
            Vector3 editedPosition = EditorGUI.Vector3Field(positionRect, positionLabel, position);

            if (EditorGUI.EndChangeCheck())
            {
                position = editedPosition;
                ApplyPose(asset, index, position, rotation);
            }

            Vector3 euler = rotation.eulerAngles;

            if (_isEditingRotation && _editingRotationIndex == index)
                euler = _editingEuler;

            EditorGUI.BeginChangeCheck();
            Vector3 editedEuler = EditorGUI.Vector3Field(rotationRect, "Rotation", euler);

            if (EditorGUI.EndChangeCheck())
            {
                _isEditingRotation = true;
                _editingRotationIndex = index;
                _editingEuler = editedEuler;
                ApplyPose(asset, index, position, Quaternion.Euler(editedEuler));
            }

            EditorGUIUtility.wideMode = wide;
        }

        private static float PointElementHeight()
        {
            return EditorGUIUtility.singleLineHeight * POINT_FIELD_LINES + ELEMENT_PADDING;
        }

        private void ApplyPose(ArtConnectionAsset asset, int index, Vector3 position, Quaternion rotation)
        {
            Undo.RecordObject(asset, "Move connection point");

            if (_context != null && _context.Mode == ArtConnectionPointMode.Isolated)
            {
                int count = asset.Points.Count;
                Vector3[] positions = new Vector3[count];
                Quaternion[] rotations = new Quaternion[count];
                asset.CopyWorldPose(positions, rotations);
                positions[index] = position;
                rotations[index] = rotation;
                ArtConnectionEdits.ApplyWorldPose(asset, positions, rotations);
            }
            else
            {
                ArtConnectionPoint point = asset.Points[index];
                point.Position = position;
                point.Rotation = ArtConnectionPoint.NormalizeRotation(rotation);
            }

            EditorUtility.SetDirty(asset);
            ArtConnectionProxy.Reposition();

            if (_preview != null)
                _preview.Rebuild();

            SceneView.RepaintAll();
        }

        private void OnAddPoint(ReorderableList list)
        {
            if (_context == null || _preview == null || _preview.Asset == null)
                return;

            AddPoint(_context, _preview, _preview.Asset);
            list.index = _context.Point;
        }

        private void OnRemovePoint(ReorderableList list)
        {
            if (_context == null || _preview == null || _preview.Asset == null || list.index < 0)
                return;

            RemovePoint(_context, _preview, _preview.Asset, list.index);
            list.index = _context.Point;
        }

        private bool CanRemovePoint(ReorderableList list)
        {
            return _preview != null && _preview.Asset != null && _preview.Asset.Points.Count > ArtConnectionAsset.MIN_POINTS;
        }

        private static void CommitReorder(ArtConnectionPreview preview, ArtConnectionAsset asset, ArtConnectionPoint[] orderBefore, Vector3[] worldPositions, Quaternion[] worldRotations)
        {
            int count = asset.Points.Count;
            ArtConnectionPoint[] orderAfter = new ArtConnectionPoint[count];

            for (int i = 0; i < count; i++)
                orderAfter[i] = asset.Points[i];

            asset.Points.Clear();

            for (int i = 0; i < orderBefore.Length; i++)
                asset.Points.Add(orderBefore[i]);

            Undo.RecordObject(asset, "Reorder connection point");
            asset.Points.Clear();

            for (int i = 0; i < orderAfter.Length; i++)
                asset.Points.Add(orderAfter[i]);

            ArtConnectionEdits.ApplyPointOrder(asset, orderBefore, worldPositions, worldRotations);
            EditorUtility.SetDirty(asset);
            ArtConnectionProxy.Adopt(orderBefore, asset);
            preview.Rebuild();
            SceneView.RepaintAll();
        }
    }
}
