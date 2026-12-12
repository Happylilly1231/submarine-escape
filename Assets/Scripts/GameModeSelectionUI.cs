
using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Localization;

/// <summary>
/// 일반 플레이 및 히든 플레이 선택 UI
/// </summary>
public class GameModeSelectionUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject selectionPanel;

    [SerializeField] private Button normalPlayButton;
    [SerializeField] private Button hiddenPlayButton;

    [Header("Hidden Play UI")]
    [SerializeField] private Image hiddenPlayBackground;
    [SerializeField] private Image hiddenPlayIcon;
    [SerializeField] private TextMeshProUGUI hiddenPlayDescription;

    [Header("Hidden Play Localization")]
    [SerializeField] private LocalizedString lockedDescription;
    [SerializeField] private LocalizedString unlockedDescription;

    [Header("Hidden Play Sprites")]
    [SerializeField] private Sprite unlockedBackgroundSprite;
    [SerializeField] private Sprite lockedBackgroundSprite;
    [SerializeField] private Sprite unlockedIconSprite;

    private Action<bool> _onModeSelected;

    private bool _isHiddenUnlocked;
    private bool _isShowing;

    private void Awake()
    {
        normalPlayButton.onClick.AddListener(SelectNormalPlay);
        hiddenPlayButton.onClick.AddListener(SelectHiddenPlay);

        selectionPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        normalPlayButton.onClick.RemoveListener(SelectNormalPlay);
        hiddenPlayButton.onClick.RemoveListener(SelectHiddenPlay);
    }

    /// <summary>
    /// 게임 모드 선택 UI 표시
    /// </summary>
    public void ShowSelection(Action<bool> onModeSelected)
    {
        if (_isShowing) return;

        FocusManager.Instance.PushFocusState(GameFocusState.Diary);

        _isShowing = true;
        _onModeSelected = onModeSelected;

        // 히든 플레이 해금 여부 검사
        _isHiddenUnlocked = GameManager.instance.CheckAbililtyUnlocked();

        UpdateHiddenPlayUI();

        selectionPanel.SetActive(true);

        // 선택지 조작을 위한 마우스 활성화
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>
    /// 히든 플레이 잠금 상태에 따른 UI 갱신
    /// </summary>
    private void UpdateHiddenPlayUI()
    {
        hiddenPlayButton.interactable = _isHiddenUnlocked;

        if (_isHiddenUnlocked)
        {
            // 해금 상태
            hiddenPlayBackground.sprite = unlockedBackgroundSprite;
            hiddenPlayIcon.sprite = unlockedIconSprite;
            hiddenPlayIcon.gameObject.SetActive(true);

            hiddenPlayDescription.text =
                unlockedDescription.GetLocalizedString();
        }
        else
        {
            // 잠금 상태
            hiddenPlayBackground.sprite = lockedBackgroundSprite;
            hiddenPlayIcon.gameObject.SetActive(false);

            hiddenPlayDescription.text =
                lockedDescription.GetLocalizedString();
        }
    }

    /// <summary>
    /// 일반 플레이 선택
    /// </summary>
    public void SelectNormalPlay()
    {
        if (!_isShowing) return;

        SelectMode(false);
    }

    /// <summary>
    /// 히든 플레이 선택
    /// </summary>
    public void SelectHiddenPlay()
    {
        if (!_isShowing) return;

        // 잠금 상태에서는 선택 불가능
        if (!GameManager.instance.CheckAbililtyUnlocked())
            return;

        // 히든 능력 플레이 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.MUTATION_ABILITY);

        SelectMode(true);
    }

    /// <summary>
    /// 선택한 게임 모드 전달
    /// </summary>
    private void SelectMode(bool isHiddenMode)
    {
        Action<bool> callback = _onModeSelected;

        HideSelection();

        callback?.Invoke(isHiddenMode);
    }

    /// <summary>
    /// 선택지 UI 닫기
    /// </summary>
    public void HideSelection()
    {
        _isShowing = false;
        _onModeSelected = null;

        selectionPanel.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
