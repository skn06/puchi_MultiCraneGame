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

    [Header("Torque Grip Settings")]

    [SerializeField]
    private bool useTorqueGrip = false;

    [SerializeField, Min(0f)]
    private float closingTorque = 10f;

    [SerializeField, Min(0f)]
    private float openingTorque = 25f;

    [SerializeField, Min(0.01f)]
    private float fingerMass = 0.25f;

    [SerializeField, Min(0.1f)]
    private float motorResponse = 10f;

    [SerializeField, Min(0.1f)]
    private float torqueClosingTime = 2.5f;

    [SerializeField, Min(0.1f)]
    private float torqueOpeningTime = 2.5f;

    [SerializeField, Min(0.1f)]
    private float motorAngleTolerance = 1f;

    [SerializeField]
    private bool reverseJointAngle = false;

    private bool torqueGripActive;
    private float motorElapsed;

    [SerializeField, Min(0f)]
    private float torqueSettleTime = 0.15f;

    [SerializeField, Min(0f)]
    private float torqueSettledAngularSpeed = 8f;

    [SerializeField, Min(0f)]
    private float minContactClosingSpeed = 20f;

    private float torqueReadyElapsed;
    private bool motorTimeoutLogged;

    private Rigidbody handBody;

    private ClawDescentContactManager descentContactManager;

    private class FingerMotor
    {
        public Transform rotate;
        public Transform pivot;
        public Vector3 localOrigin;

        public Rigidbody body;
        public HingeJoint joint;

        public float openAngle;
        public float closedAngle;

        public float openY;
        public float closedY;

        public Quaternion pivotRelativeRotation;

        public ClawContactSensor sensor;
    }

    private FingerMotor[] fingerMotors;

    private PrizeGrabber prizeGrabber;

    private void Awake()
    {
        prizeGrabber = GetComponent<PrizeGrabber>();
    }

    private void Start()
    {
        if (!useTorqueGrip || !UsesPhysicalGrip)
            return;

        HandSuspension suspension =
            GetComponentInParent<HandSuspension>();

        if (suspension == null)
            return;

        handBody =
            suspension.GetComponent<Rigidbody>();

        if (handBody == null)
            return;

        Transform[] rotates =
        {
            claw1Rotate,
            claw2Rotate,
            claw3Rotate
        };

        // 既存のRigidbodyとの重複を防ぐ。
        foreach (Transform rotate in rotates)
        {
            if (rotate == null ||
                rotate.GetComponentInChildren<Rigidbody>(true)
                    != null)
            {
                Debug.LogError(
                    "Torque Grip: 爪の参照またはRigidbodyを確認"
                );

                return;
            }
        }

        descentContactManager =
            handBody.GetComponentInChildren<ClawDescentContactManager>(true);

        fingerMotors = new FingerMotor[]
        {
            CreateFingerMotor(
                claw1Rotate, claw1OpenY, claw1ClosedY),

            CreateFingerMotor(
                claw2Rotate, claw2OpenY, claw2ClosedY),

            CreateFingerMotor(
                claw3Rotate, claw3OpenY, claw3ClosedY)
        };

        IgnoreFingerCollisions();

        torqueGripActive = true;
        motorElapsed = 0f;

        Debug.Log("Torque Grip: 有効");
    }

    private FingerMotor CreateFingerMotor(
        Transform rotate,
        float openY,
        float closedY)
    {
        FingerMotor finger = new FingerMotor();

        finger.rotate = rotate;
        finger.pivot = rotate.parent;
        finger.localOrigin = rotate.localPosition;

        finger.openY = openY;
        finger.closedY = closedY;

        finger.pivotRelativeRotation =
            Quaternion.Inverse(handBody.rotation)
            * finger.pivot.rotation;

        finger.sensor = rotate == claw1Rotate
            ? claw1Sensor
            : rotate == claw2Rotate
                ? claw2Sensor
                : claw3Sensor;

        float initialY = rotate.localEulerAngles.y;

        float sign =
            reverseJointAngle ? -1f : 1f;

        finger.openAngle =
            Mathf.DeltaAngle(initialY, openY) * sign;

        finger.closedAngle =
            Mathf.DeltaAngle(initialY, closedY) * sign;

        Rigidbody body =
            rotate.gameObject.AddComponent<Rigidbody>();

        body.mass = fingerMass;
        body.isKinematic = false;
        body.useGravity = true;

        body.interpolation =
            RigidbodyInterpolation.Interpolate;

        body.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic;

        finger.body = body;

        HingeJoint joint =
            rotate.gameObject.AddComponent<HingeJoint>();

        joint.connectedBody = handBody;

        joint.autoConfigureConnectedAnchor = false;

        joint.anchor = Vector3.zero;

        joint.connectedAnchor =
            handBody.transform.InverseTransformPoint(
                rotate.position
            );

        joint.axis = Vector3.up;

        // 親ハンドとの自己衝突を防止する。
        joint.enableCollision = false;

        JointLimits limits = joint.limits;

        limits.min = Mathf.Min(
            finger.openAngle,
            finger.closedAngle
        );

        limits.max = Mathf.Max(
            finger.openAngle,
            finger.closedAngle
        );

        limits.bounciness = 0f;

        joint.limits = limits;
        joint.useLimits = false;

        joint.useSpring = false;
        joint.useMotor = true;

        finger.joint = joint;

        return finger;
    }

    private void IgnoreFingerCollisions()
    {
        for (int i = 0; i < fingerMotors.Length; i++)
        {
            Collider[] first =
                fingerMotors[i].rotate
                    .GetComponentsInChildren<Collider>(true);

            for (int j = i + 1; j < fingerMotors.Length; j++)
            {
                Collider[] second =
                    fingerMotors[j].rotate
                        .GetComponentsInChildren<Collider>(true);

                foreach (Collider a in first)
                {
                    foreach (Collider b in second)
                    {
                        Physics.IgnoreCollision(a, b, true);
                    }
                }
            }
        }
    }

    private void UpdateTorqueGrip()
    {
        if (motorElapsed <= 0f)
        {
            torqueReadyElapsed = 0f;
            motorTimeoutLogged = false;
        }

        motorElapsed += Time.fixedDeltaTime;

        foreach (FingerMotor finger in fingerMotors)
        {
            Vector3 worldPivot =
                finger.pivot.TransformPoint(
                    finger.localOrigin
                );

            Vector3 connectedAnchor =
                handBody.transform.InverseTransformPoint(
                    worldPivot
                );

            if ((finger.joint.connectedAnchor
                - connectedAnchor).sqrMagnitude > 0.000001f)
            {
                finger.body.position = worldPivot;

                finger.body.velocity =
                    handBody.GetPointVelocity(worldPivot);

                finger.body.angularVelocity =
                    handBody.angularVelocity;

                finger.joint.connectedAnchor =
                    connectedAnchor;

                finger.body.ResetInertiaTensor();
            }

            finger.sensor?.RefreshContacts();

            float error =
                GetTorqueFingerError(finger);

            float maxSpeed = isClosed
                ? physicalClosingSpeed
                : rotationSpeed;

            float targetVelocity = Mathf.Clamp(
                error * motorResponse,
                -maxSpeed,
                maxSpeed
            );

            // 景品に接触しているときは、
            // 目標角度の手前でも把持力を維持する。
            if (isClosed &&
                finger.sensor != null &&
                finger.sensor.IsTouchingPrize &&
                Mathf.Abs(error) > motorAngleTolerance)
            {
                targetVelocity =
                    Mathf.Sign(error) *
                    Mathf.Max(
                        Mathf.Abs(targetVelocity),
                        Mathf.Min(
                            minContactClosingSpeed,
                            maxSpeed
                        )
                    );
            }

            if (reverseJointAngle)
                targetVelocity *= -1f;

            JointMotor motor = finger.joint.motor;

            motor.force = isClosed
                ? closingTorque
                : openingTorque;

            motor.targetVelocity = targetVelocity;
            motor.freeSpin = false;

            finger.joint.motor = motor;
        }

        if (AreTorqueFingersAtTarget())
        {
            torqueReadyElapsed += Time.fixedDeltaTime;
        }
        else
        {
            torqueReadyElapsed = 0f;
        }
    }

    private float GetTorqueFingerError(
        FingerMotor finger)
    {
        float targetY = isClosed
            ? finger.closedY
            : finger.openY;

        Quaternion targetRotation =
            handBody.rotation
            * finger.pivotRelativeRotation
            * Quaternion.Euler(0f, targetY, 0f);

        Vector3 axis =
            targetRotation * Vector3.up;

        Vector3 currentForward =
            Vector3.ProjectOnPlane(
                finger.body.rotation * Vector3.forward,
                axis
            );

        Vector3 targetForward =
            targetRotation * Vector3.forward;

        return Vector3.SignedAngle(
            currentForward,
            targetForward,
            axis
        );
    }

    private bool AreTorqueFingersAtTarget()
    {
        for (int i = 0; i < fingerMotors.Length; i++)
        {
            FingerMotor finger = fingerMotors[i];

            float error = Mathf.Abs(
                GetTorqueFingerError(finger)
            );

            Vector3 axis =
                handBody.rotation
                * finger.pivotRelativeRotation
                * Vector3.up;

            float angularSpeed = Mathf.Abs(
                Vector3.Dot(
                    finger.body.angularVelocity
                    - handBody.angularVelocity,
                    axis
                )
            ) * Mathf.Rad2Deg;

            bool atTarget =
                error <= motorAngleTolerance;

            bool stopped =
                angularSpeed <= torqueSettledAngularSpeed;

            bool touchingPrize =
                finger.sensor != null &&
                finger.sensor.IsTouchingPrize;

            bool touchingStopSurface =
                descentContactManager != null &&
                descentContactManager.IsFingerTouching(i + 1);

            bool blocked =
                isClosed &&
                (touchingPrize || touchingStopSurface);

            if (!stopped ||
                (!atTarget && !blocked))
            {
                return false;
            }
        }

        return true;
    }

    private void FixedUpdate()
    {
        if (torqueGripActive)
        {
            UpdateTorqueGrip();
            return;
        }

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
            if (torqueGripActive)
            {
                float timeLimit = isClosed
                    ? torqueClosingTime
                    : torqueOpeningTime;

                if (torqueReadyElapsed >= torqueSettleTime)
                    return false;

                // 底面や景品に阻まれて閉じられない場合も、
                // 一定時間経過後は上昇に進む。
                if (isClosed && motorElapsed >= torqueClosingTime)
                    return false;

                if (motorElapsed >= timeLimit &&
                    !motorTimeoutLogged)
                {
                    motorTimeoutLogged = true;

                    foreach (FingerMotor finger in fingerMotors)
                    {
                        Debug.LogWarning(
                            finger.rotate.name
                            + " 開閉未完了"
                            + " / 目標との角度差: "
                            + GetTorqueFingerError(finger).ToString("F2")
                            + " / Joint角度: "
                            + finger.joint.angle.ToString("F2")
                            + " / Motor速度: "
                            + finger.joint.motor.targetVelocity.ToString("F2")
                        );
                    }
                }

                return true;
            }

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
        motorElapsed = 0f;
        isClosed = false;
    }

    public void Close()
    {
        claw1Blocked = false;
        claw2Blocked = false;
        claw3Blocked = false;

        motorElapsed = 0f;

        isClosed = true;
    }
}