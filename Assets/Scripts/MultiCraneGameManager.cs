using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class MultiCraneGameManager : MonoBehaviour
{
    [Header("Time Settings")]
    [SerializeField] private float playTimeLimit = 15f;
    [SerializeField] private float minimumPrepareTime = 1.5f;
    [SerializeField] private float readyTime = 0.7f;
    [SerializeField] private float startTextTime = 0.9f;

    [Tooltip("START表示から操作解禁・計時開始までの待ち時間 [秒]")]
    [SerializeField, Min(0f)]
    private float startInputDelay = 0.15f;

    private enum Phase
    {
        Menu,
        Preparing,
        Ready,
        Starting,
        Playing,
        RoundResult,
        FinalResult
    }

    private Phase phase = Phase.Menu;

    private readonly CraneUnit[] cranes =
        new CraneUnit[2];

    private readonly DifficultyManager[] difficulties =
        new DifficultyManager[2];

    private readonly PrizeManager[] prizeManagers =
        new PrizeManager[2];

    private readonly CraneOperationManager[] controllers =
        new CraneOperationManager[2];

    private readonly CraneOrbitCamera[] cameras =
        new CraneOrbitCamera[2];

    private readonly int[] playOptions = { 1, 3, 5 };


    private readonly string[] difficultyNames =
    {
        "EASY",
        "NORMAL",
        "HARD"
    };    

    private readonly List<string>[] totals =
    {
        new List<string>(),
        new List<string>()
    };

    private readonly string[] roundPrize = new string[2];

    private enum DefaultDifficultyOption
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    private enum DefaultPlayCountOption
    {
        One = 0,
        Three = 1,
        Five = 2
    }

    [Header("Default Menu Settings")]

    [SerializeField]
    private DefaultDifficultyOption defaultDifficulty =
        DefaultDifficultyOption.Normal;

    [SerializeField]
    private DefaultPlayCountOption defaultPlayCount =
        DefaultPlayCountOption.Three;

    private int selectedRow;
    private int difficultyIndex;
    private int playOptionIndex = 1;
    private int roundNumber;
    private int totalRounds;
    private int lastConfirmFrame = -1;

    private float remaining;
    private float prepareElapsed;

    [Header("Layout Retry Settings")]

    [Tooltip("景品生成失敗時の自動再試行回数")]
    [SerializeField, Min(0)]
    private int maximumLayoutRetries = 1;

    [Tooltip("再試行にも失敗した場合のエラー表示時間")]
    [SerializeField, Min(0.1f)]
    private float layoutFailureDisplayTime = 2f;

    private int layoutRetryCount;
    private bool layoutFailureShowing;
    private float layoutFailureElapsed;

    private readonly bool[] layoutFinished =
        new bool[2];

    private readonly bool[] layoutSucceeded =
        new bool[2];

    private float readyElapsed;
    private float startTextRemaining;

    private readonly bool[] cameraHomeReturnFinished =
        new bool[2];

    private readonly bool[] cameraAutoReturnTriggered =
        new bool[2];

    [Header("Play UI Settings")]

    [SerializeField, Range(64f, 240f)]
    private float playTopBarHeight = 120f;

    [SerializeField, Range(0f, 30f)]
    private float centerDividerWidth = 4f;

    [SerializeField, Range(0f, 30f)]
    private float operationFrameWidth = 6f;

    [SerializeField, Min(0f)]
    private float operationFrameHoldTime = 0.3f;

    private readonly float[] lastOperationInputTime =
    {
        float.NegativeInfinity,
        float.NegativeInfinity
    };

    [SerializeField]
    private Color operationFrameColor = Color.green;

    [SerializeField]
    private Color automaticFrameColor = Color.yellow;

    private readonly bool[] controllerOperationActive =
        new bool[2];

    [SerializeField, Range(16f, 210f)]
    private float prizeThumbnailHeight = 90f;

    [SerializeField, Range(-60f, 100f)]
    private float prizeThumbnailSpacing = 0f;

    [Header("Prize UI Position")]

    [SerializeField]
    private Vector2 leftGroupOffset = Vector2.zero;

    [SerializeField]
    private Vector2 rightGroupOffset = Vector2.zero;

    [SerializeField]
    private float totalLabelY = 0f;

    [SerializeField, Range(10, 60)]
    private int totalFontSize = 22;

    [SerializeField]
    private float prizeThumbnailY = 27f;

    [Header("Center UI Settings")]

    [SerializeField]
    private float timerY = 0f;

    [SerializeField, Range(10, 100)]
    private int timerFontSize = 34;

    [SerializeField]
    private float playInfoY = 37f;

    [SerializeField, Range(10, 60)]
    private int playInfoFontSize = 16;

    [System.NonSerialized] private GUIStyle titleStyle;
    [System.NonSerialized] private GUIStyle mainStyle;
    [System.NonSerialized] private GUIStyle smallStyle;
    [System.NonSerialized] private GUIStyle selectedStyle;
    [System.NonSerialized] private GUIStyle failureStyle;

    private void Awake()
    {
        if (!Application.IsPlaying(gameObject)) return;

        for (int i = 0; i < 2; i++)
        {
            string n = (i + 1).ToString();
            string station = "/CraneStation" + n + "/";

            cranes[i] = FindComponent<CraneUnit>(
                station + "MainCrane" + n);

            difficulties[i] = FindComponent<DifficultyManager>(
                station + "DifficultyManager");

            prizeManagers[i] = FindComponent<PrizeManager>(
                station + "PrizeManager");

            controllers[i] = FindComponent<CraneOperationManager>(
                station + (i == 0
                    ? "CraneController"
                    : "CraneController2"));

            cameras[i] = FindComponent<CraneOrbitCamera>(
                "/OrbitCameras/OrbitCamera" + n);

            if (!cranes[i] || !difficulties[i] ||
                !prizeManagers[i] || !controllers[i] ||
                !cameras[i])
            {
                Debug.LogError(
                    "Missing crane references: " + n);

                enabled = false;
                return;
            }
        }

        int resultLayer = LayerMask.NameToLayer("ResultPrize");

        for (int i = 0; i < 2; i++)
        {
            cameras[i].SetInputSource(controllers[i]);
            cranes[i].UseSharedGame();

            difficulties[i].enabled = false;

            if (resultLayer >= 0)
            {
                cameras[i].GetComponent<Camera>().cullingMask
                    &= ~(1 << resultLayer);
            }
        }

        // 旧Display 1用タイマーのみ非表示。
        GameObject oldTimer =
            GameObject.Find("/TimerCanvas_Display1");

        if (oldTimer != null)
            oldTimer.SetActive(false);

        SetPlayInput(false);
    }

    private static T FindComponent<T>(string path)
        where T : Component
    {
        GameObject obj = GameObject.Find(path);

        if (obj == null)
        {
            Debug.LogError("Object not found: " + path);
            return null;
        }

        return obj.GetComponent<T>();
    }

    private void Start()
    {
        if (!Application.IsPlaying(gameObject)) return;

        difficultyIndex = (int)defaultDifficulty;
        playOptionIndex = (int)defaultPlayCount;
        selectedRow = 0;

        remaining = playTimeLimit;

        foreach (PrizeManager manager in prizeManagers)
            manager.SetPrizesActive(false);
    }

    private void Update()
    {
        if (!Application.IsPlaying(gameObject))
        {
            UpdateCameraRects();
            return;
        }

        // Backspaceでゲーム全体を初期状態に戻す。
        if (Input.GetKeyDown(KeyCode.Backspace))
        {
            int sceneIndex = gameObject.scene.buildIndex;

            if (sceneIndex < 0 ||
                !Application.CanStreamedLevelBeLoaded(sceneIndex))
            {
                Debug.LogWarning(
                    "リセット失敗：現在のSceneをBuild Settingsに登録してください。");

                return;
            }

            Time.timeScale = 1f;

            UnityEngine.SceneManagement.SceneManager.LoadScene(
                sceneIndex,
                UnityEngine.SceneManagement.LoadSceneMode.Single);

            return;
        }

        if (InPlay)
        {
            for (int i = 0; i < 2; i++)
            {
                if (IsOperationInputActive(i))
                    lastOperationInputTime[i] = Time.unscaledTime;
            }
        }

        // 各ハンドの帰還進捗とカメラ移動を同期する。
        if (phase == Phase.Playing ||
            phase == Phase.RoundResult ||
            phase == Phase.FinalResult)
        {
            for (int i = 0; i < 2; i++)
            {
                if (cameraHomeReturnFinished[i] ||
                    !cranes[i].SharedHomeReturnStarted)
                    continue;

                float progress =
                    cranes[i].SharedHomeReturnProgress;

                cameras[i].FollowHomeReturn(progress);

                if (progress >= 1f)
                    cameraHomeReturnFinished[i] = true;
            }
        }

        switch (phase)
        {
            case Phase.Menu:

                if (Input.GetKeyDown(KeyCode.Alpha1))
                    SelectDifficulty(0);

                if (Input.GetKeyDown(KeyCode.Alpha2))
                    SelectDifficulty(1);

                if (Input.GetKeyDown(KeyCode.Alpha3))
                    SelectDifficulty(2);

                if (Input.GetKeyDown(KeyCode.UpArrow))
                    MoveMenu(0, 1);

                if (Input.GetKeyDown(KeyCode.DownArrow))
                    MoveMenu(0, -1);

                if (Input.GetKeyDown(KeyCode.LeftArrow))
                    MoveMenu(-1, 0);

                if (Input.GetKeyDown(KeyCode.RightArrow))
                    MoveMenu(1, 0);

                if (Input.GetKeyDown(KeyCode.Return) ||
                    Input.GetKeyDown(KeyCode.KeypadEnter))
                    Confirm();

                break;

            case Phase.Preparing:

                // 最終的な生成失敗時のエラー表示。
                if (layoutFailureShowing)
                {
                    layoutFailureElapsed += Time.deltaTime;

                    if (layoutFailureElapsed >=
                        layoutFailureDisplayTime)
                    {
                        layoutFailureShowing = false;
                        selectedRow = 0;
                        remaining = playTimeLimit;

                        phase = Phase.Menu;
                    }

                    break;
                }

                // 両台の景品生成完了を待つ。
                if (!layoutFinished[0] ||
                    !layoutFinished[1])
                {
                    break;
                }

                // どちらか一方でも生成に失敗した場合。
                if (!layoutSucceeded[0] ||
                    !layoutSucceeded[1])
                {
                    foreach (PrizeManager manager in prizeManagers)
                    {
                        manager.SetPrizesActive(false);
                    }

                    // 指定回数まで自動再試行する。
                    if (layoutRetryCount < maximumLayoutRetries)
                    {
                        layoutRetryCount++;

                        Debug.LogWarning(
                            "景品生成失敗：自動再試行 " +
                            layoutRetryCount + " / " +
                            maximumLayoutRetries);

                        BeginPreparation();
                        BeginSessionLayout();

                        break;
                    }

                    // 再試行にも失敗した場合。
                    Debug.LogWarning(
                        "景品生成失敗：再試行上限に到達。");

                    layoutFailureShowing = true;
                    layoutFailureElapsed = 0f;

                    break;
                }

                // 景品生成成功後の待機。
                prepareElapsed += Time.deltaTime;

                if (prepareElapsed >= minimumPrepareTime)
                {
                    readyElapsed = 0f;
                    phase = Phase.Ready;
                }

                break;

            case Phase.Ready:

                readyElapsed += Time.deltaTime;

                if (readyElapsed >= readyTime)
                {
                    readyElapsed = 0f;
                    phase = Phase.Starting;
                }

                break;

            case Phase.Starting:

                // START表示を先行させ、その後に操作と計時を開始する。
                readyElapsed += Time.deltaTime;

                if (readyElapsed >= startInputDelay)
                    StartRound();

                break;

            case Phase.Playing:

                if (cranes[0].SharedAwaitingDescent ||
                    cranes[1].SharedAwaitingDescent)
                {
                    remaining = Mathf.Max(
                        0f, remaining - Time.deltaTime);
                }

                foreach (CraneUnit crane in cranes)
                    crane.SetSharedRemainingTime(remaining);

                // 各クレーンの降下開始時に1回だけカメラを復帰させる。
                for (int i = 0; i < 2; i++)
                {
                    if (!cameraAutoReturnTriggered[i] &&
                        !cranes[i].SharedAwaitingDescent &&
                        !cranes[i].SharedResultComplete)
                    {
                        cameraAutoReturnTriggered[i] = true;
                        cameras[i].BeginAutoReturn();
                    }
                }

                startTextRemaining = Mathf.Max(
                    0f, startTextRemaining - Time.deltaTime);

                if (cranes[0].SharedResultReady &&
                    cranes[1].SharedResultReady)
                {
                    resultReadyElapsed += Time.deltaTime;

                    if (resultReadyElapsed >= resultDisplayDelay)
                    {
                        FinishRound();
                    }
                }
                else
                {
                    resultReadyElapsed = 0f;
                }

                break;

            case Phase.RoundResult:
            case Phase.FinalResult:

                if (Input.GetKeyDown(KeyCode.Space))
                    Confirm();

                break;
        }
    }

    // 設定項目・選択肢の変更。
    public void MoveMenu(int horizontal, int vertical)
    {
        if (!Application.IsPlaying(gameObject) || phase != Phase.Menu) return;

        if (vertical != 0)
        {
            selectedRow = Mathf.Clamp(
                selectedRow - (int)Mathf.Sign(vertical),
                0, 1);
        }

        if (horizontal == 0) return;

        if (selectedRow == 0)
        {
            difficultyIndex = Mathf.Clamp(
                difficultyIndex +
                (int)Mathf.Sign(horizontal),
                0, difficultyNames.Length - 1);
        }
        else
        {
            playOptionIndex = Mathf.Clamp(
                playOptionIndex +
                (int)Mathf.Sign(horizontal),
                0, playOptions.Length - 1);
        }
    }

    public void SelectDifficulty(int index)
    {
        if (!Application.IsPlaying(gameObject) || phase != Phase.Menu) return;

        difficultyIndex = Mathf.Clamp(
            index, 0, difficultyNames.Length - 1);
    }

    // 赤ボタン相当：状態に応じて決定・次プレイ。
    public void Confirm()
    {
        if (!Application.IsPlaying(gameObject)) return;
        if (lastConfirmFrame == Time.frameCount)
            return;

        lastConfirmFrame = Time.frameCount;

        // 結果表示中も帰還動作が終わるまでは、
        // 次のプレイや設定画面へ移行させない。
        if ((phase == Phase.RoundResult ||
             phase == Phase.FinalResult) &&
            (!cranes[0].SharedResultComplete ||
             !cranes[1].SharedResultComplete))
        {
            return;
        }

        if (phase == Phase.Menu)
        {

            layoutRetryCount = 0;
            layoutFailureShowing = false;
            layoutFailureElapsed = 0f;

            totalRounds = playOptions[playOptionIndex];
            roundNumber = 1;

            foreach (List<string> list in totals)
                list.Clear();

            BeginPreparation();

            BeginSessionLayout();
        }
        else if (phase == Phase.RoundResult)
        {
            roundNumber++;

            foreach (CraneUnit crane in cranes)
                crane.PrepareNextSharedPlay();

            BeginPreparation();
        }
        else if (phase == Phase.FinalResult)
        {
            foreach (CraneUnit crane in cranes)
                crane.PrepareNextSharedPlay();

            foreach (PrizeManager manager in prizeManagers)
                manager.SetPrizesActive(false);

            selectedRow = 0;
            remaining = playTimeLimit;

            phase = Phase.Menu;
        }
    }

    // コントローラ接続用の公開メソッド。
    // index: 0 = 左、1 = 右
    public bool InMenu => phase == Phase.Menu;
    public bool InPlay => phase == Phase.Playing;

    public bool InResult =>
        phase == Phase.RoundResult ||
        phase == Phase.FinalResult;

    private bool CanOperate(int index)
    {
        return Application.IsPlaying(gameObject) &&
            InPlay && index >= 0 && index < 2;
    }

    // FixedUpdateから呼び出す。
    public void MoveHand(
        int index, float positiveX, float positiveZ)
    {
        if (!CanOperate(index)) return;

        cranes[index].MoveLeftRight(positiveX);
        cranes[index].MoveForwardBack(positiveZ);
    }

    public void ToggleLift(int index)
    {
        if (!CanOperate(index)) return;

        cranes[index].ToggleLift();
    }

    public void OrbitView(
        int index, float horizontal, float vertical)
    {
        if (!CanOperate(index)) return;

        cameras[index].Orbit(horizontal, vertical);
    }

    public void ResetView(int index)
    {
        if (!CanOperate(index)) return;

        if (cameras[index].IsAutoReturning)
            return;

        cameras[index].ResetView();
    }

    // 新しいゲームの開始時だけ景品を生成する。
    private void BeginSessionLayout()
    {
        for (int i = 0; i < 2; i++)
        {
            layoutFinished[i] = false;
            layoutSucceeded[i] = false;
        }

        // 両台のハンド・降下設定を先に適用する。
        for (int i = 0; i < 2; i++)
        {
            difficulties[i].PrepareSharedDifficulty(
                difficultyIndex == 0,
                false);
        }

        // 左右独立で景品を生成する。
        for (int i = 0; i < 2; i++)
        {
            int stationIndex = i;

            if (difficultyIndex == 0)
            {
                layoutSucceeded[i] =
                    prizeManagers[i]
                        .TryPrepareRandomLayout(0);

                layoutFinished[i] = true;
            }
            else
            {
                StartCoroutine(
                    prizeManagers[i]
                        .PrepareNaturalRandomLayout(
                            difficultyIndex,
                            success =>
                            {
                                layoutSucceeded[stationIndex] =
                                    success;

                                layoutFinished[stationIndex] =
                                    true;
                            }));
            }
        }
    }

    private void BeginPreparation()
    {
        if (roundNumber == 1)
        {
            ClearPrizeSnapshots();
        }

        SetPlayInput(false);

        remaining = playTimeLimit;
        prepareElapsed = 0f;

        foreach (CraneOrbitCamera camera in cameras)
            camera.ResetView();

        phase = Phase.Preparing;
    }

    [Header("Result Timing")]
    [SerializeField, Min(0f)]
    private float resultDisplayDelay = 0.3f;

    private float resultReadyElapsed = 0f;

    private void StartRound()
    {
        resultReadyElapsed = 0f;

        for (int i = 0; i < 2; i++)
        {
            cameraAutoReturnTriggered[i] = false;
            cameraHomeReturnFinished[i] = false;            
        }
        
        remaining = playTimeLimit;

        foreach (CraneUnit crane in cranes)
            crane.StartSharedPlay(remaining);

        phase = Phase.Playing;
        startTextRemaining = Mathf.Max(
            0f, startTextTime - readyElapsed);

        SetPlayInput(true);
    }

    private readonly List<Texture2D>[] prizeImages =
    {
        new List<Texture2D>(),
        new List<Texture2D>()
    };

    // 取得画像と同じ順序。null は失敗した操作、非null は景品名。
    private readonly List<string>[] prizeHistoryNames =
    {
        new List<string>(),
        new List<string>()
    };

    private readonly int[] roundStartIndex = new int[2];
    private readonly int[] roundGetCount = new int[2];

    private int totalSuccessfulOperations = 0;

    private void RecordPrize(int index, Rigidbody prize)
    {
        if (prize == null)
        {
            prizeImages[index].Add(null);
            prizeHistoryNames[index].Add(null);
            return;
        }

        string prizeName =
            prize.name.Replace("Prize_", "");

        Texture2D image = null;

        try
        {
            image = PrizeUiSnapshot.Capture(prize);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning(
                "Prize snapshot failed: " + e.Message
            );
        }

        totals[index].Add(prizeName);
        prizeImages[index].Add(image);
        prizeHistoryNames[index].Add(prizeName);

        roundGetCount[index]++;
    }

    private void ClearPrizeSnapshots()
    {
        for (int i = 0; i < 2; i++)
        {
            foreach (Texture2D image in prizeImages[i])
            {
                if (image != null)
                {
                    if (Application.isPlaying)
                        Destroy(image);
                    else
                        DestroyImmediate(image);
                }
            }

            prizeImages[i].Clear();
            prizeHistoryNames[i].Clear();

            roundStartIndex[i] = 0;
            roundGetCount[i] = 0;
        }

        totalSuccessfulOperations = 0;
    }

    private void OnDestroy()
    {
        ClearPrizeSnapshots();
    }

    private void FinishRound()
    {
        SetPlayInput(false);

        foreach (CraneUnit crane in cranes)
        {
            crane.CollectSharedPrizesAtResult();
        }

        for (int i = 0; i < 2; i++)
        {
            roundStartIndex[i] = prizeImages[i].Count;
            roundGetCount[i] = 0;

            IReadOnlyList<Rigidbody> acquiredPrizes =
                cranes[i].SharedDetectedPrizes;

            roundPrize[i] = null;

            // 取得した景品を1個ずつ撮影・記録する。
            for (int j = 0; j < acquiredPrizes.Count; j++)
            {
                Rigidbody prize = acquiredPrizes[j];

                if (prize == null)
                    continue;

                if (roundPrize[i] == null)
                {
                    roundPrize[i] =
                        prize.name.Replace("Prize_", "");
                }

                cranes[i].PresentSharedPrizeForSnapshot(
                    prize
                );

                RecordPrize(i, prize);

                // 最後の景品以外は撮影後に非表示。
                if (j < acquiredPrizes.Count - 1)
                {
                    cranes[i].HideSharedPrizeAfterSnapshot(
                        prize
                    );
                }
            }

            // 1個も取れなかった操作だけ×を記録する。
            if (roundGetCount[i] == 0)
            {
                RecordPrize(i, null);
            }
            else
            {
                // 成功回数は取得数ではなく操作単位。
                totalSuccessfulOperations++;
            }
        }

        phase = roundNumber < totalRounds
            ? Phase.RoundResult
            : Phase.FinalResult;
    }

    private void DrawPrizeGrid(
        Rect area,
        int index,
        int start,
        int count,
        bool preview = false, float horizontalSpacing = 0f)
    {
        if (count <= 0) return;

        int bestColumns = 1;
        float bestSize = 0f;

        for (int columns = 1; columns <= count; columns++)
        {
            int rows =
                Mathf.CeilToInt((float)count / columns);

            float size = Mathf.Min(
                Mathf.Max(1f,
                (area.width - Mathf.Max(0f, horizontalSpacing)
                * (columns - 1)) / columns),
                area.height / rows
            );

            if (size >= bestSize)
            {
                bestSize = size;
                bestColumns = columns;
            }
        }

        int rowCount =
            Mathf.CeilToInt(
                (float)count / bestColumns
            );

        float originY =
            area.y + (area.height - rowCount * bestSize) / 2f;

        for (int n = 0; n < count; n++)
        {
            int itemIndex = start + n;

            if (!preview && itemIndex >= prizeImages[index].Count)
                break;

            int row = n / bestColumns;
            int column = n % bestColumns;

            int itemsInRow = Mathf.Min(
                bestColumns,
                count - row * bestColumns
            );

            float horizontalStep = Mathf.Max(
                bestSize * 0.25f,
                bestSize + horizontalSpacing
            );

            float rowWidth =
                bestSize + (itemsInRow - 1) * horizontalStep;

            float originX =
                area.x + (area.width - rowWidth) / 2f;

            Rect itemRect = new Rect(
                originX + column * horizontalStep + 2f,
                originY + row * bestSize + 2f,
                Mathf.Max(1f, bestSize - 4f),
                Mathf.Max(1f, bestSize - 4f)
            );

            if (preview)
            {
                bool failed = index == 0
                    ? itemIndex == 1
                    : itemIndex != 1;

                if (failed)
                    DrawFailure(itemRect);
                else
                {
                    Color previous = GUI.color;
                    GUI.color = new Color(0.24f, 0.30f, 0.37f, 1f);
                    GUI.DrawTexture(itemRect, Texture2D.whiteTexture);
                    GUI.color = previous;
                    GUI.Label(itemRect, "PRIZE", smallStyle);
                }

                continue;
            }

            string prizeName = prizeHistoryNames[index][itemIndex];
            if (prizeName == null)
            {
                DrawFailure(itemRect);
                continue;
            }

            Texture2D image =
                prizeImages[index][itemIndex];

            if (image != null)
            {
                GUI.DrawTexture(
                    itemRect,
                    image,
                    ScaleMode.ScaleToFit,
                    true
                );
            }
            else
            {
                GUI.Label(
                    itemRect,
                    prizeName,
                    smallStyle
                );
            }
        }
    }

    private void DrawFailure(Rect area)
    {
        int fontSize = Mathf.Max(
            1,
            Mathf.RoundToInt(
                Mathf.Min(area.width, area.height) * 0.8f
            )
        );

        GUIStyle style = MakeStyle(
            fontSize,
            true,
            new Color(1f, 0.35f, 0.35f)
        );

        GUI.Label(area, "×", style);
    }

    private bool IsOperationActive(int index)
    {
        if (!InPlay) return false;

        return IsOperationInputActive(index)
            || Time.unscaledTime - lastOperationInputTime[index]
                < operationFrameHoldTime;
    }

    private bool IsOperationInputActive(int index)
    {
        if (!InPlay) return false;

        if (controllerOperationActive[index])
            return true;

        if (controllers[index].UsesJoystick)
            return controllers[index].HasJoystickInput() || cameras[index].HasJoystickInput();

        if (index == 0)
        {
            return Input.GetKey(KeyCode.W)
                || Input.GetKey(KeyCode.A)
                || Input.GetKey(KeyCode.S)
                || Input.GetKey(KeyCode.D)
                || Input.GetKey(KeyCode.E)
                || Input.GetKey(KeyCode.T)
                || Input.GetKey(KeyCode.F)
                || Input.GetKey(KeyCode.G)
                || Input.GetKey(KeyCode.H)
                || Input.GetKey(KeyCode.Q);
        }

        return Input.GetKey(KeyCode.I)
            || Input.GetKey(KeyCode.J)
            || Input.GetKey(KeyCode.K)
            || Input.GetKey(KeyCode.L)
            || Input.GetKey(KeyCode.O)
            || Input.GetKey(KeyCode.UpArrow)
            || Input.GetKey(KeyCode.DownArrow)
            || Input.GetKey(KeyCode.LeftArrow)
            || Input.GetKey(KeyCode.RightArrow)
            || Input.GetKey(KeyCode.U);
    }

    // コントローラ側から操作状態を通知するための接続口。
    public void SetControllerOperationActive(
        int index, bool active)
    {
        if (index < 0 || index >= 2) return;

        controllerOperationActive[index] =
            InPlay && active;
    }

    private void DrawOperationFrame(
        Rect area, float thickness, Color color)
    {
        thickness = Mathf.Min(
            thickness,
            area.width * 0.5f,
            area.height * 0.5f);

        if (thickness <= 0f) return;

        Color previous = GUI.color;
        GUI.color = color;

        GUI.DrawTexture(
            new Rect(area.x, area.y,
                area.width, thickness),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(area.x, area.yMax - thickness,
                area.width, thickness),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(area.x, area.y,
                thickness, area.height),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(area.xMax - thickness, area.y,
                thickness, area.height),
            Texture2D.whiteTexture);

        GUI.color = previous;
    }

    private void SetPlayInput(bool value)
    {
        for (int i = 0; i < 2; i++)
        {
            controllerOperationActive[i] = false;
            lastOperationInputTime[i] = float.NegativeInfinity;
            controllers[i].enabled = value;
            cameras[i].SetKeyboardEnabled(value);
        }
    }

    // 簡易UI：Canvasの手動作成は不要。
    private void LateUpdate()
    {
        if (Application.IsPlaying(gameObject))
            UpdateCameraRects();
    }

    private void UpdateCameraRects()
    {
        if (Screen.width <= 0 ||
            Screen.height <= 0)
            return;

        float scale = Mathf.Min(
            Screen.width / 1000f,
            Screen.height / 600f);

        // UI専用領域の高さ。
        float top = playTopBarHeight * scale / Screen.height;
        float bottom = 66f * scale / Screen.height;

        // 上下のUI領域を除いた範囲にカメラ映像を表示。
        float cameraHeight = 1f - top - bottom;

        for (int i = 0; i < 2; i++)
        {
            Camera cam = null;

            if (Application.IsPlaying(gameObject))
            {
                if (cameras[i] != null)
                    cam = cameras[i].GetComponent<Camera>();
            }
            else
            {
                // 編集中はゲーム進行の参照初期化を行わず、カメラだけ取得。
                GameObject obj = GameObject.Find(
                    "/OrbitCameras/OrbitCamera" + (i + 1));
                if (obj != null)
                    cam = obj.GetComponent<Camera>();
            }

            if (cam == null) continue;

            Rect rect = new Rect(
                i * 0.5f,
                bottom,
                0.5f,
                cameraHeight);

            if (cam.rect != rect)
                cam.rect = rect;
        }
    }

    private void OnGUI()
    {
        if (!enabled ||
            Screen.width <= 0 ||
            Screen.height <= 0)
            return;

        InitStyles();

        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;

        float scale = Mathf.Min(
            Screen.width / 1000f,
            Screen.height / 600f);

        try
        {
            // カメラ映像の外側に不透明な背景を描画。
            GUI.matrix = Matrix4x4.identity;
            GUI.color = new Color(0.045f, 0.065f, 0.095f, 1f);

            GUI.DrawTexture(
                new Rect(
                    0, 0,
                    Screen.width, playTopBarHeight * scale),
                Texture2D.whiteTexture);

            GUI.DrawTexture(
                new Rect(
                    0,
                    Screen.height - 66f * scale,
                    Screen.width,
                    66f * scale),
                Texture2D.whiteTexture);

            GUI.color = oldColor;

            // 2台のカメラの境目が分かるように中央線を描画。
            float topBarHeight = playTopBarHeight * scale;
            float bottomBarHeight = 66f * scale;
            float dividerWidth = centerDividerWidth * scale;

            float frameThickness = operationFrameWidth * scale;

            float cameraHeight =
                Screen.height - topBarHeight - bottomBarHeight;

            // 手動操作中は緑、自動動作中は黄色（黄色を優先）。
            for (int i = 0; i < 2; i++)
            {
                Color frameColor;

                if (!Application.IsPlaying(gameObject))
                {
                    // 編集モードでは両色をプレビューする。
                    frameColor = i == 0
                        ? operationFrameColor
                        : automaticFrameColor;
                }
                else
                {
                    if (!InPlay || cranes[i] == null ||
                        cranes[i].SharedResultComplete)
                        continue;

                    // 手動降下・時間切れによる降下の両方に対応。
                    bool automatic = cranes[i].SharedAutomaticFrameActive;

                    // 景品解放後は緑枠・黄色枠ともに表示しない。
                    if (!automatic && !cranes[i].SharedAwaitingDescent)
                        continue;

                    if (!automatic && !IsOperationActive(i))
                        continue;

                    frameColor = automatic
                        ? automaticFrameColor
                        : operationFrameColor;
                }

                float frameX = i == 0
                    ? 0f
                    : Screen.width * 0.5f + dividerWidth * 0.5f;

                Rect frameArea = new Rect(
                    frameX,
                    topBarHeight,
                    Screen.width * 0.5f - dividerWidth * 0.5f,
                    cameraHeight
                );

                DrawOperationFrame(
                    frameArea,
                    frameThickness,
                    frameColor);
            }

            // 中央の黒線。
            GUI.color = Color.black;

            GUI.DrawTexture(
                new Rect(
                    (Screen.width - dividerWidth) * 0.5f,
                    topBarHeight,
                    dividerWidth,
                    cameraHeight),
                Texture2D.whiteTexture);

            GUI.color = oldColor;

            if (Application.IsPlaying(gameObject) &&
                (phase == Phase.Menu || InResult))
            {
                float dx =
                    (Screen.width - 1000f * scale) / 2f;

                float dy =
                    (Screen.height - 600f * scale) / 2f;

                GUI.matrix = Matrix4x4.TRS(
                    new Vector3(dx, dy, 0f),
                    Quaternion.identity,
                    Vector3.one * scale);

                if (phase == Phase.Menu)
                    DrawMenu();
                else
                    DrawResult();
            }
            else
            {
                GUI.matrix = Matrix4x4.TRS(
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.one * scale);

                DrawPlay(
                    Screen.width / scale,
                    Screen.height / scale,
                    !Application.IsPlaying(gameObject));
            }
        }
        finally
        {
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }
    }

    private void InitStyles()
    {
        if (titleStyle != null &&
            mainStyle != null &&
            smallStyle != null &&
            selectedStyle != null &&
            failureStyle != null)
        {
            return;
        }

        titleStyle = MakeStyle(34, true, Color.white);
        mainStyle = MakeStyle(22, false, Color.white);
        smallStyle = MakeStyle(16, false, Color.white);

        selectedStyle = MakeStyle(
            24, true, new Color(0.35f, 0.95f, 0.85f));

        failureStyle = MakeStyle(
            36, true, new Color(1f, 0.35f, 0.35f));
    }

    private static GUIStyle MakeStyle(
        int size, bool bold, Color color)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);

        style.fontSize = size;
        style.fontStyle = bold
            ? FontStyle.Bold
            : FontStyle.Normal;

        style.alignment = TextAnchor.MiddleCenter;
        style.wordWrap = true;
        style.normal.textColor = color;

        return style;
    }

    private static void Panel(Rect rect)
    {
        Color oldColor = GUI.color;

        GUI.color = new Color(
            0.045f, 0.065f, 0.095f, 0.94f);

        GUI.DrawTexture(rect, Texture2D.whiteTexture);

        GUI.color = oldColor;
    }

    private void DrawMenu()
    {
        Panel(new Rect(230, 105, 540, 390));

        GUI.Label(
            new Rect(250, 125, 500, 60),
            "MULTI CRANE GAME", titleStyle);

        GUI.Label(
            new Rect(250, 205, 500, 45),
            (selectedRow == 0 ? ">  " : "") +
            "DIFFICULTY",
            selectedRow == 0 ? selectedStyle : mainStyle);

        string difficultyChoices = "";

        for (int i = 0; i < difficultyNames.Length; i++)
        {
            string choice =
                (i + 1) + " " + difficultyNames[i];

            difficultyChoices += i == difficultyIndex
                ? "[ " + choice + " ]    "
                : choice + "    ";
        }

        GUI.Label(
            new Rect(250, 245, 500, 45),
            difficultyChoices,
            mainStyle);

        GUI.Label(
            new Rect(250, 300, 500, 45),
            (selectedRow == 1 ? ">  " : "") + "PLAYS",
            selectedRow == 1 ? selectedStyle : mainStyle);

        string choices = "";

        for (int i = 0; i < playOptions.Length; i++)
        {
            choices += i == playOptionIndex
                ? "[ " + playOptions[i] + " ]    "
                : "  " + playOptions[i] + "     ";
        }

        GUI.Label(
            new Rect(250, 345, 500, 45),
            choices, mainStyle);

        GUI.Label(
            new Rect(250, 410, 500, 55),
            "Arrow keys: select / change    Enter: confirm\n" +
            "Controller: tilt / red button",
            smallStyle);
    }

    private void DrawPlay(float width, float height, bool preview)
    {
        float sideWidth = width * 0.36f;
        float centerWidth = width * 0.28f;

        GUIStyle totalLabelStyle = MakeStyle(
            totalFontSize, false, Color.white);

        GUIStyle timerLabelStyle = MakeStyle(
            timerFontSize, true, Color.white);

        GUIStyle playInfoLabelStyle = MakeStyle(
            playInfoFontSize, false, Color.white);

        // 左右の累計獲得景品
        for (int i = 0; i < 2; i++)
        {
            Vector2 offset = i == 0
                ? leftGroupOffset
                : rightGroupOffset;

            float centerX = width *
                (i == 0 ? 0.25f : 0.75f);

            float x = centerX
                - sideWidth / 2f
                + offset.x;

            GUI.Label(
                new Rect(
                    x,
                    totalLabelY + offset.y,
                    sideWidth,
                    totalFontSize + 5f
                ),
                "TOTAL  " +
                (preview ? (i == 0 ? 2 : 1) : totals[i].Count),
                totalLabelStyle
            );

            DrawPrizeGrid(
                new Rect(
                    x + 8f,
                    prizeThumbnailY + offset.y,
                    sideWidth - 16f,
                    prizeThumbnailHeight
                ),
                i,
                0,
                preview ? Mathf.Max(playOptions) - 1 : prizeImages[i].Count,
                preview,
                prizeThumbnailSpacing
            );
        }

        // 中央の制限時間
        GUI.Label(
            new Rect(
                (width - centerWidth) / 2f,
                timerY,
                centerWidth,
                timerFontSize + 5f
            ),
            "TIME  " + Mathf.CeilToInt(
                preview ? playTimeLimit : remaining),
            timerLabelStyle
        );

        // プレイ回数・難易度
        GUI.Label(
            new Rect(
                (width - centerWidth) / 2f,
                playInfoY,
                centerWidth,
                playInfoFontSize + 8f
            ),
            preview
                ? "PREVIEW / PLAY " + Mathf.Max(playOptions) + " / " + Mathf.Max(playOptions)
                : "PLAY " + roundNumber
                    + " / " + totalRounds
                    + "    "
                    + difficultyNames[difficultyIndex],
            playInfoLabelStyle
        );

        // 下部の操作案内
        for (int i = 0; i < 2; i++)
        {
            float x = i * width / 2f;
            float w = width / 2f;

            GUI.Label(
                new Rect(
                    x,
                    height - 65f,
                    w,
                    30f
                ),
                "CRANE " + (i + 1),
                mainStyle
            );

            GUI.Label(
                new Rect(
                    x,
                    height - 35f,
                    w,
                    30f
                ),
                i == 0
                    ? "WASD / E / TFGH / Q"
                    : "IJKL / O / Arrows / U",
                smallStyle
            );
        }

        // ゲーム開始時の表示
        string center =
            phase == Phase.Preparing && layoutFailureShowing
            ? "SETUP FAILED"
            : phase == Phase.Preparing && layoutRetryCount > 0
                && roundNumber == 1
            ? "RETRYING..."
            : phase == Phase.Preparing
            ? "PREPARING..."
            : phase == Phase.Ready
            ? "READY"
            : phase == Phase.Starting
            ? "START!"
            : startTextRemaining > 0f
            ? "START!"
            : "";

        if (!preview && center.Length > 0)
        {
            Rect panel = new Rect(
                (width - 340f) / 2f,
                (height - 94f) / 2f,
                340f,
                94f
            );

            Panel(panel);

            GUI.Label(
                panel,
                center,
                titleStyle
            );
        }
    }

    private void DrawResult()
    {
        bool final = phase == Phase.FinalResult;

        Panel(new Rect(95, 115, 810, 370));

        GUI.Label(
            new Rect(100, 127, 800, 56),
            final
                ? "FINAL RESULT"
                : "PLAY " + roundNumber
                    + " / " + totalRounds
                    + " RESULT",
            titleStyle
        );

        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? 115f : 620f;

            GUI.Label(
                new Rect(x, 195, 265, 38),
                "CRANE " + (i + 1),
                mainStyle
            );

            int start = final
                ? 0
                : roundStartIndex[i];

            int count = final
                ? prizeImages[i].Count
                : prizeImages[i].Count - roundStartIndex[i];

            if (count > 0)
            {
                DrawPrizeGrid(
                    new Rect(x, 236, 265, 150),
                    i,
                    start,
                    count
                );
            }
            else
            {
                GUI.Label(
                    new Rect(x, 236, 265, 150),
                    final ? "No prize" : "TRY AGAIN!",
                    smallStyle
                );
            }

            GUI.Label(
                new Rect(x, 386, 265, 38),
                "TOTAL  " + totals[i].Count,
                mainStyle
            );
        }

        int totalGet =
            totals[0].Count + totals[1].Count;

        GUI.Label(
            new Rect(380, 205, 240, 35),
            "TOTAL GET",
            mainStyle
        );

        GUI.Label(
            new Rect(380, 240, 240, 65),
            totalGet.ToString(),
            titleStyle
        );

        GUI.Label(
            new Rect(380, 315, 240, 35),
            "SUCCESS",
            mainStyle
        );

        GUI.Label(
            new Rect(380, 350, 240, 55),
            totalSuccessfulOperations
                + " / " + (roundNumber * 2),
            titleStyle
        );

        GUI.Label(
            new Rect(110, 438, 780, 36),
            final
                ? "Space / Red: back to settings"
                : "Space / Red: next play",
            smallStyle
        );
    }
}
