using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(ConfigurableJoint))]
public class HandSuspension : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform ropeTopPoint;
    [SerializeField] private Transform ropeLengthTarget;
    [SerializeField] private Rigidbody ropeAnchor;

    [Header("Rope Settings")]
    [SerializeField] private float minimumRopeLength = 0.05f;

    [Header("Hand Tilt Settings")]

    [SerializeField, Range(0f, 89f)]
    private float normalTiltLimit = 3f;

    [SerializeField, Range(0f, 89f)]
    private float contactTiltLimit = 35f;

    [Header("Rotation Stabilization")]

    [SerializeField, Min(0f)]
    private float yawDamping = 12f;

    private bool contactTiltEnabled;

    [Header("Damped Tilt Control")]

    [SerializeField]
    private bool useDampedTiltControl = true;

    [SerializeField, Range(1f, 89f)]
    private float safetyTiltLimit = 35f;

    [SerializeField, Min(0f)]
    private float uprightSpring = 80f;

    [SerializeField, Min(0f)]
    private float normalTiltDamping = 18f;

    [SerializeField, Min(0f)]
    private float contactTiltDamping = 1f;

    [SerializeField, Min(0f)]
    private float normalAngularDrag = 1f;

    [SerializeField, Min(0f)]
    private float contactAngularDrag = 0.2f;

    [SerializeField, Range(0f, 1f)]
    private float descentControlWeight = 0.25f;

    [SerializeField, Min(0f)]
    private float uprightRecoveryTime = 1f;

    [SerializeField, Min(0f)]
    private float maxTiltAcceleration = 50f;

    private float originalAngularDrag;
    private float tiltControlWeight = 1f;
    private bool descentTiltEnabled;

    private ConfigurableJoint ropeJoint;

    [Header("Horizontal Follow")]
    [SerializeField] private float horizontalSpring = 80f;

    [SerializeField]
    private bool allowRopeSwing = true;

    [SerializeField, Range(0f, 1f)]
    private float contactHorizontalFollowWeight = 0.1f;

    [SerializeField] private float horizontalDamper = 16f;
    [SerializeField] private float maxHorizontalAcceleration = 10f;

    private Rigidbody handRigidbody;
    private Vector3 previousTopPosition;
    
    // 制御上のロープの長さ
    public float CurrentRopeLength { get; private set; }

    // 実際のロープ両端の距離
    public float ActualRopeLength =>
        Vector3.Distance(
            ropeTopPoint.position,
            transform.position
        );

    private void Awake()
    {
        ropeJoint = GetComponent<ConfigurableJoint>();

        if (ropeTopPoint == null ||
            ropeLengthTarget == null ||
            ropeAnchor == null)
        {
            Debug.LogError("HandSuspension: References are missing.");
            enabled = false;
            return;
        }

        // ロープ上端の初期位置を設定する。
        ropeAnchor.position = ropeTopPoint.position;

        handRigidbody = GetComponent<Rigidbody>();
        originalAngularDrag = handRigidbody.angularDrag;
        previousTopPosition = ropeTopPoint.position;

        SetupRopeJoint();
        UpdateRopeLength();

        //ApplyHorizontalFollow();

        // ハンド本体と爪の内部衝突を無効化する。
        IgnoreInternalCollisions();

    }

    private void SetupRopeJoint()
    {
        ropeJoint.connectedBody = ropeAnchor;

        // ロープの接続点を設定する。
        ropeJoint.autoConfigureConnectedAnchor = false;
        ropeJoint.anchor = Vector3.zero;
        ropeJoint.connectedAnchor = Vector3.zero;

        // ロープの長さによって移動範囲を制限する。
        ropeJoint.xMotion = ConfigurableJointMotion.Limited;

        ropeJoint.yMotion = allowRopeSwing
            ? ConfigurableJointMotion.Limited
            : ConfigurableJointMotion.Locked;

        ropeJoint.zMotion = allowRopeSwing
            ? ConfigurableJointMotion.Limited
            : ConfigurableJointMotion.Locked;

        // Jointの主軸をハンドの垂直方向に設定する。
        ropeJoint.axis = Vector3.up;
        ropeJoint.secondaryAxis = Vector3.right;

        // 垂直軸周りの回転は自由にする。
        ropeJoint.angularXMotion = ConfigurableJointMotion.Free;

        // ハンドの傾きを制限する。
        ropeJoint.angularYMotion = ConfigurableJointMotion.Limited;
        ropeJoint.angularZMotion = ConfigurableJointMotion.Limited;

        SoftJointLimit tiltLimit = new SoftJointLimit();
        tiltLimit.limit = useDampedTiltControl
            ? safetyTiltLimit
            : normalTiltLimit;
        tiltLimit.bounciness = 0f;

        ropeJoint.angularYLimit = tiltLimit;
        ropeJoint.angularZLimit = tiltLimit;

        // ロープの伸びや跳ね返りを抑える。
        SoftJointLimitSpring spring = new SoftJointLimitSpring();
        spring.spring = 0f;
        spring.damper = 0f;

        ropeJoint.linearLimitSpring = spring;
    }

    private void FixedUpdate()
    {
        // ロープ上端をクレーンの水平移動に追従させる。
        ropeAnchor.MovePosition(ropeTopPoint.position);

        // 上下移動の指令に合わせてロープの長さを変更する。
        float previousLength = CurrentRopeLength;

        UpdateRopeLength();

        // ロープの送り出し速度に合わせて降下速度を調整する。
        LimitDescendingVelocity(previousLength);
        ApplyTiltControl();
        
        ApplyHorizontalFollow();

        // 通常操作・搬送中の垂直軸周りの回転を抑える。
        if (!contactTiltEnabled && yawDamping > 0f)
        {
            Vector3 angularVelocity =
                handRigidbody.angularVelocity;

            Vector3 yawVelocity =
                Vector3.Project(
                    angularVelocity,
                    Vector3.up
                );

            float damping =
                1f - Mathf.Exp(
                    -yawDamping * Time.fixedDeltaTime
                );

            handRigidbody.angularVelocity =
                angularVelocity - yawVelocity * damping;
        }        
    }

    public void SetContactTilt(bool value)
    {
        contactTiltEnabled = value;
        descentTiltEnabled = false;

        if (value)
            tiltControlWeight = 0f;

        if (ropeJoint == null) return;

        SoftJointLimit limit = ropeJoint.angularYLimit;

        limit.limit = useDampedTiltControl
            ? safetyTiltLimit
            : (value ? contactTiltLimit : normalTiltLimit);

        ropeJoint.angularYLimit = limit;
        ropeJoint.angularZLimit = limit;
    }

    public void SetDescentTilt(bool value)
    {
        descentTiltEnabled = value;

        if (value)
            tiltControlWeight = descentControlWeight;
    }

    public float RopeTiltAngle =>
        Vector3.Angle(
            ropeTopPoint.position - transform.position,
            Vector3.up
        );

    public float HandToRopeTiltAngle =>
        Vector3.Angle(
            transform.up,
            ropeTopPoint.position - transform.position
        );

    public float RopeSlack =>
        Mathf.Max(0f, CurrentRopeLength - ActualRopeLength);

    public bool IsContactMotionSettled(
        float linearSpeed,
        float angularSpeed)
    {
        if (handRigidbody == null) return false;

        return handRigidbody.velocity.magnitude <= linearSpeed
            && handRigidbody.angularVelocity.magnitude
                * Mathf.Rad2Deg <= angularSpeed;
    }

    private void ApplyTiltControl()
    {
        if (handRigidbody == null)
            return;

        if (!useDampedTiltControl)
        {
            handRigidbody.angularDrag =
                originalAngularDrag;

            return;
        }

        // 接触中は復元力なし。
        if (contactTiltEnabled)
        {
            tiltControlWeight = 0f;
        }
        // 通常降下中は弱い復元力。
        else if (descentTiltEnabled)
        {
            tiltControlWeight =
                descentControlWeight;
        }
        // 上昇・搬送時は徐々に通常の制御に戻す。
        else
        {
            tiltControlWeight =
                uprightRecoveryTime <= 0f
                ? 1f
                : Mathf.MoveTowards(
                    tiltControlWeight,
                    1f,
                    Time.fixedDeltaTime /
                        uprightRecoveryTime
                );
        }

        handRigidbody.angularDrag = Mathf.Lerp(
            contactAngularDrag,
            normalAngularDrag,
            tiltControlWeight
        );

        Vector3 handUp =
            handRigidbody.rotation * Vector3.up;

        // 垂直方向へ戻す回転軸。
        Vector3 rotationAxis =
            Vector3.Cross(handUp, Vector3.up);

        float tiltAngle =
            Vector3.Angle(handUp, Vector3.up)
            * Mathf.Deg2Rad;

        Vector3 restoringAcceleration =
            rotationAxis.normalized
            * tiltAngle
            * uprightSpring
            * tiltControlWeight;

        // 垂直軸周りの回転は既存Yaw Dampingに任せる。
        Vector3 tiltVelocity =
            Vector3.ProjectOnPlane(
                handRigidbody.angularVelocity,
                Vector3.up
            );

        float damping = Mathf.Lerp(
            contactTiltDamping,
            normalTiltDamping,
            tiltControlWeight
        );

        Vector3 dampingAcceleration =
            -tiltVelocity * damping;

        Vector3 acceleration =
            Vector3.ClampMagnitude(
                restoringAcceleration
                    + dampingAcceleration,
                maxTiltAcceleration
            );

        handRigidbody.AddTorque(
            acceleration,
            ForceMode.Acceleration
        );
    }

    private void UpdateRopeLength()
    {
        CurrentRopeLength = Mathf.Max(
            minimumRopeLength,
            Vector3.Distance(
                ropeTopPoint.position,
                ropeLengthTarget.position
            )
        );

        SoftJointLimit limit = ropeJoint.linearLimit;

        limit.limit = CurrentRopeLength;
        limit.bounciness = 0f;

        ropeJoint.linearLimit = limit;
    }

    // ハンド本体と爪の内部衝突を無効化する。
    private void IgnoreInternalCollisions()
    {
        Collider[] colliders =
            GetComponentsInChildren<Collider>();

        int ignoredCount = 0;

        foreach (Collider body in colliders)
        {
            if (body.isTrigger) continue;

            bool isBody =
                body.name.StartsWith("BodyBoxCollider_") ||
                body.name.StartsWith("BodyCylinderCollider_") ||
                body.name == "SM_Hand_Holder";

            if (!isBody) continue;

            foreach (Collider claw in colliders)
            {
                if (claw.isTrigger) continue;

                if (!claw.name.StartsWith("PhysicalCollider_"))
                    continue;

                Physics.IgnoreCollision(body, claw, true);
                ignoredCount++;
            }
        }

        Debug.Log(
            "Ignored Internal Collision Pairs : " +
            ignoredCount
        );
    }

    // ハンドをロープ上端のほぼ真下に追従させる。
    private void ApplyHorizontalFollow()
    {
        Vector3 topPosition = ropeTopPoint.position;

        Vector3 topVelocity =
            (topPosition - previousTopPosition)
            / Time.fixedDeltaTime;

        previousTopPosition = topPosition;

        if (!allowRopeSwing)
            return;

        // 接触時は水平拘束を弱め、
        // 上昇時には徐々に通常の制御へ戻す。
        float weight = useDampedTiltControl
            ? Mathf.Lerp(
                contactHorizontalFollowWeight,
                1f,
                tiltControlWeight
            )
            : (contactTiltEnabled
                ? contactHorizontalFollowWeight
                : 1f);

        Vector3 offset =
            topPosition - handRigidbody.position;

        offset.y = 0f;

        Vector3 relativeVelocity =
            topVelocity -
            handRigidbody.GetPointVelocity(
                handRigidbody.position
            );

        relativeVelocity.y = 0f;

        Vector3 acceleration =
            offset * horizontalSpring * weight
            + relativeVelocity * horizontalDamper
                * Mathf.Sqrt(weight);

        acceleration = Vector3.ClampMagnitude(
            acceleration,
            maxHorizontalAcceleration
        );

        handRigidbody.AddForce(
            acceleration,
            ForceMode.Acceleration
        );
    }


    // ロープのたるみを含め、ハンドが落下できる距離を計算する。
    public float GetAvailableDescentDistance(
        Vector3 commandMovement)
    {
        if (commandMovement.sqrMagnitude <= Mathf.Epsilon)
            return 0f;

        Vector3 direction = commandMovement.normalized;

        float nextLength = Mathf.Max(
            minimumRopeLength,
            Vector3.Distance(
                ropeTopPoint.position,
                ropeLengthTarget.position + commandMovement
            )
        );

        Vector3 offset =
            handRigidbody.position - ropeTopPoint.position;

        float projection = Vector3.Dot(offset, direction);

        float discriminant =
            projection * projection
            + nextLength * nextLength
            - offset.sqrMagnitude;

        if (discriminant < 0f)
            return 0f;

        return Mathf.Max(
            0f,
            -projection + Mathf.Sqrt(discriminant)
        );
    }

    // ハンドの停止予定位置に対応するLiftCommandのY座標を求める。
    public float GetCommandYForHandDrop(
        Transform command,
        Vector3 worldDrop,
        float minY,
        float maxY)
    {
        float targetLength = Mathf.Max(
            minimumRopeLength,
            Vector3.Distance(
                ropeTopPoint.position,
                handRigidbody.position + worldDrop
            )
        );

        float currentY = command.localPosition.y;

        float lower = minY;
        float upper = maxY;

        for (int i = 0; i < 24; i++)
        {
            float middle = (lower + upper) * 0.5f;

            Vector3 localMovement =
                Vector3.up * (middle - currentY);

            Vector3 worldMovement =
                command.parent != null
                ? command.parent.TransformVector(localMovement)
                : localMovement;

            float length = Vector3.Distance(
                ropeTopPoint.position,
                ropeLengthTarget.position + worldMovement
            );

            if (length > targetLength)
                lower = middle;
            else
                upper = middle;
        }

        return (lower + upper) * 0.5f;
    }

    // 実際のハンドが指令ロープ長まで降下したか。
    public bool HasReachedCommandLength()
    {
        float targetLength = Mathf.Max(
            minimumRopeLength,
            Vector3.Distance(
                ropeTopPoint.position,
                ropeLengthTarget.position
            )
        );

        return ActualRopeLength >= targetLength - 0.001f;
    }

    // 降下停止予定位置に近づいたら落下速度を抑える。
    public void BrakeNearDescentEnd()
    {
        float dt = Time.fixedDeltaTime;

        float targetLength = Mathf.Max(
            minimumRopeLength,
            Vector3.Distance(
                ropeTopPoint.position,
                ropeLengthTarget.position
            )
        );

        Vector3 offset =
            handRigidbody.position - ropeTopPoint.position;

        if (offset.y > 0f) return;

        // 水平方向のずれを考慮する。
        float horizontalSquared =
            offset.x * offset.x
            + offset.z * offset.z;

        float targetVerticalLength = Mathf.Sqrt(
            Mathf.Max(
                0f,
                targetLength * targetLength
                - horizontalSquared
            )
        );

        // 停止予定位置までの残り降下距離。
        float remaining = Mathf.Max(
            0f,
            targetVerticalLength + offset.y
        );

        // 停止位置に近づくほど落下速度を小さくする。
        float brakingAcceleration = 20f;

        float speedLimit = Mathf.Min(
            remaining / dt,
            Mathf.Sqrt(
                2f * brakingAcceleration * remaining
            )
        );

        // 次の物理演算で加わる重力を考慮する。
        float gravityY = handRigidbody.useGravity
            ? Physics.gravity.y
            : 0f;

        float minimumVelocityY =
            -speedLimit - gravityY * dt;

        Vector3 velocity = handRigidbody.velocity;

        if (velocity.y < minimumVelocityY)
        {
            velocity.y = minimumVelocityY;
            handRigidbody.velocity = velocity;
        }
    }

    // ハンドの上下方向の動きが十分に小さいか。
    public bool IsVerticalMotionSettled =>
        Mathf.Abs(handRigidbody.velocity.y) <= 0.05f;

    // 降下中にロープが急に張ることを防ぐ。
    private void LimitDescendingVelocity(float previousLength)
    {
        float dt = Time.fixedDeltaTime;

        // ロープの送り出し速度
        float payoutSpeed =
            (CurrentRopeLength - previousLength) / dt;

        // 降下中以外は制御しない。
        if (payoutSpeed <= 0.001f) return;

        // 実際のロープ両端の距離
        float actualLength = Vector3.Distance(
            ropeTopPoint.position,
            handRigidbody.position
        );

        // ロープのたるみに応じて降下速度を調整する。
        float slack = previousLength - actualLength;

        float speedLimit = Mathf.Max(
            0f,
            payoutSpeed + (slack - 0.15f) * 5f
        );

        // 次の物理演算で加わる重力を考慮する。
        speedLimit = Mathf.Max(
            0f,
            speedLimit - Mathf.Abs(Physics.gravity.y) * dt
        );

        Vector3 velocity = handRigidbody.velocity;

        // 落下速度が上限を超えた場合のみ減速する。
        if (velocity.y < -speedLimit)
        {
            velocity.y = -speedLimit;
            handRigidbody.velocity = velocity;
        }
    }

}