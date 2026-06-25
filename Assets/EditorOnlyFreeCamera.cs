using UnityEngine;

public class EditorOnlyFreeCamera : MonoBehaviour
{
    public bool enableFreeCamera;
    public KeyCode toggleKey = KeyCode.F1;
    public float moveSpeed = 8f;
    public float fastMultiplier = 3f;
    public float lookSensitivity = 2f;
    public float scrollZoomSpeed = 12f;

    private CameraFollow cameraFollow;
    private float yaw;
    private float pitch;

    void Awake()
    {
        cameraFollow = GetComponent<CameraFollow>();
        Vector3 euler = transform.eulerAngles;
        yaw = euler.y;
        pitch = euler.x;
    }

    void Update()
    {
#if UNITY_EDITOR
        if (Input.GetKeyDown(toggleKey))
        {
            enableFreeCamera = !enableFreeCamera;

            if (cameraFollow != null)
            {
                cameraFollow.enabled = !enableFreeCamera;
            }

            Vector3 euler = transform.eulerAngles;
            yaw = euler.y;
            pitch = euler.x;
        }

        if (!enableFreeCamera)
        {
            return;
        }

        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * lookSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * lookSensitivity;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        float speed = moveSpeed * (Input.GetKey(KeyCode.LeftShift) ? fastMultiplier : 1f);
        Vector3 input = Vector3.zero;

        if (Input.GetKey(KeyCode.UpArrow))
        {
            input += transform.forward;
        }

        if (Input.GetKey(KeyCode.DownArrow))
        {
            input -= transform.forward;
        }

        if (Input.GetKey(KeyCode.RightArrow))
        {
            input += transform.right;
        }

        if (Input.GetKey(KeyCode.LeftArrow))
        {
            input -= transform.right;
        }

        if (Input.GetKey(KeyCode.E))
        {
            input += Vector3.up;
        }

        if (Input.GetKey(KeyCode.Q))
        {
            input += Vector3.down;
        }

        transform.position += input.normalized * speed * Time.unscaledDeltaTime;

        float scroll = Input.mouseScrollDelta.y;
        if (!Mathf.Approximately(scroll, 0f))
        {
            transform.position += transform.forward * scroll * scrollZoomSpeed * Time.unscaledDeltaTime;
        }
#endif
    }
}
