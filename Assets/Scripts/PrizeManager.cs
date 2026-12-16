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

    [System.Serializable]
    private class DifficultyLayout
    {
        [Min(0)] public int bearCount;
        [Min(0)] public int otherPrizeCount;
        [Min(0f)] public float minimumPrizeGap;
        public bool allowStacking;
        public bool randomizeFullRotation;
        public bool freezeInitialRotation;
        [Min(0.005f)] public float dropHeight;
        [Min(0.1f)] public float maximumSpawnTop;

        [Range(0f, 1f)]
        public float minimumSpawnHeightRatio = 0.1f;

        [Range(0f, 1f)]
        public float maximumSpawnHeightRatio = 0.8f;

        public DifficultyLayout(
            int bears,
            int others,
            float gap,
            bool stack,
            bool fullRotation,
            bool freeze,
            float drop,
            float top)
        {
            bearCount = bears;
            otherPrizeCount = others;
            minimumPrizeGap = gap;
            allowStacking = stack;
            randomizeFullRotation = fullRotation;
            freezeInitialRotation = freeze;
            dropHeight = drop;
            maximumSpawnTop = top;
        }
    }

    [Header("Difficulty Layouts")]
    [SerializeField] private DifficultyLayout easyLayout =
        new DifficultyLayout(
            3, 2, 0.30f, false, false, true, 0.05f, 3f);

    [SerializeField] private DifficultyLayout normalLayout =
        new DifficultyLayout(
            5, 7, 0.05f, true, true, false, 0.15f, 3f);

    [SerializeField] private DifficultyLayout hardLayout =
        new DifficultyLayout(
            6, 12, 0.05f, true, true, false, 0.25f, 3f);

    [System.Serializable]
    private class DuplicateRule
    {
        [Min(1)] public int maxTotal;
        [Min(1)] public int maxDuplicates;

        public DuplicateRule(int total, int duplicates)
        {
            maxTotal = total;
            maxDuplicates = duplicates;
        }
    }

    [Header("Duplicate Rules")]
    [SerializeField] private DuplicateRule[] bearDuplicateRules =
    {
        new DuplicateRule(4, 1),
        new DuplicateRule(9, 2),
        new DuplicateRule(14, 3),
        new DuplicateRule(19, 4),
        new DuplicateRule(24, 5)
    };

    [SerializeField] private DuplicateRule[] otherPrizeDuplicateRules =
    {
        new DuplicateRule(7, 1),
        new DuplicateRule(14, 2),
        new DuplicateRule(21, 3),
        new DuplicateRule(28, 4),
        new DuplicateRule(35, 5)
    };

    [Header("Placement Settings")]

    [SerializeField]
    private CraneUnit placementCrane;

    [SerializeField]
    private Transform cabinetBody;

    [SerializeField, Min(0.01f)]
    private float floorTolerance = 0.10f;

    [SerializeField, Min(1)]
    private int maximumPlacementAttempts = 200;

    [SerializeField, Min(1)]
    private int maximumLayoutAttempts = 6;

    [Header("Natural Drop Settings")]

    [SerializeField, Min(0f)]
    private float spawnSafetyMargin = 0.03f;

    [SerializeField, Min(0f)]
    private float naturalDropInterval = 0.12f;

    [SerializeField, Min(1)]
    private int naturalDropRetryLimit = 15;

    private Coroutine naturalDropTestRoutine;
    private bool naturalDropCompleted;

    [Header("Single Prize Test")]

    [SerializeField]
    private bool singlePrizeTest = false;

    [SerializeField, Min(0)]
    private int singleTestPrizeIndex = 0;

    [SerializeField, Min(0)]
    private int singleTestSpawnPointIndex = 0;

    [SerializeField, Range(0f, 360f)]
    private float singleTestYaw = 0f;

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

    // 筐体内の配置計算用参照を取得する。
    private void ResolvePlacementReferences()
    {
        Transform station = transform.parent;

        if (station == null)
            return;

        if (placementCrane == null)
        {
            placementCrane =
                station.GetComponentInChildren<CraneUnit>(true);
        }

        if (cabinetBody == null)
        {
            cabinetBody =
                station.Find("ClawMachine/SM_Body");
        }
    }

    // 配置可能範囲を確認するためのテスト。
    [ContextMenu("Test Spawn Geometry")]
    private void TestSpawnGeometry()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "Playモードで実行してください。");

            return;
        }

        ResolvePlacementReferences();

        PrizeSpawnPlanner testPlanner =
            new PrizeSpawnPlanner(floorTolerance);

        if (!testPlanner.Initialize(
                placementCrane,
                cabinetBody,
                spawnPoints,
                out string error))
        {
            Debug.LogError(name + " / " + error);
        }
    }

    // ランダム配置用の景品原本と複製の管理。
    private int layoutSourceCount;

    private readonly List<int> layoutPoolSources =
        new List<int>();

    private readonly List<Transform[]> layoutPoolParts =
        new List<Transform[]>();

    private readonly List<int[]> layoutPoolLayers =
        new List<int[]>();

    private PrizeSpawnPlanner activeLayoutPlanner;
    private DifficultyLayout activeLayoutSettings;
    private int activeLayoutIndex;
    private int activeLayoutExpectedCount;

    private void InitializeLayoutPool()
    {
        layoutSourceCount = prizes != null
            ? prizes.Length : 0;

        for (int i = 0; i < layoutSourceCount; i++)
        {
            layoutPoolSources.Add(i);
            CaptureLayoutLayers(prizes[i]);
        }
    }

    private void CaptureLayoutLayers(Rigidbody prize)
    {
        Transform[] parts = prize != null
            ? prize.GetComponentsInChildren<Transform>(true)
            : new Transform[0];

        int[] layers = new int[parts.Length];

        for (int i = 0; i < parts.Length; i++)
            layers[i] = parts[i].gameObject.layer;

        layoutPoolParts.Add(parts);
        layoutPoolLayers.Add(layers);
    }

    // 全景品を元の親・サイズ・姿勢・Layerに戻す。
    private void ResetLayoutPool()
    {
        selectedPrizes.Clear();

        for (int i = 0; i < prizes.Length; i++)
        {
            Rigidbody prize = prizes[i];

            if (prize == null)
                continue;

            if (!prize.isKinematic)
            {
                prize.velocity = Vector3.zero;
                prize.angularVelocity = Vector3.zero;
            }

            prize.isKinematic = true;
            prize.detectCollisions = false;
            prize.useGravity = false;

            prize.gameObject.SetActive(false);

            Transform t = prize.transform;

            t.SetParent(originalParents[i], false);
            t.localScale = originalLocalScales[i];
            t.rotation = originalWorldRotations[i];

            prize.mass = originalMasses[i];
            prize.constraints = RigidbodyConstraints.None;

            Transform[] parts = layoutPoolParts[i];
            int[] layers = layoutPoolLayers[i];

            for (int j = 0; j < parts.Length; j++)
            {
                if (parts[j] != null)
                    parts[j].gameObject.layer = layers[j];
            }
        }
    }

    // 未使用の同種景品を再利用し、不足時だけ複製する。
    private int RentLayoutPrize(int source)
    {
        for (int i = 0; i < prizes.Length; i++)
        {
            if (layoutPoolSources[i] == source &&
                prizes[i] != null &&
                !selectedPrizes.Contains(prizes[i]))
            {
                return i;
            }
        }

        Rigidbody clone = Instantiate(
            prizes[source],
            originalParents[source]);

        clone.name = prizes[source].name;
        clone.gameObject.SetActive(false);

        int index = prizes.Length;
        int length = index + 1;

        System.Array.Resize(ref prizes, length);
        System.Array.Resize(ref originalParents, length);
        System.Array.Resize(ref originalLocalScales, length);
        System.Array.Resize(ref originalWorldRotations, length);
        System.Array.Resize(ref originalMasses, length);
        System.Array.Resize(ref originalUseGravity, length);
        System.Array.Resize(ref originalIsKinematic, length);
        System.Array.Resize(ref originalDetectCollisions, length);

        prizes[index] = clone;

        originalParents[index] =
            originalParents[source];

        originalLocalScales[index] =
            originalLocalScales[source];

        originalWorldRotations[index] =
            originalWorldRotations[source];

        originalMasses[index] =
            originalMasses[source];

        originalUseGravity[index] =
            originalUseGravity[source];

        originalIsKinematic[index] =
            originalIsKinematic[source];

        originalDetectCollisions[index] =
            originalDetectCollisions[source];

        layoutPoolSources.Add(source);
        CaptureLayoutLayers(clone);

        return index;
    }

    // クマとその他の景品を分類する。
    private static bool IsLayoutBear(Rigidbody prize)
    {
        return prize.name.StartsWith(
            "Prize_TeddyRight",
            System.StringComparison.OrdinalIgnoreCase);
    }

    // 重複判定用の種類名。
    private static string GetLayoutDuplicateKey(
        Rigidbody prize)
    {
        if (prize.name.StartsWith(
                "Prize_BlueBowlingBall") ||
            prize.name.StartsWith(
                "Prize_OrangeBowlingBall"))
        {
            return "BowlingBall";
        }

        return prize.name;
    }

    // Inspectorの重複制限テーブルから上限を取得する。
    private static bool TryGetLayoutDuplicateLimit(
        int count,
        DuplicateRule[] rules,
        out int limit)
    {
        limit = 0;

        if (count == 0)
            return true;

        if (rules == null || rules.Length == 0)
            return false;

        int previousTotal = 0;

        foreach (DuplicateRule rule in rules)
        {
            if (rule == null ||
                rule.maxTotal <= previousTotal ||
                rule.maxDuplicates < 1)
            {
                return false;
            }

            previousTotal = rule.maxTotal;
        }

        foreach (DuplicateRule rule in rules)
        {
            if (count <= rule.maxTotal)
            {
                limit = rule.maxDuplicates;
                return true;
            }
        }

        DuplicateRule last =
            rules[rules.Length - 1];

        limit = last.maxDuplicates;

        // 最終行を超える個数にも対応する。
        if (rules.Length >= 2)
        {
            DuplicateRule previous =
                rules[rules.Length - 2];

            int step =
                last.maxTotal - previous.maxTotal;

            int increase = Mathf.Max(
                0,
                last.maxDuplicates -
                previous.maxDuplicates);

            limit += Mathf.CeilToInt(
                (count - last.maxTotal) /
                (float)step) * increase;
        }

        return true;
    }

    // 指定分類から重複制限を守って景品を抽選する。
    private bool TryDrawLayoutCategory(
        bool bears,
        int count,
        DuplicateRule[] rules,
        List<int> result)
    {
        if (count == 0)
            return true;

        if (!TryGetLayoutDuplicateLimit(
                count, rules, out int limit))
        {
            Debug.LogWarning(
                "重複制限テーブルの設定が不正です。");

            return false;
        }

        Dictionary<string, List<int>> groups =
            new Dictionary<string, List<int>>();

        List<string> available =
            new List<string>();

        for (int n = 0; n < layoutSourceCount; n++)
        {
            int i = randomizePrizeSelection
                ? n
                : (n + testStartIndex) % layoutSourceCount;

            Rigidbody prize = prizes[i];

            if (prize == null ||
                IsLayoutBear(prize) != bears)
                continue;

            string key =
                GetLayoutDuplicateKey(prize);

            if (!groups.TryGetValue(
                    key, out List<int> variants))
            {
                variants = new List<int>();

                groups.Add(key, variants);
                available.Add(key);
            }

            variants.Add(i);
        }

        if ((long)available.Count * limit < count)
        {
            Debug.LogWarning(
                (bears ? "クマ" : "その他") +
                "の重複上限では必要数を確保できません。");

            return false;
        }

        Dictionary<string, int> used =
            new Dictionary<string, int>();

        for (int n = 0; n < count; n++)
        {
            int pick = randomizePrizeSelection
                ? Random.Range(0, available.Count)
                : 0;

            string key = available[pick];

            List<int> variants = groups[key];

            int source = variants[
                randomizePrizeSelection
                    ? Random.Range(0, variants.Count)
                    : 0];

            int index = RentLayoutPrize(source);

            selectedPrizes.Add(prizes[index]);
            result.Add(index);

            used.TryGetValue(key, out int amount);

            amount++;
            used[key] = amount;

            if (amount >= limit)
                available.RemoveAt(pick);
        }

        return true;
    }

    private bool TryPrepareSinglePrizeTest()
    {
        int i = singleTestPrizeIndex;

        if (i < 0 || i >= layoutSourceCount ||
            prizes[i] == null)
        {
            Debug.LogWarning("テスト景品番号が不正です。");
            return false;
        }

        if (spawnPoints == null ||
            singleTestSpawnPointIndex < 0 ||
            singleTestSpawnPointIndex >= spawnPoints.Length ||
            spawnPoints[singleTestSpawnPointIndex] == null)
        {
            Debug.LogWarning("テスト配置位置が不正です。");
            return false;
        }

        ApplyDifficulty(false);

        ResetLayoutPool();

        activeLayoutIndex = 1;
        activeLayoutSettings = normalLayout;
        activeLayoutExpectedCount = 1;

        Rigidbody prize = prizes[i];

        selectedPrizes.Add(prize);

        prize.isKinematic = true;
        prize.useGravity = false;
        prize.detectCollisions = true;

        prize.transform.position =
            spawnPoints[singleTestSpawnPointIndex].position;

        prize.transform.rotation =
            Quaternion.AngleAxis(
                singleTestYaw, Vector3.up)
            * originalWorldRotations[i];

        prize.gameObject.SetActive(true);

        ApplyPrizePhysics(i);

        prize.constraints =
            RigidbodyConstraints.None;

        prize.detectCollisions =
            originalDetectCollisions[i];

        prize.useGravity =
            originalUseGravity[i];

        prize.isKinematic =
            originalIsKinematic[i];

        if (!prize.isKinematic)
        {
            prize.velocity = Vector3.zero;
            prize.angularVelocity = Vector3.zero;
        }

        prizesVisible = true;

        Physics.SyncTransforms();

        Debug.Log(
            transform.parent.name +
            " / NORMAL単体テスト：" + prize.name +
            " / Mass：" + prize.mass.ToString("F3"));

        return true;
    }

    // 難易度に応じた景品の抽選・配置を実行する。
    public bool TryPrepareRandomLayout(int difficultyIndex)
    {
        if (difficultyIndex < 0 ||
            difficultyIndex > 2 ||
            layoutSourceCount == 0)
            return false;

        DifficultyLayout layout =
            difficultyIndex == 0 ? easyLayout :
            difficultyIndex == 1 ? normalLayout :
                                   hardLayout;

        activeLayoutExpectedCount =
            layout.bearCount + layout.otherPrizeCount;

        if (layout.bearCount < 0 ||
            layout.otherPrizeCount < 0 ||
            activeLayoutExpectedCount <= 0)
        {
            Debug.LogWarning("景品数の設定が不正です。");
            return false;
        }

        // 既存の種類別固定Scale設定を使用する。
        activeLayoutSettings = layout;
        activeLayoutIndex = difficultyIndex;

        // EASYでは既存の固定SpawnPointを使用する。
        List<Transform> fixedPoints =
            new List<Transform>();

        if (difficultyIndex == 0)
        {
            if (spawnPoints != null)
            {
                foreach (Transform point in spawnPoints)
                {
                    if (point != null &&
                        !fixedPoints.Contains(point))
                    {
                        fixedPoints.Add(point);
                    }
                }
            }

            if (activeLayoutExpectedCount > fixedPoints.Count)
            {
                Debug.LogWarning(
                    "EASYの景品数が固定SpawnPoint数を超えています。");

                return false;
            }
        }

        ApplyDifficulty(layout.freezeInitialRotation);

        ResetLayoutPool();
        ResolvePlacementReferences();

        activeLayoutPlanner =
            new PrizeSpawnPlanner(floorTolerance);

        if (!activeLayoutPlanner.Initialize(
                placementCrane,
                cabinetBody,
                spawnPoints,
                out string error))
        {
            Debug.LogError(error);
            return false;
        }

        for (int attempt = 0;
             attempt < Mathf.Max(1, maximumLayoutAttempts);
             attempt++)
        {
            ResetLayoutPool();

            List<int> selected = new List<int>();

            if (!TryDrawLayoutCategory(
                    true,
                    layout.bearCount,
                    bearDuplicateRules,
                    selected) ||
                !TryDrawLayoutCategory(
                    false,
                    layout.otherPrizeCount,
                    otherPrizeDuplicateRules,
                    selected))
            {
                ResetLayoutPool();
                return false;
            }

            Shuffle(selected);

            List<Bounds> placed = new List<Bounds>();


            int fixedPointIndex = 0;

            if (difficultyIndex == 0)
                Shuffle(fixedPoints);            

            bool success = true;

            foreach (int i in selected)
            {
                Rigidbody prize = prizes[i];

                prize.isKinematic = true;
                prize.useGravity = false;
                prize.detectCollisions = true;

                prize.gameObject.SetActive(true);

                if (layout.randomizeFullRotation)
                {
                    prize.transform.rotation =
                        Random.rotationUniform *
                        originalWorldRotations[i];
                }
                else if (randomizeYRotation)
                {
                    prize.transform.rotation =
                        Quaternion.AngleAxis(
                            Random.Range(0f, 360f),
                            Vector3.up)
                        * originalWorldRotations[i];
                }

                // EASYは従来の固定座標に配置する。
                if (difficultyIndex == 0)
                {
                    prize.transform.position =
                        fixedPoints[fixedPointIndex].position;

                    fixedPointIndex++;
                    continue;
                }

                if (!activeLayoutPlanner.TryPlace(
                        prize,
                        placed,
                        layout.minimumPrizeGap,
                        layout.allowStacking,
                        layout.dropHeight,
                        layout.maximumSpawnTop,
                        maximumPlacementAttempts))
                {
                    success = false;
                    break;
                }
            }

            if (!success)
                continue;

            // 全景品の配置が成功してから物理演算を開始する。
            prizesVisible = true;

            foreach (int i in selected)
            {
                Rigidbody prize = prizes[i];

                ApplyPrizePhysics(i);

                prize.constraints =
                    layout.freezeInitialRotation
                        ? RigidbodyConstraints.FreezeRotation
                        : RigidbodyConstraints.None;

                prize.detectCollisions =
                    originalDetectCollisions[i];

                prize.useGravity =
                    originalUseGravity[i];

                prize.isKinematic =
                    originalIsKinematic[i];

                if (!prize.isKinematic)
                {
                    prize.velocity = Vector3.zero;
                    prize.angularVelocity = Vector3.zero;
                }

                Debug.Log(
                    transform.parent.name +
                    " / 出現景品：" + prize.name);
            }

            Physics.SyncTransforms();

            Debug.Log(
                transform.parent.name +
                " / 配置成功：合計 " + selected.Count +
                " / クマ " + layout.bearCount +
                " / その他 " + layout.otherPrizeCount);

            return true;
        }

        ResetLayoutPool();

        Debug.LogWarning(
            transform.parent.name +
            " / 景品配置失敗：指定数を配置できません。");

        return false;
    }

    // 初期配置が落下・安定した後の有効性を確認する。
    public bool IsInitialRandomLayoutValid()
    {
        if (activeLayoutPlanner == null ||
            selectedPrizes.Count != activeLayoutExpectedCount)
            return false;

        Physics.SyncTransforms();

        bool valid = true;

        foreach (Rigidbody prize in selectedPrizes)
        {
            if (!activeLayoutPlanner.IsValidAfterSettling(prize))
                valid = false;
        }

        return valid;
    }

    [ContextMenu("Test Random Layout - EASY")]
    private void TestEasyRandomLayout()
    {
        TestRandomLayout(0);
    }

    [ContextMenu("Test Random Layout - NORMAL")]
    private void TestNormalRandomLayout()
    {
        TestRandomLayout(1);
    }

    [ContextMenu("Test Random Layout - HARD")]
    private void TestHardRandomLayout()
    {
        TestRandomLayout(2);
    }

    private void TestRandomLayout(int difficultyIndex)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "Playモードで実行してください。");

            return;
        }

        // 前の配置テストが実行中なら停止する。
        if (naturalDropTestRoutine != null)
        {
            StopCoroutine(naturalDropTestRoutine);
            naturalDropTestRoutine = null;
        }

        naturalDropCompleted = false;

        // EASYは既存の固定8点方式を維持する。
        if (difficultyIndex == 0)
        {
            naturalDropCompleted =
                TryPrepareRandomLayout(0);

            return;
        }

        // NORMAL・HARDは自然落下方式。
        naturalDropTestRoutine = StartCoroutine(
            RunNaturalDropTest(difficultyIndex));
    }

    private System.Collections.IEnumerator
        RunNaturalDropTest(int difficultyIndex)
    {
        yield return PrepareNaturalRandomLayout(
            difficultyIndex,
            success => naturalDropCompleted = success);

        naturalDropTestRoutine = null;
    }

    [ContextMenu("Check Random Layout")]
    private void CheckRandomLayout()
    {
        if (!Application.isPlaying)
            return;

        if (!naturalDropCompleted)
        {
            Debug.LogWarning(
                "景品生成が未完了、または失敗しています。");

            return;
        }

        Physics.SyncTransforms();

        int activeCount = 0;
        int outsideCount = 0;

        foreach (Rigidbody prize in selectedPrizes)
        {
            if (prize == null ||
                !prize.gameObject.activeInHierarchy)
                continue;

            activeCount++;

            // NORMAL・HARDは筐体外への逸脱のみ確認。
            if (activeLayoutIndex != 0 &&
                activeLayoutPlanner.IsOutsideNaturalCabinet(prize))
            {
                outsideCount++;

                Debug.LogWarning(
                    "筐体外への逸脱：" + prize.name);
            }
        }

        bool valid =
            activeCount == activeLayoutExpectedCount &&
            outsideCount == 0;

        Debug.Log(
            transform.parent.name +
            " / 配置検証：" +
            (valid ? "OK" : "NG") +
            " / 景品数：" + activeCount +
            " / 筐体外：" + outsideCount);
    }

    // 初期配置の条件を満たさない景品を再配置する。
    public bool TryRepairInitialRandomLayout()
    {
        if (activeLayoutPlanner == null ||
            activeLayoutSettings == null ||
            selectedPrizes.Count != activeLayoutExpectedCount)
            return false;

        DifficultyLayout layout = activeLayoutSettings;

        Physics.SyncTransforms();

        List<Rigidbody> invalidPrizes =
            new List<Rigidbody>();

        foreach (Rigidbody prize in selectedPrizes)
        {
            if (!activeLayoutPlanner.IsValidAfterSettling(prize))
                invalidPrizes.Add(prize);
        }

        if (invalidPrizes.Count == 0)
        {
            Debug.Log(
                transform.parent.name +
                " / 再配置不要");

            return true;
        }

        // EASYは連続座標を使用せず、
        // 固定SpawnPointから再抽選する。
        if (activeLayoutIndex == 0)
            return TryPrepareRandomLayout(0);

        int repaired = 0;

        foreach (Rigidbody prize in invalidPrizes)
        {
            if (prize == null ||
                !prize.gameObject.activeInHierarchy)
                continue;

            List<Bounds> placed = new List<Bounds>();

            Physics.SyncTransforms();

            // 他の景品の現在位置を取得する。
            foreach (Rigidbody other in selectedPrizes)
            {
                if (other == prize)
                    continue;

                if (activeLayoutPlanner.TryGetPlacementBounds(
                        other, out Bounds bounds))
                {
                    placed.Add(bounds);
                }
            }

            bool wasKinematic = prize.isKinematic;
            bool usedGravity = prize.useGravity;
            bool detectedCollisions = prize.detectCollisions;

            if (!prize.isKinematic)
            {
                prize.velocity = Vector3.zero;
                prize.angularVelocity = Vector3.zero;
            }

            prize.isKinematic = true;
            prize.useGravity = false;
            prize.detectCollisions = true;

            // 現在の姿勢を維持して再配置する。
            bool success = activeLayoutPlanner.TryPlace(
                prize,
                placed,
                layout.minimumPrizeGap,
                layout.allowStacking,
                layout.dropHeight,
                layout.maximumSpawnTop,
                maximumPlacementAttempts
            );

            prize.detectCollisions = detectedCollisions;
            prize.useGravity = usedGravity;
            prize.isKinematic = wasKinematic;

            if (success)
            {
                repaired++;

                Debug.Log(
                    transform.parent.name +
                    " / 再配置成功：" + prize.name);
            }
        }

        Physics.SyncTransforms();

        Debug.Log(
            transform.parent.name +
            " / 再配置結果：" + repaired +
            " / " + invalidPrizes.Count);

        return repaired == invalidPrizes.Count;
    }

    private void RepairRandomLayoutTest()
    {
        if (!Application.isPlaying)
            return;

        if (!AreActivePrizesSettled(0.15f, 0.4f))
        {
            Debug.LogWarning(
                "景品が静止してから再配置してください。");

            return;
        }

        TryRepairInitialRandomLayout();
    }

    // 全原本景品から最大半径Xを取得する。
    private bool TryCalculateMaximumPrizeRadius(
        out float maximumRadius)
    {
        maximumRadius = 0f;

        for (int i = 0; i < layoutSourceCount; i++)
        {
            Rigidbody prize = prizes[i];

            if (prize == null)
                continue;

            prize.isKinematic = true;
            prize.useGravity = false;
            prize.detectCollisions = true;

            prize.gameObject.SetActive(true);

            bool success =
                activeLayoutPlanner.TryGetNaturalRadius(
                    prize, out float radius);

            prize.gameObject.SetActive(false);
            prize.detectCollisions = false;

            if (!success)
            {
                Debug.LogWarning(
                    "景品半径取得失敗：" + prize.name);

                return false;
            }

            maximumRadius =
                Mathf.Max(maximumRadius, radius);
        }

        return maximumRadius > 0f;
    }

    // NORMAL・HARDの自然落下方式。
    public System.Collections.IEnumerator
        PrepareNaturalRandomLayout(
            int difficultyIndex,
            System.Action<bool> completed)
    {
        naturalDropCompleted = false;

        if (singlePrizeTest && difficultyIndex == 1)
        {
            naturalDropCompleted = TryPrepareSinglePrizeTest();
            completed?.Invoke(naturalDropCompleted);
            yield break;
        }

        if (difficultyIndex != 1 &&
            difficultyIndex != 2)
        {
            completed?.Invoke(false);
            yield break;
        }
        DifficultyLayout layout =
            difficultyIndex == 1
                ? normalLayout
                : hardLayout;

        activeLayoutIndex = difficultyIndex;
        activeLayoutSettings = layout;

        activeLayoutExpectedCount =
            layout.bearCount + layout.otherPrizeCount;

        if (layout.bearCount < 0 ||
            layout.otherPrizeCount < 0 ||
            activeLayoutExpectedCount <= 0)
        {
            Debug.LogWarning("景品数の設定が不正です。");

            completed?.Invoke(false);
            yield break;
        }

        // 既存の固定Scale・物理設定を維持する。
        ApplyDifficulty(layout.freezeInitialRotation);

        ResetLayoutPool();
        ResolvePlacementReferences();

        activeLayoutPlanner =
            new PrizeSpawnPlanner(floorTolerance);

        if (!activeLayoutPlanner.Initialize(
                placementCrane,
                cabinetBody,
                spawnPoints,
                out string error))
        {
            Debug.LogError(error);

            completed?.Invoke(false);
            yield break;
        }

        // 全17原本景品から最大半径を計算する。
        if (!TryCalculateMaximumPrizeRadius(
                out float maximumRadius))
        {
            ResetLayoutPool();

            completed?.Invoke(false);
            yield break;
        }

        if (!activeLayoutPlanner.InitializeNaturalDropArea(
                placementCrane,
                cabinetBody,
                maximumRadius,
                spawnSafetyMargin,
                layout.minimumSpawnHeightRatio,
                layout.maximumSpawnHeightRatio))
        {
            ResetLayoutPool();

            completed?.Invoke(false);
            yield break;
        }

        List<int> selected = new List<int>();

        // 既存の抽選・重複制限・複製処理を使用する。
        if (!TryDrawLayoutCategory(
                true,
                layout.bearCount,
                bearDuplicateRules,
                selected) ||
            !TryDrawLayoutCategory(
                false,
                layout.otherPrizeCount,
                otherPrizeDuplicateRules,
                selected))
        {
            ResetLayoutPool();

            completed?.Invoke(false);
            yield break;
        }

        Shuffle(selected);

        prizesVisible = true;

        List<Rigidbody> released =
            new List<Rigidbody>();

        List<Bounds> initialDropBounds =
            new List<Bounds>();

        foreach (int i in selected)
        {
            Rigidbody prize = prizes[i];

            prize.isKinematic = true;
            prize.useGravity = false;
            prize.detectCollisions = true;

            if (layout.randomizeFullRotation)
            {
                prize.transform.rotation =
                    Random.rotationUniform *
                    originalWorldRotations[i];
            }
            else if (randomizeYRotation)
            {
                prize.transform.rotation =
                    Quaternion.AngleAxis(
                        Random.Range(0f, 360f),
                        Vector3.up)
                    * originalWorldRotations[i];
            }

            bool placed = false;

            for (int retry = 0;
                 retry < naturalDropRetryLimit;
                 retry++)
            {
                List<Bounds> occupied =
                    new List<Bounds>();

                Physics.SyncTransforms();

                // 既に落下中の景品の現在位置を取得する。
                foreach (Rigidbody other in released)
                {
                    if (activeLayoutPlanner.TryGetPlacementBounds(
                            other, out Bounds bounds))
                    {
                        occupied.Add(bounds);
                    }
                }

                prize.gameObject.SetActive(true);

                if (difficultyIndex == 1)
                {
                    float minimumGap = Mathf.Max(
                        0f, layout.minimumPrizeGap);

                    for (int attempt = 0;
                         attempt < maximumPlacementAttempts;
                         attempt++)
                    {
                        if (!activeLayoutPlanner.TryPlaceNaturalDrop(
                                prize,
                                occupied,
                                1))
                        {
                            continue;
                        }

                        Physics.SyncTransforms();

                        if (!activeLayoutPlanner.TryGetPlacementBounds(
                                prize, out Bounds candidateBounds))
                        {
                            continue;
                        }

                        bool validGap = true;

                        foreach (Bounds previousBounds
                            in initialDropBounds)
                        {
                            float dx = Mathf.Max(
                                0f,
                                previousBounds.min.x
                                    - candidateBounds.max.x,
                                candidateBounds.min.x
                                    - previousBounds.max.x);

                            float dz = Mathf.Max(
                                0f,
                                previousBounds.min.z
                                    - candidateBounds.max.z,
                                candidateBounds.min.z
                                    - previousBounds.max.z);

                            float distance = Mathf.Sqrt(
                                dx * dx + dz * dz);

                            if (distance < minimumGap)
                            {
                                validGap = false;
                                break;
                            }
                        }

                        if (!validGap)
                            continue;

                        initialDropBounds.Add(
                            candidateBounds);

                        placed = true;
                        break;
                    }
                }
                else
                {
                    placed =
                        activeLayoutPlanner.TryPlaceNaturalDrop(
                            prize,
                            occupied,
                            maximumPlacementAttempts);
                }

                if (placed)
                    break;

                prize.gameObject.SetActive(false);

                // 他の景品が少し移動してから再試行する。
                yield return new WaitForSeconds(0.08f);
            }

            if (!placed)
            {
                Debug.LogWarning(
                    "自然落下位置の探索失敗：" +
                    prize.name +
                    " / 生成済み：" + released.Count);

                ResetLayoutPool();

                completed?.Invoke(false);
                yield break;
            }

            ApplyPrizePhysics(i);

            prize.constraints =
                layout.freezeInitialRotation
                    ? RigidbodyConstraints.FreezeRotation
                    : RigidbodyConstraints.None;

            Physics.SyncTransforms();

            prize.detectCollisions =
                originalDetectCollisions[i];

            prize.useGravity =
                originalUseGravity[i];

            prize.isKinematic =
                originalIsKinematic[i];

            if (!prize.isKinematic)
            {
                prize.velocity = Vector3.zero;
                prize.angularVelocity = Vector3.zero;
            }

            released.Add(prize);

            Debug.Log(
                transform.parent.name +
                " / 自然落下：" + prize.name +
                " / " + released.Count +
                " / " + selected.Count);

            // 完全静止は待たず、次の景品を落下させる。
            if (released.Count < selected.Count)
            {
                yield return new WaitForSeconds(
                    naturalDropInterval);
            }
        }

        naturalDropCompleted = true;

        Debug.Log(
            transform.parent.name +
            " / 自然落下生成完了：合計 " +
            released.Count +
            " / クマ " + layout.bearCount +
            " / その他 " + layout.otherPrizeCount);

        completed?.Invoke(true);
    }

    private void Awake()
    {
        SaveInitialPrizeSettings();
        InitializeLayoutPool();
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