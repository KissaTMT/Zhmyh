using UnityEngine;

public class Arrow : MonoBehaviour
{
    private const float DIRECTION_EPSILON_SQR = 0.0001f;

    public void Show(Vector3 position, Vector3 velocity)
    {
        transform.position = position;

        if (velocity.sqrMagnitude <= DIRECTION_EPSILON_SQR)
            return;

        transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
    }
}
