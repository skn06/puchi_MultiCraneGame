using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PrizeExitDetector : MonoBehaviour
{
    [SerializeField] private CraneUnit crane;

    [Header("Detection Delay")]
    [Tooltip("景品が取出口に入ってから取得表示を出すまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float detectionDelay = 1f;

    private readonly HashSet<Rigidbody> detectedPrizes =
        new HashSet<Rigidbody>();

    private int pendingNotifications = 0;

    public bool HasPendingNotifications =>
        pendingNotifications > 0;

    private void OnTriggerEnter(Collider other)
    {
        Rigidbody prize = other.attachedRigidbody;

        if (prize != null && prize.CompareTag("Prize"))
        {
            Debug.Log(
                name + " / 取出口進入：" + prize.name +
                " / 受付中：" +
                (crane != null && crane.CanAcceptPrizeDetection)
            );
        }

        TryDetectPrize(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryDetectPrize(other);
    }

    private void TryDetectPrize(Collider other)
    {
        Rigidbody prize = other.attachedRigidbody;

        if (prize == null ||
            !prize.CompareTag("Prize"))
            return;

        if (crane == null ||
            !crane.CanAcceptPrizeDetection)
            return;

        if (!detectedPrizes.Add(prize))
            return;

        pendingNotifications++;

        Debug.Log(
            name + " / 取得判定受付：" + prize.name
        );

        StartCoroutine(
            NotifyPrizeAfterDelay(prize)
        );
    }

    private IEnumerator NotifyPrizeAfterDelay(
        Rigidbody prize)
    {
        yield return new WaitForSeconds(detectionDelay);

        pendingNotifications =
            Mathf.Max(0, pendingNotifications - 1);

        if (crane != null && prize != null)
        {
            crane.NotifyPrizeDetected(prize);
        }
    }

    public void CollectPrizesInExit(
        List<Rigidbody> results)
    {
        results.Clear();

        BoxCollider exitBox =
            GetComponent<BoxCollider>();

        if (exitBox == null)
        {
            Debug.LogError(
                name + " / 取出口のBoxColliderがありません"
            );

            return;
        }

        Physics.SyncTransforms();

        Transform boxTransform = exitBox.transform;

        Vector3 center =
            boxTransform.TransformPoint(exitBox.center);

        Vector3 scale = boxTransform.lossyScale;

        Vector3 halfExtents = Vector3.Scale(
            exitBox.size * 0.5f,
            new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)
            )
        );

        Collider[] hits = Physics.OverlapBox(
            center,
            halfExtents,
            boxTransform.rotation,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider hit in hits)
        {
            Rigidbody prize = hit.attachedRigidbody;

            if (prize == null ||
                !prize.CompareTag("Prize"))
                continue;

            // 別の筐体の景品は取得対象にしない。
            if (crane != null &&
                crane.transform.parent != null &&
                !prize.transform.IsChildOf(
                    crane.transform.parent))
                continue;

            if (results.Contains(prize))
                continue;

            results.Add(prize);

            Debug.Log(
                name + " / 取得景品：" + prize.name
            );
        }

        Debug.Log(
            name + " / 今回の取得数：" + results.Count
        );
    }    

    public void ResetDetection()
    {
        StopAllCoroutines();

        detectedPrizes.Clear();
        pendingNotifications = 0;
    }
}