using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SavePointPanel : PuzzleController, IInteractable
{
    protected override bool IsHoverRequired => false;
    protected override bool IsMouseRequiredAtFirst => true;

    private Collider _collider;
    private SavePointBtn _savePointBtn;

    [SerializeField] private GameObject interactUI;
    [SerializeField] private Button resetButton;

    [Header("Save Point UI")]
    [SerializeField] private CanvasGroup savePointCanvasGroup;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _savePointBtn = GetComponent<SavePointBtn>();
    }

    public override void Start()
    {
        base.Start();
        resetButton.onClick.AddListener(OnResetButtonClicked); // 모든 세이브포인트 리셋 함수 연결
        resetButton.gameObject.SetActive(false);

        SetButtonInteractable(false);
    }

    public void OnResetButtonClicked()
    {
        SavePointManager.Instance.ResetAllSaveData();
        _savePointBtn.UpdateSavePointUI();
    }

    #region IInteractable
    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    public string GetInteractText()
    {
        return LocalizationHelper.GetLocalizedText("Interact/SavePointPanel", "E");
    }

    public void Interact()
    {
        ActivatePuzzle(); // 패널 활성화
    }
    #endregion

    #region PuzzleController
    public override void ActivatePuzzle()
    {
        // 카메라 이동 중에는 버튼 입력 차단
        SetButtonInteractable(false);

        base.ActivatePuzzle();

        interactUI.SetActive(false);
        _savePointBtn.UpdateSavePointUI();
        resetButton.gameObject.SetActive(true);
    }

    public override void StartPuzzle()
    {
        base.StartPuzzle();

        _collider.enabled = false; // 콜라이더 비활성화 (UI로 쏘는 레이를 가리지 않도록)

        // 카메라 이동 완료 후 버튼 입력 허용
        SetButtonInteractable(true);
    }

    public override void ExitPuzzle()
    {
        // 퍼즐 종료 시 버튼 입력 차단
        SetButtonInteractable(false);

        base.ExitPuzzle();

        interactUI.SetActive(true);
        _collider.enabled = true;
        resetButton.gameObject.SetActive(false);
    }
    #endregion

    /// <summary>
    /// 세이브 포인트 패널의 버튼 상호작용 상태 설정
    /// </summary>
    private void SetButtonInteractable(bool isInteractable)
    {
        if (savePointCanvasGroup == null)
            return;

        savePointCanvasGroup.interactable = isInteractable;
        savePointCanvasGroup.blocksRaycasts = isInteractable;
    }
}
