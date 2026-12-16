using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CraneUnit : MonoBehaviour
{
    [Header("Movement Targets")]
    [Tooltip("前後移動させるクレーン本体のTransform")]
    [SerializeField] private Transform mainCrane;

    [Tooltip("左右移動させる台車のTransform")]
    [SerializeField] private Transform mainLifMag;

    [Tooltip("上下移動させるLifMag(Center)のTransform")]
    [SerializeField] private Transform centerLifMag;

    [Tooltip("爪の開閉を制御するCraneClaw")]
    [SerializeField] private CraneClaw claw;

    [Tooltip("降下中の爪・上部連結部の接触状態を取得する")]
    [SerializeField] private ClawDescentContactManager descentContactManager;

    [Tooltip("景品の保持・解放を制御するPrizeGrabber")]
    [SerializeField] private PrizeGrabber prizeGrabber;

    [Tooltip("上昇後にクレーンが移動する取出口上の目標位置")]
    [SerializeField] private Transform prizeDropPoint;

    [Tooltip("景品取得結果の文字表示を制御する")]
    [SerializeField] private CraneResultDisplay resultDisplay;

    [Tooltip("取得景品を結果画面中央に表示する")]
    [SerializeField] private PrizeResultPresenter prizeResultPresenter;

    [Tooltip("取出口の景品判定Trigger")]
    [SerializeField] private PrizeExitDetector prizeExitDetector;

    [Tooltip("複数景品の配置とリセットを管理する")]
    [SerializeField] private PrizeManager prizeManager;

    [Header("Speed [m/min]")]
    [SerializeField, Min(0f)] private float forwardBackSpeed = 15f;
    [SerializeField, Min(0f)] private float leftRightSpeed = 15f;
    [SerializeField, Min(0f)] private float upDownSpeed = 15f;

    [Header("Play Settings")]
    [Tooltip("前後左右を操作できる制限時間 [秒]")]
    [SerializeField, Min(0f)] private float playTimeLimit = 15f;

    [Tooltip("難易度が選択されるまでゲーム開始を待つ")]
    [SerializeField] private bool waitForDifficultySelection = false;

    [Header("Operation Delays")]
    [Tooltip("降下停止から爪を閉じ始めるまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float beforeCloseDelay = 0.7f;

    [Tooltip("爪が閉じてから上昇を始めるまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float afterCloseDelay = 0.7f;

    [Tooltip("上昇完了後、取出口へ移動を始めるまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float beforeMoveToDropDelay = 1f;

    [Tooltip("取出口到着後、爪を開き始めるまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float beforeReleaseDelay = 1f;

    [Tooltip("PRIZE GET!表示後、景品を中央表示するまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float beforePrizeDisplayDelay = 1.5f;

    [Tooltip("景品を離してから失敗と判定するまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)] private float prizeDetectionTimeout = 5f;

    [Tooltip("爪が開き終わってから帰還を開始するまでの待ち時間 [秒]")]
    [SerializeField, Min(0f)]
    private float afterOpenReturnDelay = 0.7f;

    [Header("Contact Descent Settings")]

    [SerializeField]
    private bool enableTiltDescent = true;

    [SerializeField, Range(0.05f, 1f)]
    private float contactDescentSpeedRatio = 0.5f;

    [SerializeField, Min(0f)]
    private float contactSettleTime = 0.35f;

    [SerializeField, Min(0f)]
    private float contactSettleLinearSpeed = 0.05f;

    [SerializeField, Min(0f)]
    private float contactSettleAngularSpeed = 5f;

    [SerializeField, Min(0f)]
    private float contactMinimumSlack = 0.05f;

    [SerializeField, Min(0.01f)]
    private float contactMaximumSlack = 0.75f;

    [SerializeField, Min(0f)]
    private float descentSettleTimeout = 3f;

    [SerializeField, Min(0.1f)]
    private float maximumTiltDescentTime = 2.5f;

    private float tiltDescentElapsed;

    private bool tiltDescentActive;
    private float tiltStableElapsed;

    [Header("Movement Ranges (local position)")]
    [SerializeField] private float minZ = -20f;
    [SerializeField] private float maxZ = 25f;
    [SerializeField] private float minX = -0.368f;
    [SerializeField] private float maxX = 0.368f;
    [Tooltip("LifMag(Center)のローカルY座標の下限")]
    [SerializeField] private float minY = -4.5546412f;
    [Tooltip("LifMag(Center)のローカルY座標の上限")]
    [SerializeField] private float maxY = -0.3034226f;


    // クレーンの動作状態を管理する。
    // Idle: 通常操作可能
    // Descending: 自動降下中
    // WaitingBeforeClose: 降下停止後の待機
    // Closing: 爪を閉じている途中
    // WaitingBeforeAscending: 爪が閉じた後の待機
    // Ascending: 自動上昇中
    // MovingToDropPoint: 上昇後、取出口の上へ自動移動中
    // WaitingBeforeMoveToDropPoint: 上昇完了後、取出口へ移動する前の待機
    // WaitingBeforeRelease: 取出口到着後、爪を開くまで待機中
    // OpeningAtDropPoint: 取出口で爪を開いている途中
    private enum CraneState
    {
        Idle,
        Descending,
        SettlingAfterDescent,
        WaitingBeforeClose,
        Closing,
        WaitingBeforeAscending,
        Ascending,
        WaitingBeforeMoveToDropPoint,
        MovingToDropPoint,
        WaitingBeforeRelease,
        OpeningAtDropPoint,
        WaitingForPrizeDetection,
        WaitingBeforePrizeDisplay,
        ReturningHome,
        ResultComplete,
        WaitingForDifficulty
    }

    private CraneState state = CraneState.Idle;

    private float stateTimer = 0f;

    private HandSuspension handSuspension;

    private float remainingPlayTime;
    private bool playTimerRunning;

    // ゲーム開始時のクレーン位置。
    private float initialMainCraneZ;
    private float initialMainLifMagX;

    // 取得した景品。
    private Rigidbody detectedPrize;

    private readonly List<Rigidbody> sharedDetectedPrizes =
        new List<Rigidbody>();

    [Tooltip("帰還開始後、景品の落下が終わるまでの待機時間 [秒]")]
    [UnityEngine.Serialization.FormerlySerializedAs("additionalPrizeWait")]
    [SerializeField, Min(0f)]
    private float finalPrizeSettleWait = 0.7f;   

    // UI表示用に現在の残り時間を取得できるようにする。
    public float RemainingPlayTime => remainingPlayTime;

    private bool sharedGameManaged;

    private bool sharedPrizeCheckPending;
    private float sharedPrizeCheckRemaining;

    private float homeReturnStartXDistance;
    private float homeReturnStartZDistance;

    public bool SharedHomeReturnStarted =>
        state == CraneState.ReturningHome ||
        state == CraneState.ResultComplete;

    public float SharedHomeReturnProgress
    {
        get
        {
            if (state == CraneState.ResultComplete)
                return 1f;

            if (state != CraneState.ReturningHome)
                return 0f;

            float remainingX = Mathf.Abs(
                mainLifMag.localPosition.x -
                initialMainLifMagX);

            float remainingZ = Mathf.Abs(
                mainCrane.localPosition.z -
                initialMainCraneZ);

            float ratioX =
                homeReturnStartXDistance > Mathf.Epsilon
                ? remainingX / homeReturnStartXDistance
                : 0f;

            float ratioZ =
                homeReturnStartZDistance > Mathf.Epsilon
                ? remainingZ / homeReturnStartZDistance
                : 0f;

            return Mathf.Clamp01(
                1f - Mathf.Max(ratioX, ratioZ));
        }
    }

    public bool SharedResultReady =>
        !sharedPrizeCheckPending &&
        (state == CraneState.ReturningHome ||
         state == CraneState.ResultComplete);

    public bool SharedResultComplete =>
        state == CraneState.ResultComplete;

    public bool SharedAwaitingDescent =>
        state == CraneState.Idle;

    public bool SharedAutomaticFrameActive =>
        state == CraneState.Descending ||
        state == CraneState.SettlingAfterDescent ||
        state == CraneState.WaitingBeforeClose ||
        state == CraneState.Closing ||
        state == CraneState.WaitingBeforeAscending ||
        state == CraneState.Ascending ||
        state == CraneState.WaitingBeforeMoveToDropPoint ||
        state == CraneState.MovingToDropPoint ||
        state == CraneState.WaitingBeforeRelease;

    public Rigidbody SharedDetectedPrize => detectedPrize;

    public IReadOnlyList<Rigidbody> SharedDetectedPrizes =>
        sharedDetectedPrizes;

    public bool CanAcceptPrizeDetection =>
        !sharedGameManaged &&
        detectedPrize == null &&
        (state == CraneState.OpeningAtDropPoint ||
         state == CraneState.WaitingForPrizeDetection);

    public void CollectSharedPrizesAtResult()
    {
        sharedDetectedPrizes.Clear();

        if (prizeExitDetector != null)
        {
            prizeExitDetector.CollectPrizesInExit(
                sharedDetectedPrizes
            );
        }

        detectedPrize =
            sharedDetectedPrizes.Count > 0
            ? sharedDetectedPrizes[0]
            : null;

        if (resultDisplay != null)
        {
            if (sharedDetectedPrizes.Count > 0)
                resultDisplay.ShowSuccess();
            else
                resultDisplay.ShowFailure();
        }
    }

    public void PresentSharedPrizeForSnapshot(
        Rigidbody prize)
    {
        if (prizeResultPresenter == null) return;

        prizeResultPresenter.RestorePrizeLayer();
        prizeResultPresenter.ShowPrize(prize);
    }

    public void HideSharedPrizeAfterSnapshot(
        Rigidbody prize)
    {
        if (prizeResultPresenter != null)
            prizeResultPresenter.RestorePrizeLayer();

        if (prize != null)
            prize.gameObject.SetActive(false);
    }    

    public string SharedStatus => state.ToString();

    public float StandaloneTimeLimit => playTimeLimit;

    public void UseSharedGame()
    {
        sharedGameManaged = true;
        waitForDifficultySelection = true;
    }

    public void PrepareSharedPlay(float minimumY)
    {
        sharedPrizeCheckPending = false;
        sharedPrizeCheckRemaining = 0f;

        if (!sharedGameManaged) return;

        if (resultDisplay != null)
            resultDisplay.HideAll();

        if (prizeExitDetector != null)
            prizeExitDetector.ResetDetection();

        if (prizeResultPresenter != null)
            prizeResultPresenter.RestorePrizeLayer();

        foreach (Rigidbody prize in sharedDetectedPrizes)
        {
            if (prize != null)
                prize.gameObject.SetActive(false);
        }

        sharedDetectedPrizes.Clear();

        detectedPrize = null;
        minY = minimumY;
        stateTimer = 0f;
        state = CraneState.WaitingForDifficulty;
        remainingPlayTime = playTimeLimit;
        playTimerRunning = false;
    }

    public void PrepareNextSharedPlay()
    {
        PrepareSharedPlay(minY);
    }

    public void StartSharedPlay(float seconds)
    {
        if (!sharedGameManaged ||
            state != CraneState.WaitingForDifficulty)
            return;

        remainingPlayTime = Mathf.Max(0f, seconds);
        state = CraneState.Idle;
        playTimerRunning = false;
    }

    public void SetSharedRemainingTime(float seconds)
    {
        if (!sharedGameManaged) return;

        remainingPlayTime = Mathf.Max(0f, seconds);

        if (remainingPlayTime <= 0f &&
            state == CraneState.Idle)
        {
            BeginDescending();
        }
    }

    // 結果画面の案内に使う、現在の入力モードの再開キー。
    public KeyCode NextGameKey { private get; set; } = KeyCode.Space;


    // ゲーム開始時に操作制限時間のカウントを開始する。
    private void Start()
    {
        // 起動時のクレーン位置を初期位置として保存する。
        if (mainCrane != null)
        {
            initialMainCraneZ = mainCrane.localPosition.z;
        }

        if (mainLifMag != null)
        {
            initialMainLifMagX = mainLifMag.localPosition.x;
        }

        if (resultDisplay != null)
        {
            resultDisplay.HideAll();
        }
        
        if (waitForDifficultySelection)
        {
            state = CraneState.WaitingForDifficulty;
            remainingPlayTime = playTimeLimit;
            playTimerRunning = false;
        }
        else
        {
            ResetPlayTimer();
        }
    }

    // 降下 → 待機 → 爪を閉じる → 待機 → 上昇 → 取出口へ移動、
    // の自動動作を状態に応じて実行する。
    private void Update()
    {
        if (sharedGameManaged) return;

        if (!playTimerRunning) return;
        if (state != CraneState.Idle) return;

        remainingPlayTime -= Time.deltaTime;

        if (remainingPlayTime <= 0f)
        {
            remainingPlayTime = 0f;
            BeginDescending();
        }
    }

    // 降下・待機・爪の開閉・上昇など、自動動作中は前後左右の移動を禁止する。
    private bool IsOperationLocked
    {
        get
        {
            return state != CraneState.Idle
                || (claw != null && claw.IsMoving);
        }
    }

    // Tで自動降下する。降下中に再度Tを押すとその場で停止し、
    // 一定時間待機した後に爪を閉じて自動上昇する。
    public void ToggleLift()
    {
        if (centerLifMag == null) return;

        // 爪が開閉途中ならTは受け付けない。
        if (claw != null && claw.IsMoving) return;

        // 待機中にTを押したら、制限時間を終了して降下開始。
        if (state == CraneState.Idle)
        {
            BeginDescending();
            return;
        }

        // 降下中にTを押したら、実際のハンド位置で停止する。
        if (state == CraneState.Descending)
        {
            if (handSuspension != null)
            {
                Vector3 position = centerLifMag.localPosition;

                position.y = Mathf.Max(
                    position.y,
                    handSuspension.GetCommandYForHandDrop(
                        centerLifMag,
                        Vector3.zero,
                        minY,
                        maxY
                    )
                );

                centerLifMag.localPosition = position;

                handSuspension.BrakeNearDescentEnd();
            }

            state = CraneState.SettlingAfterDescent;
            stateTimer = descentSettleTimeout;
        }

    }

    // Gキーによる爪の手動開閉。
    public void ToggleClaw()
    {
        if (claw == null) return;

        // 自動操作中は手動で爪を操作できない。
        if (state != CraneState.Idle) return;

        // 開閉途中で再度押して反転するのを防ぐ。
        if (claw.IsMoving) return;

        claw.Toggle();
    }

    // 降下 → 待機 → 爪を閉じる → 待機 → 上昇 → 取出口へ移動
    // → 待機 → 爪を開いて景品を解放、の自動動作を状態に応じて実行する。
    private void FixedUpdate()
    {
        if (sharedPrizeCheckPending)
        {
            sharedPrizeCheckRemaining -=
                Time.fixedDeltaTime;

            if (sharedPrizeCheckRemaining <= 0f)
            {
                sharedPrizeCheckPending = false;
            }
        }

        if (centerLifMag == null) return;

        float step = GetLocalStep(
            centerLifMag,
            Vector3.up,
            upDownSpeed
        );

        Vector3 position = centerLifMag.localPosition;

        switch (state)
        {            
            case CraneState.Descending:
            {
                // 予測より先に景品に触れた場合にも傾斜降下を開始。
                if (enableTiltDescent &&
                    !tiltDescentActive &&
                    handSuspension != null &&
                    descentContactManager != null &&
                    descentContactManager.AnyTouching &&
                    !descentContactManager.MustStopTiltDescent)
                {
                    BeginTiltDescent();
                }

                bool stopAtCurrent =
                    descentContactManager != null &&
                    (tiltDescentActive
                        ? descentContactManager.MustStopTiltDescent
                        : descentContactManager.AnyTouching);

                if (tiltDescentActive &&
                    descentContactManager != null &&
                    descentContactManager.HasExcessivePrizePenetration())
                {
                    stopAtCurrent = true;

                    Debug.LogWarning(
                        "傾斜降下停止：景品への食い込みを検知");
                }

                if (tiltDescentActive && handSuspension != null)
                {
                    tiltDescentElapsed += Time.fixedDeltaTime;

                    if (tiltDescentElapsed >= maximumTiltDescentTime)
                    {
                        stopAtCurrent = true;
                        Debug.Log("傾斜降下停止：時間上限");
                    }

                    float slack = handSuspension.RopeSlack;

                    bool supported =
                        descentContactManager != null &&
                        descentContactManager.TouchingFingerCount > 0;

                    bool settled =
                        supported &&
                        slack >= contactMinimumSlack &&
                        handSuspension.IsContactMotionSettled(
                            contactSettleLinearSpeed,
                            contactSettleAngularSpeed
                        );

                    tiltStableElapsed = settled
                        ? tiltStableElapsed + Time.fixedDeltaTime
                        : 0f;

                    if ((settled &&
                        tiltStableElapsed >= contactSettleTime)
                        || slack >= contactMaximumSlack)
                    {
                        stopAtCurrent = true;
                    }
                }

                // 床・上部連結部・全爪接触、または姿勢安定で停止。
                if (stopAtCurrent)
                {
                    if (tiltDescentActive && handSuspension != null)
                    {
                        Debug.Log(
                            name +
                            " / 傾斜降下停止時" +
                            " / 傾斜角度: " +
                            Vector3.Angle(
                                handSuspension.transform.up,
                                Vector3.up
                            ).ToString("F2") +
                            "° / たるみ: " +
                            handSuspension.RopeSlack.ToString("F3") +
                            " / 接触爪数: " +
                            descentContactManager.TouchingFingerCount +
                            " / 上部接触: " +
                            descentContactManager.BodyTouching +
                            " / 強制停止判定: " +
                            descentContactManager.MustStopTiltDescent
                        );
                    }

                    if (handSuspension != null)
                    {
                        position.y = Mathf.Max(
                            position.y,
                            handSuspension.GetCommandYForHandDrop(
                                centerLifMag,
                                Vector3.zero,
                                minY,
                                maxY
                            )
                        );

                        centerLifMag.localPosition = position;
                    }

                    Debug.Log(
                        "降下停止：接触または姿勢安定 Y = "
                        + position.y
                    );

                    if (tiltDescentActive && handSuspension != null)
                    {
                        handSuspension.BrakeNearDescentEnd();

                        state = CraneState.SettlingAfterDescent;
                        stateTimer = descentSettleTimeout;
                    }
                    else
                    {
                        BeginWaitingBeforeClose();
                    }

                    break;
                }

                // 景品接触後はロープの送り出し速度を下げる。
                float descentStep = tiltDescentActive
                    ? step * contactDescentSpeedRatio
                    : step;

                float nextY = Mathf.MoveTowards(
                    position.y,
                    minY,
                    descentStep
                );

                Vector3 localMovement =
                    Vector3.up * (nextY - position.y);

                Vector3 worldMovement =
                    centerLifMag.parent != null
                    ? centerLifMag.parent.TransformVector(
                        localMovement)
                    : localMovement;

                Vector3 predictionMovement = worldMovement;

                if (handSuspension != null)
                {
                    predictionMovement =
                        worldMovement.normalized
                        * handSuspension.GetAvailableDescentDistance(
                            worldMovement
                        );
                }

                // 傾斜中も床・台・連結部への接触予測は継続。
                if (descentContactManager != null
                    && descentContactManager.TryGetSafeDescentDistance(
                        predictionMovement,
                        out float safeDistance,
                        out Collider stopTarget,
                        tiltDescentActive))
                {
                    bool beginTilt =
                        enableTiltDescent &&
                        handSuspension != null &&
                        descentContactManager.LastPredictionWasFingerPrize;

                    if (handSuspension != null)
                    {
                        position.y =
                            handSuspension.GetCommandYForHandDrop(
                                centerLifMag,
                                predictionMovement.normalized
                                    * safeDistance,
                                minY,
                                maxY
                            );
                    }
                    else
                    {
                        position.y = Mathf.Lerp(
                            position.y,
                            nextY,
                            safeDistance / worldMovement.magnitude
                        );
                    }

                    centerLifMag.localPosition = position;

                    if (handSuspension != null)
                        handSuspension.BrakeNearDescentEnd();

                    descentContactManager.ReleaseRotationConstraint(
                        stopTarget
                    );

                    // 最初の接触対象が爪と景品なら、
                    // 完全停止せずに傾斜降下へ移行する。
                    if (beginTilt)
                    {
                        if (!tiltDescentActive)
                            BeginTiltDescent();
                        break;
                    }

                    Debug.Log(
                        "降下停止：予測接触 / "
                        + stopTarget.name
                        + " / Y = "
                        + position.y
                    );

                    state = CraneState.SettlingAfterDescent;
                    stateTimer = descentSettleTimeout;

                    break;
                }

                position.y = nextY;

                centerLifMag.localPosition = position;

                if (Mathf.Approximately(position.y, minY))
                {
                    Debug.Log(
                        "降下停止：下限到達 Y = " + position.y
                    );

                    if (handSuspension != null)
                        handSuspension.BrakeNearDescentEnd();

                    state = CraneState.SettlingAfterDescent;
                    stateTimer = descentSettleTimeout;
                }

                break;
            }

            case CraneState.SettlingAfterDescent:
            {
                stateTimer -= Time.fixedDeltaTime;

                bool touching =
                    descentContactManager != null
                    && descentContactManager.AnyTouching;

                bool reached =
                    handSuspension == null
                    || handSuspension.HasReachedCommandLength();

                // 実際にハンドの上下動が収まったか確認する。
                bool settled =
                    handSuspension == null
                    || (handSuspension.IsVerticalMotionSettled &&
                        (!tiltDescentActive ||
                        handSuspension.IsContactMotionSettled(
                            contactSettleLinearSpeed,
                            contactSettleAngularSpeed
                        )));

                if (touching && handSuspension != null)
                {
                    position.y = Mathf.Max(
                        position.y,
                        handSuspension.GetCommandYForHandDrop(
                            centerLifMag,
                            Vector3.zero,
                            minY,
                            maxY
                        )
                    );

                    centerLifMag.localPosition = position;
                }

                // 到達待機中も落下速度を制御する。
                if (handSuspension != null)
                {
                    handSuspension.BrakeNearDescentEnd();
                }

                // 停止位置に到達し、上下動が収まるまで待つ。
                if (((touching || reached) && settled)
                    || stateTimer <= 0f)
                {
                    if (!((touching || reached) && settled))
                    {
                        Debug.LogWarning(
                            "ハンドの到達待ち：タイムアウト"
                        );
                    }

                    if (handSuspension != null)
                    {
                        Debug.Log(
                            "ハンド降下完了 / 実際のロープ長 = "
                            + handSuspension.ActualRopeLength
                        );
                    }

                    BeginWaitingBeforeClose();

                }

                break;
            }

            case CraneState.WaitingBeforeClose:

                stateTimer -= Time.fixedDeltaTime;

                if (stateTimer <= 0f)
                {
                    BeginClosing();
                }

                break;

            case CraneState.Closing:

                // 爪が閉じ終わった時点で、2本以上の爪が
                // 同じ景品に触れていればその景品を保持する。
                if (claw == null || !claw.IsMoving)
                {
                    if (prizeGrabber != null)
                    {
                        prizeGrabber.TryGrab();
                    }

                    state = CraneState.WaitingBeforeAscending;
                    stateTimer = afterCloseDelay;
                }

                break;

            case CraneState.WaitingBeforeAscending:

                stateTimer -= Time.fixedDeltaTime;

                if (stateTimer <= 0f)
                {
                    if (handSuspension != null)
                    {
                        handSuspension.SetContactTilt(false);
                    }
                    
                    state = CraneState.Ascending;
                }

                break;

            case CraneState.Ascending:

                position.y = Mathf.MoveTowards(
                    position.y,
                    maxY,
                    step
                );

                centerLifMag.localPosition = position;

                // 最上部まで戻ったら、少し待ってから取出口へ移動する。
                if (Mathf.Approximately(position.y, maxY))
                {
                    tiltDescentActive = false;
                    tiltStableElapsed = 0f;

                    if (handSuspension != null)
                    {
                        handSuspension.SetContactTilt(false);
                    }

                    state = CraneState.WaitingBeforeMoveToDropPoint;
                    stateTimer = beforeMoveToDropDelay;
                }
            
                break;

            case CraneState.WaitingBeforeMoveToDropPoint:

                stateTimer -= Time.fixedDeltaTime;

                if (stateTimer <= 0f)
                {
                    state = CraneState.MovingToDropPoint;
                }

                break;

            case CraneState.MovingToDropPoint:

                if (prizeDropPoint == null
                    || mainCrane == null
                    || mainLifMag == null)
                {
                    state = CraneState.Idle;
                    break;
                }

                // PrizeDropPointのワールド座標を、
                // 各移動対象が使用しているローカル座標へ変換する。
                Vector3 mainCraneTargetLocal =
                    mainCrane.parent != null
                        ? mainCrane.parent.InverseTransformPoint(prizeDropPoint.position)
                        : prizeDropPoint.position;

                Vector3 mainLifMagTargetLocal =
                    mainLifMag.parent != null
                        ? mainLifMag.parent.InverseTransformPoint(prizeDropPoint.position)
                        : prizeDropPoint.position;

                // 通常の移動範囲を超えないように目標位置を制限する。
                float targetZ = Mathf.Clamp(
                    mainCraneTargetLocal.z,
                    minZ,
                    maxZ
                );

                float targetX = Mathf.Clamp(
                    mainLifMagTargetLocal.x,
                    minX,
                    maxX
                );

                Vector3 mainCranePosition = mainCrane.localPosition;
                Vector3 mainLifMagPosition = mainLifMag.localPosition;

                float forwardBackStep =
                    GetLocalStep(mainCrane, Vector3.forward, forwardBackSpeed);

                float leftRightStep =
                    GetLocalStep(mainLifMag, Vector3.right, leftRightSpeed);

                // 前後方向を取出口へ近づける。
                mainCranePosition.z = Mathf.MoveTowards(
                    mainCranePosition.z,
                    targetZ,
                    forwardBackStep
                );

                // 左右方向を取出口へ近づける。
                mainLifMagPosition.x = Mathf.MoveTowards(
                    mainLifMagPosition.x,
                    targetX,
                    leftRightStep
                );

                mainCrane.localPosition = mainCranePosition;
                mainLifMag.localPosition = mainLifMagPosition;

                // 前後・左右とも取出口に到着したら、
                // 少し待ってから爪を開く。
                if (Mathf.Approximately(mainCranePosition.z, targetZ)
                    && Mathf.Approximately(mainLifMagPosition.x, targetX))
                {
                    state = CraneState.WaitingBeforeRelease;
                    stateTimer = beforeReleaseDelay;
                }

                break;

            case CraneState.WaitingBeforeRelease:

                stateTimer -= Time.fixedDeltaTime;

                if (stateTimer <= 0f)
                {
                    // 取出口で爪を開き始める。
                    if (claw != null)
                    {
                        claw.Open();
                    }

                    // 保持している景品を解放し、重力で取出口へ落下させる。
                    if (prizeGrabber != null)
                    {
                        prizeGrabber.Release();
                    }

                    state = CraneState.OpeningAtDropPoint;                

                    stateTimer = afterOpenReturnDelay;
                }

                break;

            case CraneState.OpeningAtDropPoint:

                if (claw == null || !claw.IsMoving)
                {
                    if (sharedGameManaged)
                    {
                        stateTimer -= Time.fixedDeltaTime;

                        if (stateTimer > 0f)
                            break;

                        sharedPrizeCheckPending = true;

                        sharedPrizeCheckRemaining =
                            finalPrizeSettleWait;


                        homeReturnStartXDistance =
                            Mathf.Abs(
                                mainLifMag.localPosition.x -
                                initialMainLifMagX);

                        homeReturnStartZDistance =
                            Mathf.Abs(
                                mainCrane.localPosition.z -
                                initialMainCraneZ);

                        state = CraneState.ReturningHome;
                    }
                    else
                    {
                        state = CraneState.WaitingForPrizeDetection;
                        stateTimer = prizeDetectionTimeout;
                    }
                }

                break;

            case CraneState.WaitingForPrizeDetection:

                stateTimer -= Time.fixedDeltaTime;

                // 制限時間内に景品が検出されなければ失敗とする。
                if (stateTimer <= 0f)
                {
                    if (resultDisplay != null)
                    {
                        resultDisplay.ShowFailure();
                    }

                    state = CraneState.ReturningHome;
                }

                break;

            case CraneState.WaitingBeforePrizeDisplay:

                stateTimer -= Time.fixedDeltaTime;

                if (stateTimer <= 0f)
                {
                    // 景品を画面中央へ表示する。
                    if (prizeResultPresenter != null && detectedPrize != null)
                    {
                        prizeResultPresenter.ShowPrize(detectedPrize);
                    }

                    // 同時にPRIZE GET!を景品と重ならない位置へ移動する。
                    if (resultDisplay != null)
                    {
                        resultDisplay.MoveForPrizeDisplay();
                    }

                    // 同時にクレーンの初期位置への復帰を開始する。
                    state = CraneState.ReturningHome;
                }

                break;

            case CraneState.ReturningHome:

                Vector3 returnCranePosition = mainCrane.localPosition;
                Vector3 returnLifMagPosition = mainLifMag.localPosition;

                float returnForwardBackStep =
                    GetLocalStep(mainCrane, Vector3.forward, forwardBackSpeed);

                float returnLeftRightStep =
                    GetLocalStep(mainLifMag, Vector3.right, leftRightSpeed);

                returnCranePosition.z = Mathf.MoveTowards(
                    returnCranePosition.z,
                    initialMainCraneZ,
                    returnForwardBackStep
                );

                returnLifMagPosition.x = Mathf.MoveTowards(
                    returnLifMagPosition.x,
                    initialMainLifMagX,
                    returnLeftRightStep
                );

                mainCrane.localPosition = returnCranePosition;
                mainLifMag.localPosition = returnLifMagPosition;

                // 前後・左右ともゲーム開始時の位置へ戻ったら停止する。
                if (Mathf.Approximately(returnCranePosition.z, initialMainCraneZ)
                    && Mathf.Approximately(returnLifMagPosition.x, initialMainLifMagX))
                {
                    tiltDescentActive = false;
                    tiltStableElapsed = 0f;

                    if (handSuspension != null)
                    {
                        handSuspension.SetContactTilt(false);
                    }

                    state = CraneState.ResultComplete;

                    // クレーンが初期位置へ戻ったら次ゲームへの案内を表示する。
                    if (resultDisplay != null)
                    {
                        if (!sharedGameManaged)
                            resultDisplay.ShowNextGamePrompt(NextGameKey);
                    }
                }

                break;

            case CraneState.ResultComplete:

                // 結果画面を表示したまま待機する。
                break;               
        }
    }
    
    private void BeginTiltDescent()
    {
        if (handSuspension == null)
            return;

        tiltDescentActive = true;
        tiltDescentElapsed = 0f;
        tiltStableElapsed = 0f;

        handSuspension.SetContactTilt(true);

        Debug.Log("傾斜降下開始");
    }

    // 操作時間を終了し、現在位置から自動降下を開始する。
    private void BeginDescending()
    {
        if (state != CraneState.Idle) return;

        playTimerRunning = false;

        // 実際のハンドの物理制御を取得する。
        handSuspension =
            descentContactManager != null
            ? descentContactManager
                .GetComponentInParent<HandSuspension>()
            : null;

        tiltDescentActive = false;
        tiltStableElapsed = 0f;

        if (handSuspension != null)
        {
            handSuspension.SetContactTilt(false);
        }

        if (handSuspension != null)
        {
            handSuspension.SetDescentTilt(
                enableTiltDescent
            );
        }

        // 降下開始時は爪を開いた状態にする。
        if (claw != null)
        {
            claw.Open();
        }

        state = CraneState.Descending;
    }


    // 制限時間を初期値に戻し、操作時間のカウントを開始する。
    private void ResetPlayTimer()
    {
        remainingPlayTime = playTimeLimit;
        playTimerRunning = true;
    }

    // 難易度に応じて降下下限を変更し、ゲームを開始する。
    public void BeginFirstGame(float minimumY)
    {
        if (state != CraneState.WaitingForDifficulty)
            return;

        minY = minimumY;

        state = CraneState.Idle;

        ResetPlayTimer();
    }

    // 降下を停止し、爪を閉じるまでの待機を開始する。
    private void BeginWaitingBeforeClose()
    {
        if (handSuspension != null)
        {
            float tilt = Vector3.Angle(
                handSuspension.transform.up,
                Vector3.up
            );

            Debug.Log(
                name +
                " / 降下完了" +
                " / 傾斜モード: " + tiltDescentActive +
                " / 傾斜角度: " + tilt.ToString("F2") +
                "° / ロープ角度: " +
                handSuspension.RopeTiltAngle.ToString("F2") +
                "° / ロープに対するハンド角度: " +
                handSuspension.HandToRopeTiltAngle.ToString("F2") +
                "° / ロープのたるみ: " +
                handSuspension.RopeSlack.ToString("F3") +
                " / 接触爪数: " +
                (descentContactManager != null
                    ? descentContactManager.TouchingFingerCount
                    : 0)
            );
        }

        state = CraneState.WaitingBeforeClose;
        stateTimer = beforeCloseDelay;
    }

    // 待機終了後、現在位置で爪を閉じる処理を開始する。
    private void BeginClosing()
    {
        state = CraneState.Closing;

        if (claw != null)
        {
            claw.Close();
        }
    }

    // 景品が取出口へ入ったら取得成功を表示する。
    public void NotifyPrizeDetected(Rigidbody prize)
    {
        // 共有プレイでは結果確定時に一括取得する。
        if (sharedGameManaged) return;

        if (prize == null) return;
        if (detectedPrize != null) return;

        if (state != CraneState.OpeningAtDropPoint &&
            state != CraneState.WaitingForPrizeDetection)
        {
            return;
        }

        detectedPrize = prize;

        if (resultDisplay != null)
            resultDisplay.ShowSuccess();

        state = CraneState.WaitingBeforePrizeDisplay;
        stateTimer = beforePrizeDisplayDelay;
    }

    // 入力元にかかわらず、結果表示と初期位置への復帰が完了したときだけ再開する。
    public void TryStartNextGame()
    {
        if (sharedGameManaged) return;

        if (state != CraneState.ResultComplete) return;

        StartNextGame();
    }

    // すべてを初期状態へ戻して次のゲームを開始する。
    private void StartNextGame()
    {
        if (resultDisplay != null)
        {
            resultDisplay.HideAll();
        }

        if (prizeExitDetector != null)
        {
            prizeExitDetector.ResetDetection();
        }

        // 結果表示用に変更した景品のLayerを元へ戻す。
        if (prizeResultPresenter != null)
        {
            prizeResultPresenter.RestorePrizeLayer();
        }

        // 全景品を新しいランダム位置へ再配置する。
        if (prizeManager != null)
        {
            prizeManager.ResetAndRandomizePrizes();
        }

        detectedPrize = null;
        stateTimer = 0f;
        state = CraneState.Idle;

        ResetPlayTimer();
    }

    private void OnDisable()
    {
        state = CraneState.Idle;
        stateTimer = 0f;
        playTimerRunning = false;
    }

    // 通常状態のときだけ前後移動を許可する。
    public void MoveForwardBack(float input)
    {
        if (IsOperationLocked) return;

        Move(
            mainCrane,
            Vector3.forward,
            input,
            forwardBackSpeed,
            minZ,
            maxZ,
            2
        );
    }

    // 通常状態のときだけ左右移動を許可する。
    public void MoveLeftRight(float input)
    {
        if (IsOperationLocked) return;

        Move(
            mainLifMag,
            Vector3.right,
            input,
            leftRightSpeed,
            minX,
            maxX,
            0
        );
    }

    private static void Move(Transform target, Vector3 direction, float input,
        float speedPerMinute, float min, float max, int axis)
    {
        if (target == null || Mathf.Approximately(input, 0f)) return;

        Vector3 position = target.localPosition;
        position += direction * Mathf.Clamp(input, -1f, 1f)
            * GetLocalStep(target, direction, speedPerMinute);
        position[axis] = Mathf.Clamp(position[axis], min, max);
        target.localPosition = position;
    }

    private static float GetLocalStep(Transform target, Vector3 direction, float speedPerMinute)
    {
        // 親の拡大率を補正し、1 Unity unit = 1 mとして実際の速度を指定する。
        float worldUnitsPerLocalUnit = target.parent == null
            ? 1f : target.parent.TransformVector(direction).magnitude;
        if (worldUnitsPerLocalUnit <= Mathf.Epsilon) return 0f;

        return Mathf.Max(0f, speedPerMinute) / 60f
            * Time.fixedDeltaTime / worldUnitsPerLocalUnit;
    }

    // 景品配置用：ロープ上端の水平可動域を取得する。
    public bool TryGetHorizontalTravel(
        out Vector3 origin,
        out Vector3 xSpan,
        out Vector3 zSpan)
    {
        origin = Vector3.zero;
        xSpan = Vector3.zero;
        zSpan = Vector3.zero;

        if (mainCrane == null || mainLifMag == null)
            return false;

        Transform ropeTop =
            mainLifMag.Find("RopeTopPoint");

        if (ropeTop == null)
            return false;

        Vector3 xUnit = mainLifMag.parent != null
            ? mainLifMag.parent.TransformVector(Vector3.right)
            : Vector3.right;

        Vector3 zUnit = mainCrane.parent != null
            ? mainCrane.parent.TransformVector(Vector3.forward)
            : Vector3.forward;

        origin = ropeTop.position
            + xUnit * (minX - mainLifMag.localPosition.x)
            + zUnit * (minZ - mainCrane.localPosition.z);

        xSpan = xUnit * (maxX - minX);
        zSpan = zUnit * (maxZ - minZ);

        return true;
    }    

    private void OnValidate()
    {
        if (minZ > maxZ) minZ = maxZ;
        if (minX > maxX) minX = maxX;
        if (minY > maxY) minY = maxY;

        forwardBackSpeed = Mathf.Max(0f, forwardBackSpeed);
        leftRightSpeed = Mathf.Max(0f, leftRightSpeed);
        upDownSpeed = Mathf.Max(0f, upDownSpeed);
    }
}
