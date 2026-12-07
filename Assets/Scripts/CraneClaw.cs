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

    private PrizeGrabber prizeGrabber;

    private void Awake()
    {
        prizeGrabber = GetComponent<PrizeGrabber>();
    }

    private void FixedUpdate()
    {
        // 景品保持中は、掴んだ時点の爪の角度を維持する。
        if (isClosed && prizeGrabber != null && prizeGrabber.HasPrize)
            return;

        float target1 = isClosed ? claw1ClosedY : claw1OpenY;
        float target2 = isClosed ? claw2ClosedY : claw2OpenY;
        float target3 = isClosed ? claw3ClosedY : claw3OpenY;

        // 接触状態を毎回確認し、接触していない爪を動かす。
        // 景品から離れた場合は閉じる動作を再開する。
        if (!IsBlockedByPrize(claw1Sensor))
        {
            RotateTo(claw1Rotate, target1);
        }

        if (!IsBlockedByPrize(claw2Sensor))
        {
            RotateTo(claw2Rotate, target2);
        }

        if (!IsBlockedByPrize(claw3Sensor))
        {
            RotateTo(claw3Rotate, target3);
        }
    }

    // 閉じる指令が出ていて、
    // 現在景品に接触している場合のみ停止する。
    private bool IsBlockedByPrize(ClawContactSensor sensor)
    {
        return isClosed &&
               sensor != null &&
               sensor.IsTouchingPrize;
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
        isClosed = true;
    }
}