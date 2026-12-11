using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

public class NotebookController : PuzzleController
{
    protected override bool IsHoverRequired => false;
    protected override bool IsMouseRequiredAtFirst => true;

    [Header("게임 UI")]
    [SerializeField] private GameObject statUI;
    [SerializeField] private GameObject interactorUI;
    [SerializeField] private GameObject inventoryUI;

    [Header("노트북 ui")]
    [SerializeField] private GameObject notebookDisplay;
    [SerializeField] private TMP_InputField passwordInputField;
    [SerializeField] private TextMeshProUGUI[] passwordDisplay;
    [SerializeField] private GameObject failText;
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject researchPanel;
    [SerializeField] private TextMeshProUGUI[] contentText;

    [Header("USB")]
    [SerializeField] private GameObject insertedUSB; // 노트북에 꽂혀 있는 USB 오브젝트
    [SerializeField] private GameObject classifiedResearchButton;
    [SerializeField] private RectTransform scrollViewRect;

    public bool IsUSBInserted { get; private set; } = false;

    private static string corretPw = "ABYSS";
    private Coroutine checkPasswordCoroutine;

    public override void Start()
    {
        base.Start();

        InitializeInput();

        loginPanel.SetActive(true);
        mainPanel.SetActive(false);
        researchPanel.SetActive(false);

        // USB 초기화
        IsUSBInserted = false;
        insertedUSB.SetActive(false);

        UpdateUSBUI();
    }

    #region 퍼즐 시작/종료
    public override void ActivatePuzzle()
    {
        statUI.SetActive(false);
        interactorUI.SetActive(false);
        inventoryUI.SetActive(false);

        if (mainPanel.activeSelf) UpdateMainPanelContent();
        notebookDisplay.SetActive(true);

        inventoryManager.CloseInventory();
        itemEquipController.UnequipItem();

        base.ActivatePuzzle();
    }

    public override void StartPuzzle()
    {
        base.StartPuzzle();

        if (loginPanel.activeSelf)
        {
            // 이벤트 리스너 등록
            passwordInputField.onValueChanged.AddListener(OnInputChanged);
            passwordInputField.onEndEdit.AddListener(OnEndEdit); // 엔터키 입력 시 포커스 유지용

            // 바로 입력 가능하게 InputField 포커스
            passwordInputField.interactable = true;
            passwordInputField.ActivateInputField();
        }
    }

    public override void ExitPuzzle()
    {
        statUI.SetActive(true);
        interactorUI.SetActive(true);
        inventoryUI.SetActive(true);

        inventoryManager.OpenInventory();

        if (checkPasswordCoroutine != null)
        {
            StopCoroutine(checkPasswordCoroutine);
            checkPasswordCoroutine = null;
        }

        base.ExitPuzzle();

        notebookDisplay.SetActive(false);
        ResetInput();
    }

    protected override void UnsubscribeEvents()
    {
        base.UnsubscribeEvents();

        // 이벤트 리스너 해제
        passwordInputField.onValueChanged.RemoveAllListeners();
        passwordInputField.onEndEdit.RemoveAllListeners();
    }
    #endregion

    #region 비밀번호 입력
    private void InitializeInput()
    {
        passwordInputField.characterLimit = 5; // 5글자 제한
        passwordInputField.contentType = TMP_InputField.ContentType.Alphanumeric;

        ResetDisplayTexts();
    }

    /// <summary>
    /// 입력 내용이 바뀔 때 호출 (입력 중 대문자 표시)
    /// </summary>
    private void OnInputChanged(string currentInput)
    {
        ResetDisplayTexts();

        for (int i = 0; i < currentInput.Length; i++)
        {
            if (i < passwordDisplay.Length)
            {
                passwordDisplay[i].text = currentInput[i].ToString().ToUpper();
            }
        }

        if (currentInput.Length == 5)
        {
            if (checkPasswordCoroutine != null)
            {
                StopCoroutine(checkPasswordCoroutine);
            }
            checkPasswordCoroutine = StartCoroutine(CheckPasswordWithDelay(currentInput));
        }
    }

