using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PrizeManager : MonoBehaviour
{
    [Header("Prizes")]
    [SerializeField] private Rigidbody[] prizes;

    [Header("Spawn Points")]
    [SerializeField] private Transform[] spawnPoints;

    [Header("Prize Selection")]
    [SerializeField, Min(1)] private int prizeCount = 5;
    [SerializeField] private bool randomizePrizeSelection = true;
    [SerializeField, Min(0)] private int testStartIndex = 0;

    [Header("Random Settings")]
    [SerializeField] private bool randomizeOnStart = true;
    [SerializeField] private bool randomizeYRotation = true;

    [Header("Initial Pose Settings")]
    [SerializeField] private bool freezeInitialRotation = false;

    private Transform[] originalParents;
    private Vector3[] originalLocalScales;
    private Quaternion[] originalWorldRotations;

    private bool[] originalUseGravity;
    private bool[] originalIsKinematic;
    private bool[] originalDetectCollisions;

    private bool prizesVisible = true;

    private readonly HashSet<Rigidbody> selectedPrizes
        = new HashSet<Rigidbody>();

    private void Awake()
    {
        SaveInitialPrizeSettings();
    }

    private void Start()
    {
        if (randomizeOnStart)
        {
            ResetAndRandomizePrizes();
        }
    }

    public bool AreActivePrizesSettled(
        float linearLimit, float angularLimit)
    {
        foreach (Rigidbody prize in prizes)
        {
            if (prize == null ||
                !prize.gameObject.activeInHierarchy ||
                prize.isKinematic)
                continue;

            if (!prize.IsSleeping() &&
                (prize.velocity.sqrMagnitude >
                    linearLimit * linearLimit ||
                 prize.angularVelocity.sqrMagnitude >
                    angularLimit * angularLimit))
            {
                return false;
            }
        }

        return true;
    }

    public void SetPrizesActive(bool active)
    {
        prizesVisible = active;

        foreach (Rigidbody prize in prizes)
        {
            if (prize == null) continue;

            prize.gameObject.SetActive(
                active && selectedPrizes.Contains(prize));
        }
    }

    public void ApplyDifficulty(
        float prizeScale,
        bool freezeRotation)
    {
        freezeInitialRotation = freezeRotation;

        for (int i = 0; i < prizes.Length; i++)
        {
            if (prizes[i] == null) continue;

            Vector3 scale = Vector3.one * prizeScale;

            prizes[i].transform.localScale = scale;
            originalLocalScales[i] = scale;
        }
    }

    private void SaveInitialPrizeSettings()
    {
        if (prizes == null) return;

        int count = prizes.Length;

        originalParents = new Transform[count];
        originalLocalScales = new Vector3[count];
        originalWorldRotations = new Quaternion[count];

        originalUseGravity = new bool[count];
        originalIsKinematic = new bool[count];
        originalDetectCollisions = new bool[count];

        for (int i = 0; i < count; i++)
        {
            if (prizes[i] == null) continue;

            Transform prizeTransform = prizes[i].transform;

            originalParents[i] = prizeTransform.parent;
            originalLocalScales[i] = prizeTransform.localScale;
            originalWorldRotations[i] = prizeTransform.rotation;

            originalUseGravity[i] = prizes[i].useGravity;
            originalIsKinematic[i] = prizes[i].isKinematic;
            originalDetectCollisions[i] = prizes[i].detectCollisions;
        }
    }

    public void ResetAndRandomizePrizes()
    {
        if (prizes == null || prizes.Length == 0) return;
        if (spawnPoints == null) return;

        List<int> prizeOrder = new List<int>();
        List<Transform> validPoints = new List<Transform>();

        HashSet<Rigidbody> registeredPrizes
            = new HashSet<Rigidbody>();

        // 有効な景品のみ登録する。
        for (int i = 0; i < prizes.Length; i++)
        {
            if (prizes[i] != null &&
                registeredPrizes.Add(prizes[i]))
            {
                prizeOrder.Add(i);
            }
        }

        foreach (Transform point in spawnPoints)
        {
            if (point != null && !validPoints.Contains(point))
            {
                validPoints.Add(point);
            }
        }

        int count = Mathf.Min(
            prizeCount,
            Mathf.Min(prizeOrder.Count, validPoints.Count));

        if (count <= 0) return;

        selectedPrizes.Clear();

        // 景品の選択順序を決める。
        if (randomizePrizeSelection)
        {
            Shuffle(prizeOrder);
        }
        else
        {
            int start = testStartIndex % prizeOrder.Count;

            List<int> testOrder = new List<int>();

            for (int i = 0; i < prizeOrder.Count; i++)
            {
                testOrder.Add(
                    prizeOrder[(start + i) % prizeOrder.Count]);
            }

            prizeOrder = testOrder;
        }

        // 配置場所はランダムにする。
        Shuffle(validPoints);

        // 全景品を一旦非表示にして初期状態へ戻す。
        foreach (int i in prizeOrder)
        {
            Rigidbody prize = prizes[i];

            if (!prize.isKinematic)
            {
                prize.velocity = Vector3.zero;
                prize.angularVelocity = Vector3.zero;
            }

            prize.isKinematic = true;
            prize.detectCollisions = false;
            prize.useGravity = false;

            prize.gameObject.SetActive(false);

            Transform prizeTransform = prize.transform;

            prizeTransform.SetParent(originalParents[i], true);
            prizeTransform.localScale = originalLocalScales[i];
            prizeTransform.rotation = originalWorldRotations[i];
        }

        // 選択された景品だけを配置する。
        for (int j = 0; j < count; j++)
        {
            int i = prizeOrder[j];

            Rigidbody prize = prizes[i];
            Transform prizeTransform = prize.transform;

            prizeTransform.position = validPoints[j].position;

            if (randomizeYRotation)
            {
                prizeTransform.rotation =
                    Quaternion.AngleAxis(
                        Random.Range(0f, 360f),
                        Vector3.up)
                    * originalWorldRotations[i];
            }

            selectedPrizes.Add(prize);

            Debug.Log("出現景品：" + prize.name);
        }

        // 物理設定を復元する。
        foreach (int i in prizeOrder)
        {
            Rigidbody prize = prizes[i];

            prize.constraints = freezeInitialRotation
                ? RigidbodyConstraints.FreezeRotation
                : RigidbodyConstraints.None;

            prize.detectCollisions = originalDetectCollisions[i];
            prize.useGravity = originalUseGravity[i];
            prize.isKinematic = originalIsKinematic[i];

            prize.gameObject.SetActive(
                prizesVisible && selectedPrizes.Contains(prize));
        }

        Physics.SyncTransforms();

        Debug.Log("出現景品数：" + count);
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }
}