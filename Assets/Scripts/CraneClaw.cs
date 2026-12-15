using UnityEngine;

[DisallowMultipleComponent]
public class CraneClaw : MonoBehaviour
{
    [Header("Claw Rotates")]
    [SerializeField] private Transform claw1Rotate;
    [SerializeField] private Transform claw2Rotate;
    [SerializeField] private Transform claw3Rotate;

    [Header("Prize Contact Sensors")]
    [SerializeField] private ClawContactSensor claw1Sensor;
    [SerializeField] private ClawContactSensor claw2Sensor;
    [SerializeField] private ClawContactSensor claw3Sensor;

    [Header("Open Angles")]
    [SerializeField] private float claw1OpenY = 0f;
    [SerializeField] private float claw2OpenY = 0f;
    [SerializeField] private float claw3OpenY = 0f;

    [Header("Closed Angles")]
    [SerializeField] private float claw1ClosedY = 25f;
    [SerializeField] private float claw2ClosedY = 25f;
    [SerializeField] private float claw3ClosedY = 25f;

    [Header("Movement")]
    [SerializeField] private float rotationSpeed = 90f;

    private bool isClosed = false;

    [Header("Physical Grip Settings")]

    [SerializeField, Min(0f)]
    private float physicalClosingSpeed = 30f;

    [SerializeField, Min(0f)]
    private float maxGripPenetration = 0.005f;

    private bool claw1Blocked;
    private bool claw2Blocked;
    private bool claw3Blocked;

    private bool UsesPhysicalGrip =>
        prizeGrabber != null &&
        prizeGrabber.UsesPhysicalGrip;

    private PrizeGrabber prizeGrabber;

    private void Awake()
    {
        prizeGrabber = GetComponent<PrizeGrabber>();
    }

    private void FixedUpdate()
    {
        if (isClosed &&
            prizeGrabber != null &&
            prizeGrabber.HasPrize)
            return;

        float target1 =
            isClosed ? claw1ClosedY : claw1OpenY;

        float target2 =
            isClosed ? claw2ClosedY : claw2OpenY;

        float target3 =
            isClosed ? claw3ClosedY : claw3OpenY;

        if (UsesPhysicalGrip)
        {
            if (isClosed)
            {
                claw1Blocked = RotateWithContactLimit(
                    claw1Rotate, claw1Sensor, target1);

                claw2Blocked = RotateWithContactLimit(
                    claw2Rotate, claw2Sensor, target2);

                claw3Blocked = RotateWithContactLimit(
                    claw3Rotate, claw3Sensor, target3);
            }
            else
            {
                RotateTo(claw1Rotate, target1);
                RotateTo(claw2Rotate, target2);
                RotateTo(claw3Rotate, target3);

                claw1Blocked = false;
                claw2Blocked = false;
                claw3Blocked = false;
            }

            return;
        }

        // 従来の固定方式。
        if (isClosed)
        {
            claw1Sensor?.RefreshContacts();
            claw2Sensor?.RefreshContacts();
            claw3Sensor?.RefreshContacts();
        }

        if (!IsBlockedByPrize(claw1Sensor))
            RotateTo(claw1Rotate, target1);

        if (!IsBlockedByPrize(claw2Sensor))
            RotateTo(claw2Rotate, target2);

        if (!IsBlockedByPrize(claw3Sensor))
            RotateTo(claw3Rotate, target3);
    }

    // 閉じる指令が出ていて、
    // 現在景品に接触している場合のみ停止する。
    private bool IsBlockedByPrize(ClawContactSensor sensor)
    {
        return isClosed &&
               sensor != null &&
               sensor.IsTouchingPrize;
    }

    private bool RotateWithContactLimit(
        Transform target,
        ClawContactSensor sensor,
        float targetY)
    {
        if (target == null)
            return true;

        if (IsAtTarget(target, targetY))
            return true;

        float currentY = target.localEulerAngles.y;

        float nextY = Mathf.MoveTowardsAngle(
            currentY,
            targetY,
            physicalClosingSpeed * Time.fixedDeltaTime
        );

        float delta =
            Mathf.DeltaAngle(currentY, nextY);

        if (sensor == null)
        {
            target.localRotation =
                Quaternion.Euler(0f, nextY, 0f);

            return false;
        }

        float currentPenetration =
            sensor.MeasurePrizePenetration();

        float allowedPenetration = Mathf.Max(
            maxGripPenetration,
            currentPenetration
        );

        // 次の角度まで閉じられるか確認する。
        target.localRotation =
            Quaternion.Euler(0f, nextY, 0f);

        if (sensor.MeasurePrizePenetration()
            <= allowedPenetration)
        {
            return false;
        }

        // 食い込みすぎる場合は、
        // 許容範囲内で閉じられる角度を探索する。
        float lower = 0f;
        float upper = 1f;

        for (int i = 0; i < 6; i++)
        {
            float middle =
                (lower + upper) * 0.5f;

            target.localRotation =
                Quaternion.Euler(
                    0f,
                    currentY + delta * middle,
                    0f
                );

            if (sensor.MeasurePrizePenetration()
                <= allowedPenetration)
            {
                lower = middle;
            }
            else
            {
                upper = middle;
            }
        }

        target.localRotation =
            Quaternion.Euler(
                0f,
                currentY + delta * lower,
                0f
            );

        Physics.SyncTransforms();

        return true;
    }

    private void RotateTo(Transform target, float targetY)
    {
        if (target == null) return;

        Vector3 angles = target.localEulerAngles;

        float newY = Mathf.MoveTowardsAngle(
            angles.y,
            targetY,
            rotationSpeed * Time.fixedDeltaTime
        );

        target.localRotation =
            Quaternion.Euler(0f, newY, 0f);
    }

    public bool IsMoving
    {
        get
        {
            if (UsesPhysicalGrip && isClosed)
            {
                return
                    (!claw1Blocked &&
                    !IsAtTarget(claw1Rotate, claw1ClosedY))
                    ||
                    (!claw2Blocked &&
                    !IsAtTarget(claw2Rotate, claw2ClosedY))
                    ||
                    (!claw3Blocked &&
                    !IsAtTarget(claw3Rotate, claw3ClosedY));
            }

            // 景品保持中は爪の閉じる動作が完了している。
            if (isClosed && prizeGrabber != null && prizeGrabber.HasPrize)
                return false;

            float target1 = isClosed ? claw1ClosedY : claw1OpenY;
            float target2 = isClosed ? claw2ClosedY : claw2OpenY;
            float target3 = isClosed ? claw3ClosedY : claw3OpenY;

            bool claw1Moving =
                !IsBlockedByPrize(claw1Sensor) &&
                !IsAtTarget(claw1Rotate, target1);

            bool claw2Moving =
                !IsBlockedByPrize(claw2Sensor) &&
                !IsAtTarget(claw2Rotate, target2);

            bool claw3Moving =
                !IsBlockedByPrize(claw3Sensor) &&
                !IsAtTarget(claw3Rotate, target3);

            return claw1Moving ||
                claw2Moving ||
                claw3Moving;
        }
    }

    private bool IsAtTarget(Transform target, float targetY)
    {
        if (target == null) return true;

        return Mathf.Abs(
            Mathf.DeltaAngle(
                target.localEulerAngles.y,
                targetY
            )
        ) < 0.1f;
    }

    public void Toggle()
    {
        if (isClosed)
        {
            Open();
        }
        else
        {
            Close();
        }
    }

    public void Open()
    {
        isClosed = false;
    }

    public void Close()
    {
        claw1Blocked = false;
        claw2Blocked = false;
        claw3Blocked = false;

        isClosed = true;
    }
}