    /// <summary>
    /// 엔터 입력 등으로 포커스가 해제되는 것을 방지
    /// </summary>
    private void OnEndEdit(string text)
    {
        if (notebookDisplay.activeSelf && passwordInputField.interactable)
        {
            ResetDisplayTexts();
            passwordInputField.ActivateInputField();
        }
    }

    /// <summary>
    /// 약간의 텀(딜레이)을 주고 비밀번호 검사
    /// </summary>
    private IEnumerator CheckPasswordWithDelay(string input)
    {
        // 검사 대기 중 중복 입력 방지
        passwordInputField.interactable = false;

        yield return new WaitForSeconds(0.3f);

        if (input.ToUpper() == corretPw)
        {
            Debug.Log($"비밀번호 맞음: {input.ToUpper()}");
            UpdateMainPanelContent();

            failText.SetActive(false);
            loginPanel.SetActive(false);
            mainPanel.SetActive(true);
            PlayerNoteManager.instance.RegisterClue("Project_Abyss");
        }
        else
        {
            Debug.Log($"비밀번호 틀림: {input.ToUpper()}");
            passwordInputField.interactable = true;
            passwordInputField.text = "";
            ResetDisplayTexts();

            failText.SetActive(true);
            passwordInputField.ActivateInputField();
        }

        checkPasswordCoroutine = null;
    }

    /// <summary>
    /// 모든 표시 텍스트를 초기화
    /// </summary>
    private void ResetDisplayTexts()
    {
        foreach (var txt in passwordDisplay)
        {
            txt.text = "";
        }
        failText.SetActive(false);
    }

    /// <summary>
    /// 퍼즐 종료 시 리셋
    /// </summary>
    public void ResetInput()
    {
        passwordInputField.text = "";
        ResetDisplayTexts();
    }

    /// <summary>
    /// Notebook/Content{idx} 키를 기반으로 다국어 텍스트 적용
    /// </summary>
    private void UpdateMainPanelContent()
    {
        for (int i = 0; i < contentText.Length; i++)
        {
            if (contentText[i] == null) continue;

            string tableKey = $"Notebook/Content{i + 1}";
            string localized = LocalizationSettings.StringDatabase.GetLocalizedString("ST_UI", tableKey);

            contentText[i].text = localized;
        }
    }
    #endregion

    #region usb 삽입
    /// <summary>
    /// 노트북에 USB 삽입
    /// </summary>
    public void InsertUSB(Item usbItem)
    {
        // 이미 USB가 삽입된 경우 중복 삽입 방지
        if (IsUSBInserted || usbItem == null) return;

        // USB 보유 여부 확인
        if (!inventoryManager.CheckHasItemInInventory(usbItem)) return;

        // 인벤토리에서 USB 제거 및 장착 해제
        inventoryManager.ConsumeItemInSlot(usbItem);

        // 인벤토리 슬롯 선택 해제
        inventoryManager.SelectSlot(-1);

        // USB 삽입 상태 갱신
        IsUSBInserted = true;

        // 노트북에 삽입된 USB 오브젝트 활성화
        insertedUSB.SetActive(true);

        // 노트북 UI 갱신
        UpdateUSBUI();
    }

    /// <summary>
    /// USB 삽입 여부에 따른 노트북 UI 갱신
    /// </summary>
    private void UpdateUSBUI()
    {
        // 기밀 연구 자료 확인 버튼 활성화 여부
        classifiedResearchButton.SetActive(IsUSBInserted);

        // Scroll View 높이 변경
        scrollViewRect.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            IsUSBInserted ? 280f : 320f
        );
    }
    #endregion

    #region 연구 자료 UI
    /// <summary>
    /// 기밀 연구 자료 화면 열기
    /// </summary>
    public void OpenResearchPanel()
    {
        if (!IsUSBInserted) return;

        mainPanel.SetActive(false);
        researchPanel.SetActive(true);
    }

    /// <summary>
    /// 메인 화면으로 돌아가기
    /// </summary>
    public void OpenMainPanel()
    {
        researchPanel.SetActive(false);
        mainPanel.SetActive(true);

        UpdateMainPanelContent();
    }
    #endregion
}