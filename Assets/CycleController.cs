using UnityEngine;

public class CycleController : MonoBehaviour
{
    public float speed = 10f;
    public float acceleration = 5f;
    public float deceleration = 7f;
    public float turnSpeed = 100f;
    public Transform visual;
    public float leanAngle = 22f;
    public float leanSpeed = 8f;

    public float CurrentSpeed { get; private set; }

    void Update()
    {
        if (Cycleselectionbuttons.IsLobbyActive)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        float moveInput = Input.GetAxis("Vertical");
        float targetSpeed = moveInput * speed;
        float speedChange = Mathf.Abs(targetSpeed) > Mathf.Abs(CurrentSpeed) ? acceleration : deceleration;
        CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, targetSpeed, speedChange * Time.deltaTime);

        float move = CurrentSpeed * Time.deltaTime;
        float turnInput = Input.GetAxis("Horizontal");
        float turn = turnInput * turnSpeed * Time.deltaTime;

        transform.Translate(0, 0, move);
        transform.Rotate(0, turn, 0);

        if (visual != null)
        {
            Quaternion targetLean = Quaternion.Euler(0f, 0f, -turnInput * leanAngle);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, targetLean, leanSpeed * Time.deltaTime);
        }
    }
}
