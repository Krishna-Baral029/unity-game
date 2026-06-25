using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;

    public Vector3 localOffset = new Vector3(-0.02f, 7.88f, -5.54f);
    public Vector3 lookAtOffset = new Vector3(-0.16f, 4.56f, 2.01f);

    public float followSpeed = 8f;
    public float lookSpeed = 10f;

    void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 desiredPosition = target.position + target.TransformDirection(localOffset);
        Vector3 lookTarget = target.position + target.TransformDirection(lookAtOffset);

        transform.position = Vector3.Lerp(transform.position, desiredPosition, followSpeed * Time.deltaTime);

        Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
        transform.rotation = Quaternion.Lerp(transform.rotation, desiredRotation, lookSpeed * Time.deltaTime);
    }
}