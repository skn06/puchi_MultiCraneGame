using UnityEngine;

public class DebugFreeCamera : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float fastMoveMultiplier = 3f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Header("Joystick Look")]
    [SerializeField, Min(0f)] private float joystickRotationSpeed = 60f;

    [Header("Mouse Pan")]
    [SerializeField] private float panSensitivity = 20f;

    private const string ModeToggleButton = "JoyStick2BlackButton";
    private const string MiniHorizontalAxis = "JoyStick2MiniHorizontal";
    private const string MiniVerticalAxis = "JoyStick2MiniVertical";

    // Both debug cameras share the joystick mode.
    private static bool joystickRotationMode;
    private static int lastToggleFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetJoystickMode()
    {
        joystickRotationMode = false;
        lastToggleFrame = -1;
    }

    private float rotationX;
    private float rotationY;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        rotationX = Mathf.DeltaAngle(0f, angles.x);
        rotationY = angles.y;
    }

    private void Update()
    {
        if (lastToggleFrame != Time.frameCount && Input.GetButtonDown(ModeToggleButton))
        {
            joystickRotationMode = !joystickRotationMode;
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

        Vector3 direction = transform.forward * forwardInput;
        if (!joystickRotationMode)
        {
            direction += transform.right * Input.GetAxisRaw(MiniHorizontalAxis);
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

    // 右ドラッグまたは回転モードのミニスティックで、その場で視点を回転する。
    private void RotateCamera()
    {
        Vector2 look = Vector2.zero;
        if (Input.GetMouseButton(1))
        {
            look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"))
                * mouseSensitivity;
        }

        if (joystickRotationMode)
        {
            look += new Vector2(Input.GetAxisRaw(MiniHorizontalAxis), Input.GetAxisRaw(MiniVerticalAxis))
                * (joystickRotationSpeed * Time.deltaTime);
        }

        if (look == Vector2.zero) return;

        rotationY += look.x;
        rotationX -= look.y;

        rotationX = Mathf.Clamp(rotationX, -89f, 89f);

        transform.rotation = Quaternion.Euler(
            rotationX,
            rotationY,
            0f
        );
    }
}