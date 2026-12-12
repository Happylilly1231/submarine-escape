using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CreditsController : MonoBehaviour
{
    [SerializeField] private GameObject creditsUI;
    private InputAction _toggleMenuAction;

    private void Start()
    {
        _toggleMenuAction = PlayerManager.Instance.playerInput.actions["ToggleMenu"];
    }

    public string GetInteractText()
    {
        return LocalizationHelper.GetLocalizedText("Interact/EndingBinder_Unlocked", "E");
    }

    /// <summary>
    /// 바인더 상호작용 시 엔딩 상세 뷰 열기
    /// </summary>
    public void Interact()
    {
        // ESC키 입력 액션 변경
        // ESC 메뉴 활성화 -> 다이어리 닫기
        _toggleMenuAction.performed += OnToggleBinderInput;

        creditsUI.SetActive(true);

        FocusManager.Instance.PushFocusState(GameFocusState.Diary);
        GameManager.instance.SetCursorVisible(false); // 커서 안 보이게
    }

    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    private void OnToggleBinderInput(InputAction.CallbackContext context)
    {
        creditsUI.SetActive(false);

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
