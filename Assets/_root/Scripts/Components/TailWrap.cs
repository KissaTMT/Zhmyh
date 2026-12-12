using UnityEngine;

namespace Components
{
    /// <summary>
    /// Прямой хвост до бока ветки. Кончик обходит верх и спускается с другой стороны.
    /// </summary>
    public static class TailWrap
    {
        private const float AXIS_EPSILON_SQR = 0.0001f;
        private const float LENGTH_EPSILON = 0.0001f;
        private const float MIN_RADIUS = 0.001f;
        private const float MAX_STRETCH = 1.5f;
        private const float SIDE_ANGLE = 1.57079637f;
        private const float WRAP_TURN = 3.14159274f;

        public static bool TryGrip(Vector3 near, Vector3 axisOrigin, Vector3 axisDirection, float radius, out Vector3 grip, out Vector3 up)
        {
            grip = Vector3.zero;
            up = Vector3.up;
            Frame frame;

            if (TryFrame(near, axisOrigin, axisDirection, radius, out frame) == false)
                return false;

            grip = frame.Tangent;
            up = frame.Top;
            return true;
        }

        public static bool TryFill(
            Vector3 rootPosition,
            Quaternion rootRotation,
            Vector3 axisOrigin,
            Vector3 axisDirection,
            float gripRadius,
            float[] segmentLengths,
            Vector3[] positions,
            Quaternion[] rotations)
        {
            int count = positions != null ? positions.Length : 0;

            if (count < 2 || rotations == null || rotations.Length < count || segmentLengths == null || segmentLengths.Length < count - 1)
                return false;

            Frame frame;

            if (TryFrame(rootPosition, axisOrigin, axisDirection, gripRadius, out frame) == false)
                return false;

            float lead = Vector3.Distance(rootPosition, frame.Tangent);
            float arc = WRAP_TURN * frame.Radius;
            float tailLength = TailLength(segmentLengths, count - 1);

            if (tailLength < LENGTH_EPSILON)
                return false;

            float pathLength = lead + arc;
            float stretch = 1f;

            if (pathLength > tailLength)
                stretch = Mathf.Min(pathLength / tailLength, MAX_STRETCH);

            positions[0] = rootPosition;
            rotations[0] = rootRotation;
            float traveled = 0f;

            for (int i = 1; i < count; i++)
            {
                float step = segmentLengths[i - 1];

                if (step < 0f)
                    step = 0f;

                traveled += step * stretch;
                Vector3 tangent;
                positions[i] = PointAt(traveled, lead, arc, rootPosition, frame, out tangent);
                rotations[i] = Look(tangent, positions[i], frame.AxisPoint, frame.Axis);
            }

            return true;
        }

        private static bool TryFrame(Vector3 near, Vector3 axisOrigin, Vector3 axisDirection, float radius, out Frame frame)
        {
            frame = new Frame();

            if (radius < MIN_RADIUS)
                return false;

            Vector3 axis = axisDirection.sqrMagnitude < AXIS_EPSILON_SQR ? Vector3.up : axisDirection.normalized;
            Vector3 top = Vector3.ProjectOnPlane(Vector3.up, axis);

            if (top.sqrMagnitude < AXIS_EPSILON_SQR)
                return false;

            top.Normalize();
            Vector3 side = Vector3.Cross(axis, top);
            side.Normalize();
            float along = Vector3.Dot(near - axisOrigin, axis);
            Vector3 axisPoint = axisOrigin + axis * along;
            frame.Axis = axis;
            frame.AxisPoint = axisPoint;
            frame.Top = top;
            frame.Side = side;
            frame.Radius = radius;
            frame.Tangent = axisPoint + side * radius;
            return true;
        }

        private static float TailLength(float[] segmentLengths, int count)
        {
            float length = 0f;

            for (int i = 0; i < count; i++)
            {
                float step = segmentLengths[i];

                if (step > 0f)
                    length += step;
            }

            return length;
        }

        private static Vector3 PointAt(float distance, float lead, float arc, Vector3 root, Frame frame, out Vector3 tangent)
        {
            if (distance <= lead)
            {
                tangent = frame.Tangent - root;

                if (lead < LENGTH_EPSILON)
                    return frame.Tangent;

                return Vector3.Lerp(root, frame.Tangent, distance / lead);
            }

            float alongArc = distance - lead;

            if (alongArc >= arc)
            {
                Vector3 end = ArcPoint(arc, frame);
                tangent = ArcTangent(arc, frame);
                return end + tangent * (alongArc - arc);
            }

            tangent = ArcTangent(alongArc, frame);
            return ArcPoint(alongArc, frame);
        }

        private static Vector3 ArcPoint(float alongArc, Frame frame)
        {
            float angle = SIDE_ANGLE - alongArc / frame.Radius;
            return frame.AxisPoint + (frame.Top * Mathf.Cos(angle) + frame.Side * Mathf.Sin(angle)) * frame.Radius;
        }

        private static Vector3 ArcTangent(float alongArc, Frame frame)
        {
            float angle = SIDE_ANGLE - alongArc / frame.Radius;
            return frame.Top * Mathf.Sin(angle) - frame.Side * Mathf.Cos(angle);
        }

        private static Quaternion Look(Vector3 tangent, Vector3 position, Vector3 axisPoint, Vector3 axis)
        {
            if (tangent.sqrMagnitude < AXIS_EPSILON_SQR)
                tangent = Vector3.Cross(axis, Vector3.up);

            if (tangent.sqrMagnitude < AXIS_EPSILON_SQR)
                tangent = Vector3.forward;

            tangent.Normalize();
            Vector3 outward = Vector3.ProjectOnPlane(position - axisPoint, tangent);

            if (outward.sqrMagnitude < AXIS_EPSILON_SQR)
                outward = Vector3.ProjectOnPlane(axis, tangent);

            if (outward.sqrMagnitude < AXIS_EPSILON_SQR)
                outward = Vector3.up;

            return Quaternion.LookRotation(tangent, outward.normalized);
        }

        private struct Frame
        {
            public Vector3 Axis;
            public Vector3 AxisPoint;
            public Vector3 Top;
            public Vector3 Side;
            public Vector3 Tangent;
            public float Radius;
        }
    }
}
