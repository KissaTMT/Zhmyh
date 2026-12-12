using UnityEngine;

namespace Components
{
    public static class BarkPose
    {
        private const float FLAT_UP_SQR = 0.04f;
        private const float AXIS_EPSILON_SQR = 0.0001f;

        public static Vector3 HeadDirection(Vector3 normal, Vector3 cameraForward)
        {
            Vector3 head = Vector3.ProjectOnPlane(Vector3.up, normal);

            if (head.sqrMagnitude < FLAT_UP_SQR)
                head = Vector3.ProjectOnPlane(cameraForward, normal);

            if (head.sqrMagnitude < AXIS_EPSILON_SQR)
                head = Vector3.ProjectOnPlane(Vector3.forward, normal);

            if (head.sqrMagnitude < AXIS_EPSILON_SQR)
                return Vector3.up;

            return head.normalized;
        }

        public static Quaternion Climb(Vector3 lookLocal, Vector3 normal, Vector3 cameraForward)
        {
            return Align(lookLocal, -normal, HeadDirection(normal, cameraForward));
        }

        public static Quaternion Hang(Vector3 lookLocal, Vector3 alongBranch)
        {
            Vector3 face = Vector3.ProjectOnPlane(alongBranch, Vector3.up);

            if (face.sqrMagnitude < AXIS_EPSILON_SQR)
                face = Vector3.forward;

            return Align(lookLocal, face, Vector3.down);
        }

        public static Quaternion Align(Vector3 lookLocal, Vector3 faceWorld, Vector3 headWorld)
        {
            Vector3 face = faceWorld.sqrMagnitude < AXIS_EPSILON_SQR ? Vector3.forward : faceWorld.normalized;
            Vector3 head = Vector3.ProjectOnPlane(headWorld, face);

            if (head.sqrMagnitude < AXIS_EPSILON_SQR)
                head = Vector3.ProjectOnPlane(Vector3.up, face);

            if (head.sqrMagnitude < AXIS_EPSILON_SQR)
                head = Vector3.ProjectOnPlane(Vector3.right, face);

            head.Normalize();

            Vector3 look = lookLocal.sqrMagnitude < AXIS_EPSILON_SQR ? Vector3.forward : lookLocal.normalized;
            Quaternion basis = Quaternion.LookRotation(look, Vector3.up);
            Quaternion desired = Quaternion.LookRotation(face, head);
            return desired * Quaternion.Inverse(basis);
        }
    }
}
