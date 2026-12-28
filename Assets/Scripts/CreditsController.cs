using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class CreditsController : MonoBehaviour, IInteractable
{
    [SerializeField] private GameObject creditsUI;
    [SerializeField] private CanvasGroup creditsCanvasGroup;
    [SerializeField] private ScrollRect creditsScrollRect;

    private InputAction _toggleMenuAction;
    private float _fadeDuration = 0.3f;
    private Tween _fadeTween;
    private bool _isOpen;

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
        if (_isOpen) return;
        _isOpen = true;

        // ESC키 입력 액션 변경
        // ESC 메뉴 활성화 -> 다이어리 닫기
        _toggleMenuAction.performed += OnToggleBinderInput;

        // 진행 중인 페이드 트윈이 있다면 중복 방지
        _fadeTween?.Kill();

        creditsUI.SetActive(true);

        // 레이아웃 강제 갱신 후 스크롤을 맨 위(1f)로 초기화
        Canvas.ForceUpdateCanvases();
        if (creditsScrollRect != null)
        {
            creditsScrollRect.verticalNormalizedPosition = 1f;
        }

        // 페이드 인 시작
        creditsCanvasGroup.alpha = 0f;
        creditsCanvasGroup.interactable = true;
        creditsCanvasGroup.blocksRaycasts = true;

        _fadeTween = creditsCanvasGroup.DOFade(1f, _fadeDuration)
            .SetUpdate(true)
            .SetLink(creditsUI);

        FocusManager.Instance.PushFocusState(GameFocusState.Diary);
    }

    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    private void OnToggleBinderInput(InputAction.CallbackContext context)
    {
        if (!_isOpen) return;
        _isOpen = false;

        // 중복 입력 방지를 위해 이벤트 즉시 해제
        _toggleMenuAction.performed -= OnToggleBinderInput;

        // 이전 포커스 상태로 복구
        FocusManager.Instance.PopFocusState();

        // 페이드 아웃 시작 (사라지는 도중 클릭 방지)
        _fadeTween?.Kill();
        creditsCanvasGroup.interactable = false;
        creditsCanvasGroup.blocksRaycasts = false;

        _fadeTween = creditsCanvasGroup.DOFade(0f, _fadeDuration)
            .SetUpdate(true)
            .SetLink(creditsUI)
            .OnComplete(() =>
            {
                creditsUI.SetActive(false);
            });
    }

    private void OnDisable()
    {
        _fadeTween?.Kill();
        if (_toggleMenuAction != null)
        {
            _toggleMenuAction.performed -= OnToggleBinderInput;
        }
    }
}
