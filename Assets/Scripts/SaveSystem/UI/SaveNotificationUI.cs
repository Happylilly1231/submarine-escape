using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class SaveNotificationUI : MonoBehaviour
{
    public static SaveNotificationUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform spinnerIcon; // 회전할 저장 아이콘

    [Header("Animation Settings")]
    [SerializeField] private float fadeDuration = 0.3f;
    [SerializeField] private float displayDuration = 1.5f;

    private Sequence _saveSequence;
    private Tween _spinTween;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // 시작 시 투명하게 숨김
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    /// <summary>
    /// 세이브 포인트 갱신 시 호출
    /// </summary>
    public void ShowSaveNotification()
    {
        if (canvasGroup == null) return;

        // 중복 호출 시 기존 연출 초기화
        _saveSequence?.Kill();
        _spinTween?.Kill();

        // 아이콘 회전 애니메이션 (Z축 기준 360도 무한 회전)
        if (spinnerIcon != null)
        {
            spinnerIcon.localRotation = Quaternion.identity;
            _spinTween = spinnerIcon
                .DORotate(new Vector3(0f, 0f, -360f), 1.2f, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Restart)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        // 페이드 인 -> 유지 -> 페이드 아웃 시퀀스
        _saveSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject)
            .Append(canvasGroup.DOFade(1f, fadeDuration))
            .AppendInterval(displayDuration)
            .Append(canvasGroup.DOFade(0f, fadeDuration))
            .OnComplete(() =>
            {
                _spinTween?.Kill();
            });
    }

    private void OnDestroy()
    {
        _saveSequence?.Kill();
        _spinTween?.Kill();
    }
}
