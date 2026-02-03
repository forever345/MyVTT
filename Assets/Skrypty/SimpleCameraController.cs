using UnityEngine;

public class SimpleCameraController : MonoBehaviour
{
    public float moveSpeed = 10f;
    public float lookSpeed = 2f;

    float yaw, pitch;
    bool controlling = false;

    void Update()
    {
        // start/stop kontroli kamery
        if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl))
        {
            controlling = true;
            yaw = transform.eulerAngles.y;
            pitch = transform.eulerAngles.x;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        if (Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl))
        {
            controlling = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (!controlling) return;

        // obrót myszk¹
        yaw += Input.GetAxis("Mouse X") * lookSpeed;
        pitch -= Input.GetAxis("Mouse Y") * lookSpeed;
        pitch = Mathf.Clamp(pitch, -80f, 80f);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        // ruch WSAD + spacja (góra) + shift (dó³)
        Vector3 dir = new Vector3(Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));
        Vector3 move = transform.TransformDirection(dir) * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.Space)) move += Vector3.up * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.LeftShift)) move += Vector3.down * moveSpeed * Time.deltaTime;

        transform.position += move;
    }
}