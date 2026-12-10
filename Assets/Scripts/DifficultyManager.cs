
using UnityEngine;

[DisallowMultipleComponent]
public class DifficultyManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PrizeManager prizeManager;
    [SerializeField] private CraneUnit crane;
    [SerializeField] private Transform clawScaleRoot;

    [Header("EASY")]
    [SerializeField] private float easyPrizeScale = 0.55f;
    [SerializeField] private float easyClawScale = 1.65f;
    [SerializeField] private float easyMinY = -7.15f;

    [Header("NORMAL")]
    [SerializeField] private float normalPrizeScale = 0.4f;
    [SerializeField] private float normalClawScale = 1.4f;
    [SerializeField] private float normalMinY = -7.5f;

    [Header("Keyboard")]
    [SerializeField] private KeyCode easyKey = KeyCode.Alpha1;
    [SerializeField] private KeyCode normalKey = KeyCode.Alpha2;

    private bool difficultySelected = false;

    private void Start()
    {
        // 難易度選択前は景品を非表示にする。
        prizeManager.SetPrizesActive(false);
    }

    private void Update()
    {
        if (difficultySelected) return;

        if (Input.GetKeyDown(easyKey))
        {
            SelectEasy();
        }
        else if (Input.GetKeyDown(normalKey))
        {
            SelectNormal();
        }
    }

    public void PrepareSharedDifficulty(bool easy)
    {
        crane.PrepareSharedPlay(
            easy ? easyMinY : normalMinY);

        prizeManager.ApplyDifficulty(
            easy ? easyPrizeScale : normalPrizeScale,
            easy);

        clawScaleRoot.localScale =
            Vector3.one *
            (easy ? easyClawScale : normalClawScale);

        prizeManager.SetPrizesActive(true);
        prizeManager.ResetAndRandomizePrizes();
    }

    // EASYを選択する。
    public void SelectEasy()
    {
        ApplyDifficulty(
            easyPrizeScale,
            easyClawScale,
            easyMinY,
            true
        );
    }

    // NORMALを選択する。
    public void SelectNormal()
    {
        ApplyDifficulty(
            normalPrizeScale,
            normalClawScale,
            normalMinY,
            false
        );
    }

    // 難易度に応じた設定を適用する。
    private void ApplyDifficulty(
        float prizeScale,
        float clawScale,
        float minimumY,
        bool freezeRotation)
    {
        if (difficultySelected) return;

        // 景品のサイズと初期姿勢を設定。
        prizeManager.ApplyDifficulty(
            prizeScale,
            freezeRotation
        );

        // 爪のサイズを変更。
        clawScaleRoot.localScale =
            Vector3.one * clawScale;

        // 景品を表示してランダム配置・落下。
        prizeManager.SetPrizesActive(true);
        prizeManager.ResetAndRandomizePrizes();

        // 降下下限を設定してゲーム開始。
        crane.BeginFirstGame(minimumY);

        difficultySelected = true;

        Debug.Log(
            "Difficulty : " +
            (freezeRotation ? "EASY" : "NORMAL")
        );
    }
}
