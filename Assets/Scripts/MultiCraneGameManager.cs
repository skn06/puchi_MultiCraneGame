
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class MultiCraneGameManager : MonoBehaviour
{
    [Header("Time Settings")]
    [SerializeField] private float playTimeLimit = 15f;
    [SerializeField] private float minimumPrepareTime = 1.5f;
    [SerializeField] private float stableTime = 0.5f;
    [SerializeField] private float readyTime = 0.7f;
    [SerializeField] private float startTextTime = 0.9f;

    private enum Phase
    {
        Menu,
        Preparing,
        Ready,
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

    private readonly List<string>[] totals =
    {
        new List<string>(),
        new List<string>()
    };

    private readonly string[] roundPrize = new string[2];

    private int selectedRow;
    private int difficultyIndex;
    private int playOptionIndex;
    private int roundNumber;
    private int totalRounds;
    private int lastConfirmFrame = -1;

    private float remaining;
    private float prepareElapsed;
    private float stableElapsed;
    private float readyElapsed;
    private float startTextRemaining;

    private GUIStyle titleStyle;
    private GUIStyle mainStyle;
    private GUIStyle smallStyle;
    private GUIStyle selectedStyle;

    private void Awake()
    {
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
        remaining = playTimeLimit;

        foreach (PrizeManager manager in prizeManagers)
            manager.SetPrizesActive(false);
    }

    private void Update()
    {
        switch (phase)
        {
            case Phase.Menu:

                if (Input.GetKeyDown(KeyCode.Alpha1))
                    SelectDifficulty(0);

                if (Input.GetKeyDown(KeyCode.Alpha2))
                    SelectDifficulty(1);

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

                prepareElapsed += Time.deltaTime;

                bool settled =
                    prizeManagers[0].AreActivePrizesSettled(
                        0.15f, 0.4f)
                    &&
                    prizeManagers[1].AreActivePrizesSettled(
                        0.15f, 0.4f);

                stableElapsed = settled
                    ? stableElapsed + Time.deltaTime
                    : 0f;

                if (prepareElapsed >= minimumPrepareTime &&
                    stableElapsed >= stableTime)
                {
                    readyElapsed = 0f;
                    phase = Phase.Ready;
                }

                break;

            case Phase.Ready:

                readyElapsed += Time.deltaTime;

                if (readyElapsed >= readyTime)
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

                startTextRemaining = Mathf.Max(
                    0f, startTextRemaining - Time.deltaTime);

                if (cranes[0].SharedResultComplete &&
                    cranes[1].SharedResultComplete)
                {
                    FinishRound();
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
        if (phase != Phase.Menu) return;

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
                (int)Mathf.Sign(horizontal), 0, 1);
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
        if (phase != Phase.Menu) return;

        difficultyIndex = Mathf.Clamp(index, 0, 1);
    }

    // 赤ボタン相当：状態に応じて決定・次プレイ。
    public void Confirm()
    {
        if (lastConfirmFrame == Time.frameCount)
            return;

        lastConfirmFrame = Time.frameCount;

        if (phase == Phase.Menu)
        {
            totalRounds = playOptions[playOptionIndex];
            roundNumber = 1;

            foreach (List<string> list in totals)
                list.Clear();

            for (int i = 0; i < 2; i++)
            {
                difficulties[i].PrepareSharedDifficulty(
                    difficultyIndex == 0);
            }

            BeginPreparation();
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
        return InPlay && index >= 0 && index < 2;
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

        cameras[index].ResetView();
    }

    private void BeginPreparation()
    {
        SetPlayInput(false);

        remaining = playTimeLimit;
        prepareElapsed = 0f;
        stableElapsed = 0f;

        foreach (CraneOrbitCamera camera in cameras)
            camera.ResetView();

        phase = Phase.Preparing;
    }

    private void StartRound()
    {
        remaining = playTimeLimit;

        foreach (CraneUnit crane in cranes)
            crane.StartSharedPlay(remaining);

        phase = Phase.Playing;
        startTextRemaining = startTextTime;

        SetPlayInput(true);
    }

    private void FinishRound()
    {
        SetPlayInput(false);

        for (int i = 0; i < 2; i++)
        {
            Rigidbody prize = cranes[i].SharedDetectedPrize;

            roundPrize[i] = prize != null
                ? prize.name.Replace("Prize_", "")
                : null;

            if (roundPrize[i] != null)
                totals[i].Add(roundPrize[i]);
        }

        phase = roundNumber < totalRounds
            ? Phase.RoundResult
            : Phase.FinalResult;
    }

    private void SetPlayInput(bool value)
    {
        for (int i = 0; i < 2; i++)
        {
            controllers[i].enabled = value;
            cameras[i].SetKeyboardEnabled(value);
        }
    }

    // 簡易UI：Canvasの手動作成は不要。
    private void LateUpdate()
    {
        if (Screen.width <= 0 ||
            Screen.height <= 0)
            return;

        float scale = Mathf.Min(
            Screen.width / 1000f,
            Screen.height / 600f);

        // UI専用領域の高さ。
        float top = 64f * scale / Screen.height;
        float bottom = 66f * scale / Screen.height;

        // 上下のUI領域を除いた範囲にカメラ映像を表示。
        float cameraHeight = 1f - top - bottom;

        for (int i = 0; i < 2; i++)
        {
            if (cameras[i] == null) continue;

            Camera cam = cameras[i].GetComponent<Camera>();

            if (cam == null) continue;

            cam.rect = new Rect(
                i * 0.5f,
                bottom,
                0.5f,
                cameraHeight);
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
                    Screen.width, 64f * scale),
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
            float topBarHeight = 64f * scale;
            float bottomBarHeight = 66f * scale;
            float dividerWidth = Mathf.Max(2f, 4f * scale);

            GUI.color = Color.black;
            GUI.DrawTexture(
                new Rect(
                    (Screen.width - dividerWidth) * 0.5f,
                    topBarHeight,
                    dividerWidth,
                    Screen.height - topBarHeight - bottomBarHeight),
                Texture2D.whiteTexture);

            GUI.color = oldColor;

            if (phase == Phase.Menu || InResult)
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
                    Screen.height / scale);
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
        if (titleStyle != null) return;

        titleStyle = MakeStyle(34, true, Color.white);
        mainStyle = MakeStyle(22, false, Color.white);
        smallStyle = MakeStyle(16, false, Color.white);

        selectedStyle = MakeStyle(
            24, true, new Color(0.35f, 0.95f, 0.85f));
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

        GUI.Label(
            new Rect(250, 245, 500, 45),
            difficultyIndex == 0
                ? "[ 1 EASY ]     2 NORMAL"
                : "1 EASY     [ 2 NORMAL ]",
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

    private void DrawPlay(float width, float height)
    {
        float halfWidth = width / 2f;
        float topHeight = 64f;
        float bottomHeight = 66f;
        float bottomY = height - bottomHeight;

        // 上部バーを画面上端に固定。
        Panel(new Rect(0, 0, width, topHeight));

        GUI.Label(
            new Rect(8, 2, width * 0.28f - 16, 60),
            "PLAY " + roundNumber + " / " + totalRounds +
            "\n" + (difficultyIndex == 0 ? "EASY" : "NORMAL"),
            mainStyle);

        GUI.Label(
            new Rect(width * 0.28f, 2, width * 0.44f, 60),
            "TIME " + Mathf.CeilToInt(remaining),
            titleStyle);

        GUI.Label(
            new Rect(width * 0.72f, 2, width * 0.28f - 8, 60),
            "TOTAL " + (totals[0].Count + totals[1].Count),
            mainStyle);

        // 下部バーを画面下端に固定。
        for (int i = 0; i < 2; i++)
        {
            float x = i * halfWidth;

            Panel(new Rect(
                x, bottomY, halfWidth, bottomHeight));

            GUI.Label(
                new Rect(
                    x + 8, bottomY + 2,
                    halfWidth - 16, 28),
                "CRANE " + (i + 1),
                mainStyle);

            GUI.Label(
                new Rect(
                    x + 8, bottomY + 30,
                    halfWidth - 16, 32),
                i == 0
                    ? "WASD / E / TFGH / Q"
                    : "IJKL / O / Arrows / U",
                smallStyle);
        }

        // 準備・開始表示は画面中央に固定。
        string center = "";

        if (phase == Phase.Preparing)
            center = "PREPARING...";
        else if (phase == Phase.Ready)
            center = "READY";
        else if (startTextRemaining > 0f)
            center = "START!";

        if (center.Length > 0)
        {
            float centerX = width / 2f;
            float centerY = height / 2f;

            Panel(new Rect(
                centerX - 170,
                centerY - 47,
                340, 94));

            GUI.Label(
                new Rect(
                    centerX - 165,
                    centerY - 43,
                    330, 86),
                center, titleStyle);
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
                : "PLAY " + roundNumber +
                    " / " + totalRounds + " RESULT",
            titleStyle);

        int success =
            (roundPrize[0] != null ? 1 : 0) +
            (roundPrize[1] != null ? 1 : 0);

        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? 115f : 620f;

            GUI.Label(
                new Rect(x, 195, 265, 38),
                "CRANE " + (i + 1), mainStyle);

            GUI.Label(
                new Rect(x, 236, 265, 150),
                final
                    ? (totals[i].Count == 0
                        ? "No prize"
                        : string.Join("\n", totals[i]))
                    : (roundPrize[i] ?? "TRY AGAIN!"),
                smallStyle);

            GUI.Label(
                new Rect(x, 386, 265, 38),
                "TOTAL " + totals[i].Count, mainStyle);
        }

        GUI.Label(
            new Rect(380, 205, 240, 45),
            final ? "TOTAL SUCCESS" : "SUCCESS",
            mainStyle);

        GUI.Label(
            new Rect(380, 260, 240, 75),
            final
                ? (totals[0].Count + totals[1].Count) +
                    " / " + (totalRounds * 2)
                : success + " / 2",
            titleStyle);

        GUI.Label(
            new Rect(110, 438, 780, 36),
            final
                ? "Space / Red: back to settings"
                : "Space / Red: next play",
            smallStyle);
    }
}
