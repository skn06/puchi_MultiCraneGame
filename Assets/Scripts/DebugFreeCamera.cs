using UnityEngine;

public class DebugFreeCamera : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float fastMoveMultiplier = 3f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Header("Mouse Pan")]
    [SerializeField] private float panSensitivity = 20f;

    private const string ModeToggleButton = "JoyStick2BlackButton";
    private const string MiniHorizontalAxis = "JoyStick2MiniHorizontal";
    private const string MiniVerticalAxis = "JoyStick2MiniVertical";

    // Both debug cameras share the joystick mode.
    private static bool joystickPanMode;
    private static int lastToggleFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetJoystickMode()
    {
        joystickPanMode = false;
        lastToggleFrame = -1;
    }

    private float rotationX;
    private float rotationY;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        rotationX = angles.x;
        rotationY = angles.y;
    }

    private void Update()
    {
        if (lastToggleFrame != Time.frameCount && Input.GetButtonDown(ModeToggleButton))
        {
            joystickPanMode = !joystickPanMode;
            lastToggleFrame = Time.frameCount;
        }

        MoveCamera();
        RotateCamera();
    }

    // ↑/↓で前後移動し、左クリック中のマウス移動で上下左右に移動する。
    private void MoveCamera()
    {
        float speed = moveSpeed;

        if (Input.GetKey(KeyCode.LeftShift))
        {
            speed *= fastMoveMultiplier;
        }

        // ↑/↓で前後移動する。
        float forwardInput = 0f;

        if (Input.GetKey(KeyCode.UpArrow))
        {
            forwardInput += 1f;
        }

        if (Input.GetKey(KeyCode.DownArrow))
        {
            forwardInput -= 1f;
        }

        float miniVertical = Input.GetAxisRaw(MiniVerticalAxis);
        Vector3 direction = transform.forward * forwardInput;

        if (joystickPanMode)
        {
            float miniHorizontal = Input.GetAxisRaw(MiniHorizontalAxis);
            Vector2 panInput = Vector2.ClampMagnitude(new Vector2(miniHorizontal, miniVertical), 1f);
            direction += transform.right * panInput.x + transform.up * panInput.y;
        }
        else
        {
            direction = transform.forward * Mathf.Clamp(forwardInput + miniVertical, -1f, 1f);
        }

        transform.position += direction * speed * Time.deltaTime;

        // 左クリック中は、マウスの移動量に応じて上下左右に移動する。
        if (Input.GetMouseButton(0))
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            Vector3 pan =
                -transform.right * mouseX
                -transform.up * mouseY;

            transform.position +=
                pan * panSensitivity * Time.deltaTime;
        }
    }

    // 右クリック中だけマウス操作で視点を回転する。
    private void RotateCamera()
    {
        if (!Input.GetMouseButton(1)) return;

        rotationY += Input.GetAxis("Mouse X") * mouseSensitivity;
        rotationX -= Input.GetAxis("Mouse Y") * mouseSensitivity;

        rotationX = Mathf.Clamp(rotationX, -89f, 89f);

        transform.rotation = Quaternion.Euler(
            rotationX,
            rotationY,
            0f
        );
    }
}