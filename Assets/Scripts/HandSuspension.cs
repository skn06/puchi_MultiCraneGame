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

    private ConfigurableJoint ropeJoint;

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

        SetupRopeJoint();
        UpdateRopeLength();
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
        ropeJoint.yMotion = ConfigurableJointMotion.Limited;
        ropeJoint.zMotion = ConfigurableJointMotion.Limited;

        // ハンドの傾きや回転を許可する。
        ropeJoint.angularXMotion = ConfigurableJointMotion.Free;
        ropeJoint.angularYMotion = ConfigurableJointMotion.Free;
        ropeJoint.angularZMotion = ConfigurableJointMotion.Free;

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
        UpdateRopeLength();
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
}