using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EndingBinder : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerInput playerInput;

    [Header("Binder Materials")]
    [SerializeField] private Renderer binderRenderer;
    [SerializeField] private Material lockedMaterial;
    [SerializeField] private Material unlockedMaterial;

    [Header("Binder Canvas")]
    [SerializeField] private GameObject unlockedLabel;
    [SerializeField] private GameObject lockedLabel;

    private EndingArchiveController endingArchiveController;
    private EEndingType endingType;

    private InputAction _toggleMenuAction;

    public bool IsUnlocked { get; private set; }

    private void Start()
    {
        _toggleMenuAction = PlayerManager.Instance.playerInput.actions["ToggleMenu"];
    }

    /// <summary>
    /// 바인더 초기화
    /// </summary>
    public void Initialize(EndingArchiveController gallery, EEndingType type, bool isUnlocked)
    {
        endingArchiveController = gallery;
        endingType = type;

        SetUnlocked(isUnlocked);
    }

    /// <summary>
    /// 해금 여부에 따른 바인더 외형 변경
    /// </summary>
    public void SetUnlocked(bool isUnlocked)
    {
        IsUnlocked = isUnlocked;

        binderRenderer.sharedMaterial = IsUnlocked ? unlockedMaterial : lockedMaterial;

        unlockedLabel.SetActive(IsUnlocked);
        lockedLabel.SetActive(!IsUnlocked);
    }

    public string GetInteractText()
    {
        if (!IsUnlocked)
        {
            return LocalizationHelper.GetLocalizedText("Interact/EndingBinder_Locked");
        }
        return LocalizationHelper.GetLocalizedText("Interact/EndingBinder_Unlocked", "E");
    }

    /// <summary>
    /// 바인더 상호작용 시 엔딩 상세 뷰 열기
    /// </summary>
    public void Interact()
    {
        if (endingArchiveController == null) return;

        if (!IsUnlocked)
        {
            Debug.Log("아직 열람할 수 없는 자료입니다.");
            return;
        }

        // ESC키 입력 액션 변경
        // ESC 메뉴 활성화 -> 다이어리 닫기
        _toggleMenuAction.performed += OnToggleBinderInput;
        endingArchiveController.OpenEndingDetail(endingType);
        FocusManager.Instance.PushFocusState(GameFocusState.Diary);
        GameManager.instance.SetCursorVisible(false); // 커서 안 보이게
    }

    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    private void OnToggleBinderInput(InputAction.CallbackContext context)
    {
        endingArchiveController.CloseEndingDetail();

        // 이전 포커스 상태로 복구
        FocusManager.Instance.PopFocusState();

        // ESC키 입력 액션 복원
        // 다이어리 닫기 -> ESC 메뉴 활성화
        _toggleMenuAction.performed -= OnToggleBinderInput;
    }

    private void OnDisable()
    {
        _toggleMenuAction.performed -= OnToggleBinderInput;
    }
}
