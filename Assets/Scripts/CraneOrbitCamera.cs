
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CraneOrbitCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("球面カメラの回転中心")]
    [SerializeField] private Transform orbitCenter;

    [Header("Orbit Settings")]
    [SerializeField, Min(0.01f)]
    private float radius = 10f;

    [SerializeField, Min(0f)]
    private float horizontalSpeed = 60f;

    [SerializeField, Min(0f)]
    private float verticalSpeed = 45f;

    [Header("Initial Angles")]
    [SerializeField] private float initialYaw = 0f;
    [SerializeField] private float initialPitch = 20f;

    [Header("Horizontal Limits")]
    [Tooltip("初期水平角度からの回転範囲の下限")]
    [SerializeField, Range(-180f, 0f)]
    private float minYawOffset = -60f;

    [Tooltip("初期水平角度からの回転範囲の上限")]
    [SerializeField, Range(0f, 180f)]
    private float maxYawOffset = 60f;

    [Header("Vertical Limits")]
    [SerializeField, Range(-89f, 89f)]
    private float minPitch = -10f;

    [SerializeField, Range(-89f, 89f)]
    private float maxPitch = 75f;

    [Header("Keyboard Input")]
    [SerializeField] private bool keyboardEnabled = true;

    [SerializeField] private KeyCode leftKey = KeyCode.LeftArrow;
    [SerializeField] private KeyCode rightKey = KeyCode.RightArrow;
    [SerializeField] private KeyCode upKey = KeyCode.UpArrow;
    [SerializeField] private KeyCode downKey = KeyCode.DownArrow;
    [SerializeField] private KeyCode resetKey = KeyCode.P;

    [Header("Joystick Input")]
    [SerializeField] private bool joystickEnabled;
    [SerializeField] private string joystickHorizontalAxis;
    [SerializeField] private string joystickVerticalAxis;
    [SerializeField] private string joystickResetButton;

    private CraneOperationManager inputSource;

    [Header("Auto Return On Descent")]

    [SerializeField]
    private bool autoReturnOnDescent = true;

    [SerializeField, Min(0f)]
    private float autoReturnDuration = 1.5f;

    [Tooltip("降下時の自動復帰先の水平角度")]
    [SerializeField]
    private float autoReturnYaw = 0f;

    [Tooltip("降下時の自動復帰先の垂直角度")]
    [SerializeField, Range(-89f, 89f)]
    private float autoReturnPitch = 25f;

    [Tooltip("降下時の自動復帰先の回転半径")]
    [SerializeField, Min(0.01f)]
    private float autoReturnRadius = 20f;

    private float currentRadius;
    private float autoReturnStartRadius;    

    private bool autoReturning;
    private bool homeReturnFollowing;
    private float autoReturnElapsed;
    private float autoReturnStartYaw;
    private float autoReturnStartPitch;

    public bool IsAutoReturning => autoReturning;

    private float yaw;
    private float pitch;

    private void Start()
    {
        ResetView();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (autoReturning)
        {
            if (!homeReturnFollowing)
                UpdateAutoReturn();
            return;
        }

        bool usesJoystick = inputSource != null && inputSource.UsesJoystick;
        bool readKeyboard = keyboardEnabled && !usesJoystick;
        bool readJoystick = CanReadJoystick;

        bool keyboardReset = readKeyboard && Input.GetKeyDown(resetKey);
        bool joystickReset = readJoystick &&
            !string.IsNullOrWhiteSpace(joystickResetButton) &&
            Input.GetButtonDown(joystickResetButton);

        if (keyboardReset || joystickReset)
        {
            ResetView();
            return;
        }

        float horizontal = 0f;
        float vertical = 0f;

        if (readKeyboard)
        {
            horizontal = (Input.GetKey(rightKey) ? 1f : 0f)
                - (Input.GetKey(leftKey) ? 1f : 0f);
            vertical = (Input.GetKey(upKey) ? 1f : 0f)
                - (Input.GetKey(downKey) ? 1f : 0f);
        }

        if (readJoystick)
        {
            horizontal += ReadJoystickAxis(joystickHorizontalAxis);
            vertical += ReadJoystickAxis(joystickVerticalAxis);
        }

        Orbit(Mathf.Clamp(horizontal, -1f, 1f), Mathf.Clamp(vertical, -1f, 1f));
    }

    private bool CanReadJoystick => isActiveAndEnabled && joystickEnabled &&
        (inputSource == null || (inputSource.isActiveAndEnabled && inputSource.UsesJoystick));

    public bool HasJoystickInput()
    {
        return CanReadJoystick &&
            (ReadJoystickAxis(joystickHorizontalAxis) != 0f ||
             ReadJoystickAxis(joystickVerticalAxis) != 0f ||
             (!string.IsNullOrWhiteSpace(joystickResetButton) && Input.GetButton(joystickResetButton)));
    }

    private static float ReadJoystickAxis(string axisName)
    {
        return string.IsNullOrWhiteSpace(axisName) ? 0f : Input.GetAxisRaw(axisName);
    }

    // 外部のコントローラ入力からも呼び出せる。
    public void Orbit(float horizontal, float vertical)
    {
        if (autoReturning) return;

        yaw -= horizontal * horizontalSpeed * Time.deltaTime;

        yaw = Mathf.Clamp(
            yaw,
            initialYaw + minYawOffset,
            initialYaw + maxYawOffset
        );

        pitch += vertical * verticalSpeed * Time.deltaTime;

        pitch = Mathf.Clamp(
            pitch,
            minPitch,
            maxPitch
        );
    }

    public void ResetView()
    {
        autoReturning = false;
        homeReturnFollowing = false;

        yaw = initialYaw;

        pitch = Mathf.Clamp(
            initialPitch,
            minPitch,
            maxPitch
        );

        currentRadius = radius;

        ApplyCameraPosition();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying)
        {
            ResetView();
            return;
        }

        ApplyCameraPosition();
    }

    public void FollowHomeReturn(float progress)
    {
        if (!homeReturnFollowing)
        {
            autoReturnStartYaw = yaw;
            autoReturnStartPitch = pitch;
            autoReturnStartRadius = currentRadius;

            homeReturnFollowing = true;
            autoReturning = true;
        }

        float t = Mathf.Clamp01(progress);
        float smoothT = Mathf.SmoothStep(0f, 1f, t);

        yaw = Mathf.Lerp(
            autoReturnStartYaw,
            initialYaw,
            smoothT);

        pitch = Mathf.Lerp(
            autoReturnStartPitch,
            Mathf.Clamp(initialPitch, minPitch, maxPitch),
            smoothT);

        currentRadius = Mathf.Lerp(
            autoReturnStartRadius,
            radius,
            smoothT);

        if (t >= 1f)
            ResetView();
    }

    public void BeginAutoReturn()
    {
        if (!autoReturnOnDescent || autoReturning)
            return;

        float targetYaw = Mathf.Clamp(
            autoReturnYaw,
            initialYaw + minYawOffset,
            initialYaw + maxYawOffset);

        float targetPitch = Mathf.Clamp(
            autoReturnPitch,
            minPitch,
            maxPitch);

        float targetRadius = Mathf.Max(
            0.01f, autoReturnRadius);

        if (autoReturnDuration <= 0f ||
            (Mathf.Approximately(yaw, targetYaw) &&
             Mathf.Approximately(pitch, targetPitch) &&
             Mathf.Approximately(
                 currentRadius, targetRadius)))
        {
            yaw = targetYaw;
            pitch = targetPitch;
            currentRadius = targetRadius;

            autoReturning = false;
            ApplyCameraPosition();
            return;
        }

        autoReturnStartYaw = yaw;
        autoReturnStartPitch = pitch;
        autoReturnStartRadius = currentRadius;

        autoReturnElapsed = 0f;
        autoReturning = true;
    }

    private void UpdateAutoReturn()
    {
        if (!autoReturnOnDescent)
        {
            autoReturning = false;
            return;
        }

        autoReturnElapsed += Time.deltaTime;

        float t = autoReturnDuration <= 0f
            ? 1f
            : Mathf.Clamp01(
                autoReturnElapsed / autoReturnDuration);

        float smoothT = Mathf.SmoothStep(0f, 1f, t);

        float targetYaw = Mathf.Clamp(
            autoReturnYaw,
            initialYaw + minYawOffset,
            initialYaw + maxYawOffset);

        float targetPitch = Mathf.Clamp(
            autoReturnPitch,
            minPitch,
            maxPitch);

        float targetRadius = Mathf.Max(
            0.01f, autoReturnRadius);

        yaw = Mathf.Lerp(
            autoReturnStartYaw,
            targetYaw,
            smoothT);

        pitch = Mathf.Lerp(
            autoReturnStartPitch,
            targetPitch,
            smoothT);

        currentRadius = Mathf.Lerp(
            autoReturnStartRadius,
            targetRadius,
            smoothT);

        if (t >= 1f)
        {
            autoReturning = false;
        }
    }

    private void ApplyCameraPosition()
    {
        if (orbitCenter == null) return;

        float yawRad = yaw * Mathf.Deg2Rad;
        float pitchRad = pitch * Mathf.Deg2Rad;

        Vector3 offset = new Vector3(
            Mathf.Sin(yawRad) * Mathf.Cos(pitchRad),
            Mathf.Sin(pitchRad),
            Mathf.Cos(yawRad) * Mathf.Cos(pitchRad)
        ) * currentRadius;

        transform.position =
            orbitCenter.position + offset;

        transform.LookAt(
            orbitCenter.position,
            Vector3.up
        );
    }

    public void SetInputSource(CraneOperationManager controller)
    {
        inputSource = controller;
    }

    // キーボード操作の有効・無効を外部から変更する。
    public void SetKeyboardEnabled(bool value)
    {
        keyboardEnabled = value;
    }

    private void OnValidate()
    {
        radius = Mathf.Max(0.01f, radius);

        if (minPitch > maxPitch)
            minPitch = maxPitch;
    }
}
