using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PrizeManager : MonoBehaviour
{
    [Header("Prizes")]
    [SerializeField] private Rigidbody[] prizes;

    [Header("Fixed Prize Scales")]
    [SerializeField, Min(0.01f)] private float bearScale = 0.55f;
    [SerializeField, Min(0.01f)] private float soccerScale = 0.55f;
    [SerializeField, Min(0.01f)] private float baseballScale = 0.45f;
    [SerializeField, Min(0.01f)] private float basketballScale = 0.65f;
    [SerializeField, Min(0.01f)] private float blueBowlingBallScale = 0.65f;
    [SerializeField, Min(0.01f)] private float orangeBowlingBallScale = 0.65f;
    [SerializeField, Min(0.01f)] private float golfScale = 0.35f;
    [SerializeField, Min(0.01f)] private float tennisScale = 0.40f;
    [SerializeField, Min(0.01f)] private float volleyballScale = 0.55f;
    [SerializeField, Min(0.01f)] private float footballScale = 0.75f;
    [SerializeField, Min(0.01f)] private float diceScale = 0.55f;
    [SerializeField, Min(0.01f)] private float rubiksCubeScale = 0.55f;
    [SerializeField, Min(0.01f)] private float pyraminxScale = 0.55f;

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

    [System.Serializable]
    private class PrizePhysicsProfile
    {
        public string prizeType;

        [Min(0.01f)]
        public float massMultiplier = 1f;

        [Min(0f)]
        public float staticFriction = 0.6f;

        [Min(0f)]
        public float dynamicFriction = 0.5f;

        [Range(0f, 1f)]
        public float bounciness = 0f;

        public PrizePhysicsProfile(
            string type,
            float mass,
            float staticMu,
            float dynamicMu,
            float bounce)
        {
            prizeType = type;
            massMultiplier = mass;
            staticFriction = staticMu;
            dynamicFriction = dynamicMu;
            bounciness = bounce;
        }
    }

    [Header("Prize Physics Settings")]

    [SerializeField, Min(0.01f)]
    private float referencePrizeScale = 0.4f;

    [SerializeField, Range(0f, 3f)]
    private float massSizeExponent = 3f;

    [SerializeField]
    private PrizePhysicsProfile[] prizePhysicsProfiles =
        CreateDefaultPhysicsProfiles();

    private float[] originalMasses;

    private readonly Dictionary<PrizePhysicsProfile, PhysicMaterial>
        runtimePrizeMaterials =
            new Dictionary<PrizePhysicsProfile, PhysicMaterial>();

    private static PrizePhysicsProfile[] CreateDefaultPhysicsProfiles()
    {
        return new PrizePhysicsProfile[]
        {
            new PrizePhysicsProfile("Bear",              0.7f, 1.0f, 0.9f, 0f),
            new PrizePhysicsProfile("Soccer",            1.0f, 0.8f, 0.7f, 0.3f),
            new PrizePhysicsProfile("Baseball",          1.1f, 0.7f, 0.6f, 0.2f),
            new PrizePhysicsProfile("Basketball",        1.2f, 0.9f, 0.8f, 0.4f),
            new PrizePhysicsProfile("BlueBowlingBall",   2.0f, 0.3f, 0.2f, 0.05f),
            new PrizePhysicsProfile("OrangeBowlingBall", 2.0f, 0.3f, 0.2f, 0.05f),
            new PrizePhysicsProfile("Golf",              1.2f, 0.4f, 0.3f, 0.4f),
            new PrizePhysicsProfile("Tennis",            0.6f, 0.9f, 0.8f, 0.3f),
            new PrizePhysicsProfile("Volleyball",        0.8f, 0.7f, 0.6f, 0.3f),
            new PrizePhysicsProfile("Football",          1.0f, 0.9f, 0.8f, 0.2f),
            new PrizePhysicsProfile("Dice",              1.3f, 0.5f, 0.4f, 0.1f),
            new PrizePhysicsProfile("RubiksCube",        1.2f, 0.5f, 0.4f, 0.05f),
            new PrizePhysicsProfile("Pyraminx",          0.9f, 0.5f, 0.4f, 0.05f)
        };
    }

    [ContextMenu("Initialize Prize Physics Profiles")]
    private void InitializePrizePhysicsProfiles()
    {
        prizePhysicsProfiles =
            CreateDefaultPhysicsProfiles();
    }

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

    public void ApplyDifficulty(bool freezeRotation)
    {
        freezeInitialRotation = freezeRotation;

        for (int i = 0; i < prizes.Length; i++)
        {
            if (prizes[i] == null) continue;

            float fixedScale = GetFixedPrizeScale(prizes[i]);

            Vector3 scale = Vector3.one * fixedScale;

            prizes[i].transform.localScale = scale;
            originalLocalScales[i] = scale;
        }
    }

    private float GetFixedPrizeScale(Rigidbody prize)
    {
        string prizeName = prize.name;

        if (prizeName.StartsWith(
            "Prize_",
            System.StringComparison.OrdinalIgnoreCase))
        {
            prizeName = prizeName.Substring(6);
        }

        if (MatchesPrizeType(prizeName, "TeddyRight") ||
            MatchesPrizeType(prizeName, "Bear"))
            return bearScale;

        if (MatchesPrizeType(prizeName, "Soccer"))
            return soccerScale;

        if (MatchesPrizeType(prizeName, "Baseball"))
            return baseballScale;

        if (MatchesPrizeType(prizeName, "Basketball"))
            return basketballScale;

        if (MatchesPrizeType(prizeName, "BlueBowlingBall"))
            return blueBowlingBallScale;

        if (MatchesPrizeType(prizeName, "OrangeBowlingBall"))
            return orangeBowlingBallScale;

        if (MatchesPrizeType(prizeName, "Golf"))
            return golfScale;

        if (MatchesPrizeType(prizeName, "Tennis"))
            return tennisScale;

        if (MatchesPrizeType(prizeName, "Volleyball"))
            return volleyballScale;

        if (MatchesPrizeType(prizeName, "Football"))
            return footballScale;

        if (MatchesPrizeType(prizeName, "Dice"))
            return diceScale;

        if (MatchesPrizeType(prizeName, "RubiksCube"))
            return rubiksCubeScale;

        if (MatchesPrizeType(prizeName, "Pyraminx"))
            return pyraminxScale;

        Debug.LogWarning(
            "景品のサイズ設定が未登録：" + prize.name);

        return 0.55f;
    }

    private static bool MatchesPrizeType(
        string prizeName, string prizeType)
    {
        return prizeName.StartsWith(
            prizeType,
            System.StringComparison.OrdinalIgnoreCase);
    }

    private void SaveInitialPrizeSettings()
    {
        if (prizes == null) return;

        int count = prizes.Length;

        originalParents = new Transform[count];
        originalMasses = new float[count];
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
            originalMasses[i] = prizes[i].mass;            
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

            ApplyPrizePhysics(i);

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

    private PrizePhysicsProfile FindPhysicsProfile(
        Rigidbody prize)
    {
        string prizeName = prize.name;

        if (prizeName.StartsWith(
            "Prize_",
            System.StringComparison.OrdinalIgnoreCase))
        {
            prizeName = prizeName.Substring(6);
        }

        foreach (PrizePhysicsProfile profile in prizePhysicsProfiles)
        {
            if (profile == null ||
                string.IsNullOrEmpty(profile.prizeType))
                continue;

            if (prizeName.StartsWith(
                profile.prizeType,
                System.StringComparison.OrdinalIgnoreCase))
            {
                return profile;
            }
        }

        return null;
    }

    private void ApplyPrizePhysics(int index)
    {
        Rigidbody prize = prizes[index];

        if (prize == null) return;

        PrizePhysicsProfile profile =
            FindPhysicsProfile(prize);

        if (profile == null)
        {
            Debug.LogWarning(
                "景品の物理設定が未登録：" + prize.name
            );

            return;
        }

        // 基準サイズに対する倍率から質量を計算する。
        float sizeRatio =
            Mathf.Abs(prize.transform.localScale.x)
            / Mathf.Max(0.01f, referencePrizeScale);

        prize.mass = Mathf.Max(
            0.01f,
            originalMasses[index]
            * profile.massMultiplier
            * Mathf.Pow(sizeRatio, massSizeExponent)
        );

        // 同じ種類の景品は共通の摩擦材を使用する。
        if (!runtimePrizeMaterials.TryGetValue(
            profile, out PhysicMaterial material))
        {
            material = new PhysicMaterial(
                "PrizePhysics_" + profile.prizeType
            );

            runtimePrizeMaterials.Add(profile, material);
        }

        material.staticFriction =
            profile.staticFriction;

        material.dynamicFriction =
            profile.dynamicFriction;

        material.bounciness =
            profile.bounciness;

        material.frictionCombine =
            PhysicMaterialCombine.Average;

        material.bounceCombine =
            PhysicMaterialCombine.Average;

        Collider[] colliders =
            prize.GetComponentsInChildren<Collider>(true);

        foreach (Collider collider in colliders)
        {
            if (collider.isTrigger)
                continue;

            Rigidbody owner =
                collider.GetComponentInParent<Rigidbody>(true);

            if (owner != prize)
                continue;

            collider.sharedMaterial = material;
        }

        prize.ResetCenterOfMass();
        prize.ResetInertiaTensor();
    }

    private void OnDestroy()
    {
        foreach (PhysicMaterial material
            in runtimePrizeMaterials.Values)
        {
            if (material != null)
                Destroy(material);
        }

        runtimePrizeMaterials.Clear();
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