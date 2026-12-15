using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class ClawDescentContactManager : MonoBehaviour
{
    [Header("Stop Targets")]
    [Tooltip("床・台として降下停止判定するLayer")]
    [SerializeField] private LayerMask stopSurfaceLayers;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = true;

    private readonly int[] contactCounts = new int[3];

    // 爪上部の連結部が景品・台に接触している数。
    private int bodyContactCount = 0;

    private int nonPrizeFingerContactCount;

    public bool LastPredictionWasFingerPrize
    {
        get;
        private set;
    }

    public bool MustStopTiltDescent =>
        BodyTouching ||
        nonPrizeFingerContactCount > 0 ||
        TouchingFingerCount >= 3;

    private static bool IsPrizeCollider(Collider other)
    {
        return other != null &&
            other.attachedRigidbody != null &&
            other.attachedRigidbody.CompareTag("Prize");
    }

    // 上部連結部が何かに接触しているか。
    public bool BodyTouching => bodyContactCount > 0;

    // 3本の爪または上部連結部のどこかが停止対象に接触しているか。
    public bool AnyTouching =>
        BodyTouching || TouchingFingerCount > 0;

    public bool Finger1Touching => contactCounts[0] > 0;
    public bool Finger2Touching => contactCounts[1] > 0;
    public bool Finger3Touching => contactCounts[2] > 0;

    public int TouchingFingerCount
    {
        get
        {
            int count = 0;

            if (Finger1Touching) count++;
            if (Finger2Touching) count++;
            if (Finger3Touching) count++;

            return count;
        }
    }

    public bool IsFingerTouching(int fingerNumber)
    {
        int index = fingerNumber - 1;

        if (index < 0 || index >= contactCounts.Length)
            return false;

        return contactCounts[index] > 0;
    }

    // Prizeタグの景品、または指定Layerの床・台だけを停止対象にする。
    public bool IsStopTarget(Collider other)
    {
        if (other == null) return false;

        Rigidbody rigidbody = other.attachedRigidbody;

        if (rigidbody != null && rigidbody.CompareTag("Prize"))
        {
            return true;
        }

        int layerBit = 1 << other.gameObject.layer;

        return (stopSurfaceLayers.value & layerBit) != 0;
    }


    // 降下停止用のBox Colliderを保持する。
    private List<BoxCollider> descentBoxes;

    // 接触面との微小な余裕 [m]
    [Header("Descent Settings")]
    [Tooltip("接触面の何m手前で降下を停止するか")]
    [SerializeField, Min(0f)]
    private float descentClearance = 0.001f;

    [SerializeField, Min(0f)]
    private float stopSurfaceClearance = 0.1f;    

    [SerializeField, Min(0f)]
    private float contactApproachTolerance = 0.002f;

    [SerializeField, Min(0f)]
    private float maxAllowedPrizePenetration = 0.01f;

    // 爪3本と上部連結部の降下停止用Colliderを取得する。
    private void CacheDescentBoxes()
    {
        descentBoxes = new List<BoxCollider>();

        BoxCollider[] boxes =
            GetComponentsInChildren<BoxCollider>(true);

        foreach (BoxCollider box in boxes)
        {
            ClawDescentContactSensor fingerSensor =
                box.GetComponent<ClawDescentContactSensor>();

            ClawDescentBodySensor bodySensor =
                box.GetComponent<ClawDescentBodySensor>();

            if (fingerSensor != null || bodySensor != null)
            {
                descentBoxes.Add(box);
            }
        }
    }

    // 降下予定距離の範囲内で、最も近い停止対象を探す。
    public bool TryGetSafeDescentDistance(
        Vector3 worldMovement,
        out float safeDistance,
        out Collider stopTarget,
        bool ignoreFingerPrizeContacts = false)
    {
        float maxDistance = worldMovement.magnitude;

        safeDistance = maxDistance;
        stopTarget = null;
        LastPredictionWasFingerPrize = false;

        if (maxDistance <= Mathf.Epsilon)
            return false;

        if (descentBoxes == null)
            CacheDescentBoxes();

        Vector3 direction = worldMovement.normalized;

        Physics.SyncTransforms();

        float nearestDistance = maxDistance;

        foreach (BoxCollider box in descentBoxes)
        {
            if (box == null
                || !box.enabled
                || !box.isTrigger
                || !box.gameObject.activeInHierarchy)
            {
                continue;
            }

            bool isFingerSensor =
                box.GetComponent<ClawDescentContactSensor>() != null &&
                box.GetComponent<ClawDescentBodySensor>() == null;

            Transform t = box.transform;

            Vector3 scale = t.lossyScale;

            scale = new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)
            );

            Vector3 center = t.TransformPoint(box.center);

            Vector3 halfExtents =
                Vector3.Scale(box.size * 0.5f, scale);

            RaycastHit[] hits = Physics.BoxCastAll(
                center,
                halfExtents,
                direction,
                t.rotation,
                maxDistance + Mathf.Max(
                    descentClearance,
                    stopSurfaceClearance
                ),
                Physics.AllLayers,
                QueryTriggerInteraction.Collide
            );

            foreach (RaycastHit hit in hits)
            {
                Collider other = hit.collider;

                if (other == null)
                    continue;

                if (other.transform == transform
                    || other.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (!IsStopTarget(other))
                    continue;

                if (Physics.GetIgnoreLayerCollision(
                    box.gameObject.layer,
                    other.gameObject.layer))
                {
                    continue;
                }

                if (Physics.GetIgnoreCollision(box, other))
                    continue;

                bool fingerPrize =
                    isFingerSensor && IsPrizeCollider(other);

                // 傾斜降下中は爪と景品の接触を許容。
                // 床・台・上部連結部の予測停止は維持する。
                if (ignoreFingerPrizeContacts &&
                    fingerPrize &&
                    hit.distance <= descentClearance + contactApproachTolerance)
                    continue;

                float clearance = IsPrizeCollider(other)
                    ? descentClearance
                    : stopSurfaceClearance;

                float allowedDistance = Mathf.Max(
                    0f,
                    hit.distance - clearance
                );

                if (allowedDistance > maxDistance)
                    continue;

                if (stopTarget == null
                    || allowedDistance < nearestDistance)
                {
                    nearestDistance = allowedDistance;
                    stopTarget = other;

                    LastPredictionWasFingerPrize =
                        fingerPrize;
                }
            }
        }

        if (stopTarget == null)
            return false;

        safeDistance = Mathf.Max(
            0f,
            nearestDistance
        );

        return true;
    }

    public void RegisterContact(
        int fingerNumber, Collider other)
    {
        int index = fingerNumber - 1;

        if (index < 0 || index >= contactCounts.Length)
            return;

        contactCounts[index]++;

        if (!IsPrizeCollider(other))
            nonPrizeFingerContactCount++;

        ReleaseRotationConstraint(other);

        if (showDebugLog)
        {
            Debug.Log(
                "Descent contact ON : Claw "
                + fingerNumber
                + " / "
                + other.name
            );
        }
    }

    public void UnregisterContact(
        int fingerNumber, Collider other)
    {
        int index = fingerNumber - 1;

        if (index < 0 || index >= contactCounts.Length)
            return;

        contactCounts[index] =
            Mathf.Max(0, contactCounts[index] - 1);

        if (!IsPrizeCollider(other))
        {
            nonPrizeFingerContactCount =
                Mathf.Max(
                    0, nonPrizeFingerContactCount - 1);
        }

        if (showDebugLog)
        {
            Debug.Log(
                "Descent contact OFF : Claw "
                + fingerNumber
                + " / "
                + other.name
            );
        }
    }
    // 爪上部の連結部が停止対象に接触したときに呼ぶ。
    public void RegisterBodyContact(Collider other)
    {
        bodyContactCount++;

        ReleaseRotationConstraint(other);

        if (showDebugLog)
        {
            Debug.Log(
                "Descent BODY contact ON : "
                + other.name
            );
        }
    }

    // 爪上部の連結部が停止対象から離れたときに呼ぶ。
    public void UnregisterBodyContact(Collider other)
    {
        bodyContactCount =
            Mathf.Max(0, bodyContactCount - 1);

        if (showDebugLog)
        {
            Debug.Log(
                "Descent BODY contact OFF : "
                + other.name
            );
        }
    }

    // 爪が接触した景品の回転制限を解除する。
    public void ReleaseRotationConstraint(Collider other)
    {
        if (other == null) return;

        Rigidbody prize = other.attachedRigidbody;

        if (prize == null || !prize.CompareTag("Prize"))
            return;

        prize.constraints &= ~RigidbodyConstraints.FreezeRotation;
    }

    public bool HasExcessivePrizePenetration()
    {
        Physics.SyncTransforms();

        BoxCollider[] boxes =
            GetComponentsInChildren<BoxCollider>();

        foreach (BoxCollider box in boxes)
        {
            if (!box.enabled ||
                box.isTrigger ||
                !box.name.StartsWith("PhysicalCollider_"))
                continue;

            Transform t = box.transform;

            Vector3 scale = t.lossyScale;

            scale = new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)
            );

            Collider[] others = Physics.OverlapBox(
                t.TransformPoint(box.center),
                Vector3.Scale(box.size * 0.5f, scale),
                t.rotation,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );

            foreach (Collider other in others)
            {
                if (!IsPrizeCollider(other))
                    continue;

                if (Physics.GetIgnoreCollision(box, other))
                    continue;

                if (Physics.GetIgnoreLayerCollision(
                    box.gameObject.layer,
                    other.gameObject.layer))
                    continue;

                if (Physics.ComputePenetration(
                    box,
                    t.position,
                    t.rotation,
                    other,
                    other.transform.position,
                    other.transform.rotation,
                    out Vector3 direction,
                    out float distance))
                {
                    if (distance > maxAllowedPrizePenetration)
                        return true;
                }
            }
        }

        return false;
    }

    public void ResetContacts()
    {
        nonPrizeFingerContactCount = 0;
        LastPredictionWasFingerPrize = false;

        for (int i = 0; i < contactCounts.Length; i++)
        {
            contactCounts[i] = 0;
        }

        bodyContactCount = 0;
    }
}