using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public class DifficultyManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PrizeManager prizeManager;
    [SerializeField] private CraneUnit crane;
    [SerializeField] private Transform clawScaleRoot;

    [Header("Common Settings")]
    [FormerlySerializedAs("easyClawScale")]
    [SerializeField, Min(0.01f)]
    private float clawScale = 1.65f;

    [Header("EASY")]
    [SerializeField] private float easyMinY = -7.15f;

    [Header("NORMAL")]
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
        PrepareSharedDifficulty(easy, true);
    }

    public void PrepareSharedDifficulty(
        bool easy, bool generatePrizes)
    {
        crane.PrepareSharedPlay(
            easy ? easyMinY : normalMinY);

        prizeManager.ApplyDifficulty(easy);

        clawScaleRoot.localScale =
            Vector3.one * clawScale;

        if (!generatePrizes)
            return;

        prizeManager.SetPrizesActive(true);
        prizeManager.ResetAndRandomizePrizes();
    }

    public void SelectEasy()
    {
        ApplyDifficulty(
            easyMinY,
            true
        );
    }

    public void SelectNormal()
    {
        ApplyDifficulty(
            normalMinY,
            false
        );
    }

    private void ApplyDifficulty(
        float minimumY,
        bool freezeRotation)
    {
        if (difficultySelected) return;

        // 種類別固定サイズと初期回転制限を適用。
        prizeManager.ApplyDifficulty(
            freezeRotation
        );

        // 全難易度で共通の爪サイズを適用。
        clawScaleRoot.localScale =
            Vector3.one * clawScale;

        prizeManager.SetPrizesActive(true);
        prizeManager.ResetAndRandomizePrizes();

        crane.BeginFirstGame(minimumY);

        difficultySelected = true;

        Debug.Log(
            "Difficulty : " +
            (freezeRotation ? "EASY" : "NORMAL")
        );
    }
}