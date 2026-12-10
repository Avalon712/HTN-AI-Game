using UnityEngine;

public sealed class SceneRoam : MonoBehaviour
{
    public float speed = 16f;
    public float fastSpeed = 42f;
    public float lookSensitivity = 2.2f;

    float _yaw;
    float _pitch;

    void Start()
    {
        Vector3 euler = transform.eulerAngles;
        _yaw = euler.y;
        _pitch = euler.x;
        if (_pitch > 180f)
        {
            _pitch -= 360f;
        }
    }

    void Update()
    {
        bool looking = Input.GetMouseButton(1);
        if (looking)
        {
            _yaw += Input.GetAxis("Mouse X") * lookSensitivity;
            _pitch -= Input.GetAxis("Mouse Y") * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (Cursor.lockState != CursorLockMode.None)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        speed = Mathf.Clamp(speed + Input.mouseScrollDelta.y * 1.5f, 4f, 80f);

        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.W))
        {
            move += Vector3.forward;
        }

        if (Input.GetKey(KeyCode.S))
        {
            move += Vector3.back;
        }

        if (Input.GetKey(KeyCode.A))
        {
            move += Vector3.left;
        }

        if (Input.GetKey(KeyCode.D))
        {
            move += Vector3.right;
        }

        if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Space))
        {
            move += Vector3.up;
        }

        if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C))
        {
            move += Vector3.down;
        }

        if (move.sqrMagnitude < 0.001f)
        {
            return;
        }

        float current = Input.GetKey(KeyCode.LeftShift) ? fastSpeed : speed;
        transform.position += transform.TransformDirection(move.normalized) * current * Time.deltaTime;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
