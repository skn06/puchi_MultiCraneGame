
using System.Collections.Generic;
using UnityEngine;

public class ClawContactSensor : MonoBehaviour
{
    // 景品ごとの接触数を管理する。
    private readonly Dictionary<Rigidbody, int> touchingPrizes
        = new Dictionary<Rigidbody, int>();

    public bool IsTouchingPrize => touchingPrizes.Count > 0;

    [Header("Physical Contact Settings")]

    [SerializeField, Min(0f)]
    private float contactTolerance = 0.005f;

    private BoxCollider[] physicalBoxes;

    private void Awake()
    {
        physicalBoxes =
            GetComponentsInChildren<BoxCollider>(true);
    }

    // 現在この爪が接触しているすべての景品を取得する。
    public IEnumerable<Rigidbody> TouchingPrizes
        => touchingPrizes.Keys;

    // 現在触れている景品を1つ取得する。
    public Rigidbody AnyTouchingPrize
    {
        get
        {
            foreach (Rigidbody prize in touchingPrizes.Keys)
            {
                if (prize != null)
                {
                    return prize;
                }
            }

            return null;
        }
    }

    // 指定した景品にこの爪が触れているかを返す。
    public bool IsTouching(Rigidbody prize)
    {
        return prize != null
            && touchingPrizes.ContainsKey(prize);
    }

    public float MeasurePrizePenetration(
        bool refreshContacts = false)
    {
        if (physicalBoxes == null)
        {
            physicalBoxes =
                GetComponentsInChildren<BoxCollider>(true);
        }

        if (refreshContacts)
            touchingPrizes.Clear();

        Physics.SyncTransforms();

        float maxPenetration = 0f;

        foreach (BoxCollider box in physicalBoxes)
        {
            if (box == null ||
                !box.enabled ||
                box.isTrigger ||
                !box.gameObject.activeInHierarchy ||
                !box.name.StartsWith("PhysicalCollider_"))
                continue;

            Transform t = box.transform;

            Vector3 scale = t.lossyScale;

            scale = new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)
            );

            Vector3 halfExtents =
                Vector3.Scale(box.size * 0.5f, scale);

            if (refreshContacts)
                halfExtents += Vector3.one * contactTolerance;

            Collider[] others = Physics.OverlapBox(
                t.TransformPoint(box.center),
                halfExtents,
                t.rotation,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );

            foreach (Collider other in others)
            {
                Rigidbody prize = other.attachedRigidbody;

                if (prize == null ||
                    !prize.CompareTag("Prize"))
                    continue;

                if (Physics.GetIgnoreCollision(box, other) ||
                    Physics.GetIgnoreLayerCollision(
                        box.gameObject.layer,
                        other.gameObject.layer))
                    continue;

                if (refreshContacts)
                {
                    touchingPrizes[prize] = 1;

                    prize.constraints &=
                        ~RigidbodyConstraints.FreezeRotation;
                }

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
                    maxPenetration = Mathf.Max(
                        maxPenetration,
                        distance
                    );
                }
            }
        }

        return maxPenetration;
    }

    public void RefreshContacts()
    {
        MeasurePrizePenetration(true);
    }

    private void OnDisable()
    {
        touchingPrizes.Clear();
    }
}
