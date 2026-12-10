using UnityEngine;

public class DebugFreeCamera : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Header("Joystick Look")]
    [SerializeField] private bool joystickEnabled = false;

    [SerializeField, Min(0f)]
    private float joystickRotationSpeed = 60f;

    [Header("Mouse Pan")]
    [SerializeField] private float panSensitivity = 20f;

    private const string ModeToggleButton =
        "JoyStick2BlackButton";

    private const string MiniHorizontalAxis =
        "JoyStick2MiniHorizontal";

    private const string MiniVerticalAxis =
        "JoyStick2MiniVertical";

    private static bool joystickRotationMode;
    private static int lastToggleFrame;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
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
        if (joystickEnabled &&
            lastToggleFrame != Time.frameCount &&
            Input.GetButtonDown(ModeToggleButton))
        {
            joystickRotationMode = !joystickRotationMode;
            lastToggleFrame = Time.frameCount;
        }

        MoveCamera();
        RotateCamera();
    }

    private void MoveCamera()
    {
        // Z・Xで前後移動する。
        float forwardInput = 0f;

        if (Input.GetKey(KeyCode.Z))
            forwardInput += 1f;

        if (Input.GetKey(KeyCode.X))
            forwardInput -= 1f;

        Vector3 direction =
            transform.forward * forwardInput;

        if (joystickEnabled && !joystickRotationMode)
        {
            direction += transform.right *
                Input.GetAxisRaw(MiniHorizontalAxis);
        }

        transform.position +=
            direction * moveSpeed * Time.deltaTime;

        // 左ドラッグで上下左右へ移動する。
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

    private void RotateCamera()
    {
        Vector2 look = Vector2.zero;

        // 右ドラッグで視点を回転する。
        if (Input.GetMouseButton(1))
        {
            look = new Vector2(
                Input.GetAxis("Mouse X"),
                Input.GetAxis("Mouse Y"))
                * mouseSensitivity;
        }

        if (joystickEnabled && joystickRotationMode)
        {
            look += new Vector2(
                Input.GetAxisRaw(MiniHorizontalAxis),
                Input.GetAxisRaw(MiniVerticalAxis))
                * (joystickRotationSpeed * Time.deltaTime);
        }

        if (look == Vector2.zero) return;

        rotationY += look.x;
        rotationX -= look.y;

        rotationX = Mathf.Clamp(
            rotationX, -89f, 89f);

        transform.rotation = Quaternion.Euler(
            rotationX,
            rotationY,
            0f);
    }
}