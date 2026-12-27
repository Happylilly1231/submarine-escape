using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class IntroSequencer : MonoBehaviour
{
    [Header("기본 설정")]
    [SerializeField] private GameObject statUI;
    [SerializeField] private GameObject inventoryUI;
    [SerializeField] private GameObject interactorUI;
    [SerializeField] private PlayerCameraController playerCameraController;

    [Header("인트로 사운드")]
    [SerializeField] private AudioSource tinnitusAudioSource; // 이명
    [SerializeField] private AudioSource breathingAudioSource; // 숨소리

    [Header("청각 회복 효과")]
    [SerializeField] private AudioLowPassFilter lowPassFilter;

    [Header("시야 회복 효과")]
    [SerializeField] private Volume wakeUpVolume;

    private float initialCutoffFrequency = 350f;
    private float normalCutoffFrequency = 22000f;

    private float hearingRecoveryDelay = 7f;
    private float hearingRecoveryDuration = 13f;

    // 이명 설정
    private float tinnitusFadeDelay = 5f;
    private float tinnitusFadeDuration = 3f;

    // 숨소리 설정
    private float breathingDelay = 5f;

    // 시야 회복 설정
    private float visionRecoveryDelay = 12f;
    private float visionRecoveryDuration = 16f;

    private Tween _visionTween;

    private Animator _animator; // 레이어 0: 아무것도 없음 / 1: 인트로 / 2: 플레이어

    // 인트로 사운드 시퀀스
    private Sequence _audioSequence;

    /// <summary>
    /// 세이브 포인트를 통한 게임 시작 여부
    /// </summary>
    private bool IsSavePointLoading =>
        SavePointManager.Instance != null &&
        SavePointManager.Instance.HasPendingLoad;

    void Awake()
    {
        if (!enabled) return;

        _animator = GetComponent<Animator>();

        // 세이브 로드 또는 능력 플레이 시 일반 인트로 비활성화
        bool skipIntro = IsSavePointLoading || GameManager.instance.IsAbilityActive;
        _animator.SetLayerWeight(1, skipIntro ? 0f : 1f);

        // 카메라 컨트롤러에 인트로 시퀀스 재생 중임을 알림
        if (playerCameraController != null)
        {
            playerCameraController.IsIntroPlaying = !skipIntro;
        }

        // 일반 플레이에서만 청각이 먹먹한 상태로 시작
        if (!skipIntro)
        {
            SetLowPassFilter(true, initialCutoffFrequency);
        }
        else
        {
            SetLowPassFilter(false, normalCutoffFrequency);
        }

        // 일반 플레이에서만 흐릿한 시야 적용
        if (wakeUpVolume != null)
        {
            wakeUpVolume.weight = skipIntro ? 0f : 1f;
        }
    }

    void Start()
    {
        // 게임 초기 설정
        SubmarineInGameManager.instance.InitGame();

        if (GameManager.instance.IsAbilityActive) // 히든 능력 사용 시에 -> 인트로 아예 스킵
        {
            _animator.SetLayerWeight(1, 0f); // 인트로 레이어 끄기
            FindAnyObjectByType<AbilityIntroSequence>().PlayAbilityIntroSequence(); // 능력 사용 게임 인트로 연출 재생
            ResetIntroAudio();
            enabled = false; // 컴포넌트 비활성화
            Debug.Log("능력이 활성화되어 있으므로 -> 인트로 스킵");
            return;
        }

        // 세이브 로드 상태라면
        if (IsSavePointLoading)
        {
            Debug.Log("세이브 로드 상태");
            SkipIntroSequenceRoutine();
        }
        else
        {
            Debug.Log("새 게임 시작");
            // 새 게임인 경우에만 인트로 연출 시작
            StartCoroutine(PlayIntroSequence());
        }
    }

    /// <summary>
    /// 일반 플레이 인트로 연출
    /// </summary>
    /// <returns></returns>
    IEnumerator PlayIntroSequence()
    {
        SubmarineInGameManager.instance.SetActiveInGameUI(false); // 인게임 UI 비활성화

        transform.position = new Vector3(9.2f, 0.12f, 4.5f);
        transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        // SubmarineInGameManager.instance.IntroPause(); // 인트로 시퀀스 시작
        // 인트로 시퀀스 시작
        Debug.Log("인트로 시퀀스 시작");
        FocusManager.Instance.TransitionToState(GameFocusState.GameTimePauseSequence); // 게임 시간 정지 연출 포커스 상태로 변경
        PlayerManager.Instance.playerCameraController.enabled = true; // 카메라는 활성화

        // 이명 및 청각 회복 연출 시작
        PlayIntroAudioSequence();

        // 시야 회복 연출 시작
        PlayVisionRecovery();

        // 애니메이션이 끝날 때까지 대기
        yield return new WaitUntil(() =>
            _animator.GetCurrentAnimatorStateInfo(1).IsName("Sit To Stand") &&
            _animator.GetCurrentAnimatorStateInfo(1).normalizedTime >= 1.0f);

        yield return new WaitForSeconds(0.5f);

        transform.rotation = Quaternion.Euler(0, -180f, 0);

        Debug.Log("인트로 시퀀스 종료");

        FinalizeIntroState();
    }

    /// <summary>
    /// 세이브 로드 시 연출을 스킵하고 인게임 상태로 즉시 전환
    /// <para> - 플레이어 위치 및 스탯은 SaveHandler에서 복원 </para>
    /// <para> - 인트로 애니메이션 및 카메라 상태만 초기화 </para>
    /// </summary>
    private void SkipIntroSequenceRoutine()
    {
        Debug.Log("[인트로 스킵] 세이브 기점 로드로 인해 인트로 연출 건너뛰기 프로세스 시작.");

        // 인트로 애니메이션 및 카메라 상태 정상화
        FinalizeIntroState();
    }

    /// <summary>
    /// 인트로가 끝나거나 스킵되었을 때 공통적으로 처리해야 하는 인게임 정상화 로직
    /// </summary>
    private void FinalizeIntroState()
    {
        if (playerCameraController != null)
            playerCameraController.IsIntroPlaying = false; // 카메라 컨트롤러에 인트로 시퀀스 종료 알림

        _animator.speed = 1f;

        // 레이어 교체
        _animator.SetLayerWeight(1, 0f); // 인트로 레이어 끄기
        _animator.SetLayerWeight(2, 1f); // 플레이어 레이어 켜기

        // 시야 효과 정상화
        _visionTween?.Kill();

        if (wakeUpVolume != null)
        {
            wakeUpVolume.weight = 0f;
        }

        // 게임 재개 및 UI 표시
        FocusManager.Instance.ResetFocusState(GameFocusState.None); // 일반 포커스 상태로 초기화
        // SubmarineInGameManager.instance.Resume();
        SubmarineInGameManager.instance.SetActiveInGameUI(true); // 인게임 UI 활성화
    }

    #region 인트로 사운드

    /// <summary>
    /// 의식을 되찾는 사운드 연출
    /// </summary>
    private void PlayIntroAudioSequence()
    {
        _audioSequence?.Kill();

        // 청각이 먹먹한 상태로 시작
        SetLowPassFilter(true, initialCutoffFrequency);

        // 이명 재생
        if (tinnitusAudioSource != null)
        {
            tinnitusAudioSource.Play();
        }

        _audioSequence = DOTween.Sequence();

        // Time.timeScale의 영향을 받지 않도록 설정
        _audioSequence.SetUpdate(true);

        // 플레이어 숨소리 재생
        _audioSequence.InsertCallback(breathingDelay, () =>
        {
            if (breathingAudioSource != null)
            {
                breathingAudioSource.Play();
            }
        });

        // 숨소리가 시작되면서 이명 감소
        if (tinnitusAudioSource != null)
        {
            _audioSequence.Insert(
                tinnitusFadeDelay,
                tinnitusAudioSource
               .DOFade(0f, tinnitusFadeDuration)
               .SetEase(Ease.InOutSine)
               .OnComplete(() =>
               {
                   tinnitusAudioSource.Stop();
               })
            );
        }

        // 먹먹한 상태 유지 후 청각 회복
        _audioSequence.Insert(
            hearingRecoveryDelay,
            DOVirtual.Float(
                0f,
                1f,
                hearingRecoveryDuration,
                UpdateHearingRecovery
            ).SetEase(Ease.InCubic)
        );

        // 청각 정상화
        _audioSequence.OnComplete(() =>
        {
            SetLowPassFilter(false, normalCutoffFrequency);

            Debug.Log("[인트로] 청각 회복 완료");
        });
    }

    /// <summary>
    /// 청각 회복 진행도에 따라 필터 주파수 조절
    /// </summary>
    private void UpdateHearingRecovery(float progress)
    {
        if (lowPassFilter == null) return;

        lowPassFilter.cutoffFrequency = initialCutoffFrequency * Mathf.Pow(normalCutoffFrequency / initialCutoffFrequency, progress);
    }

    /// <summary>
    /// 청각 필터 활성화 여부 및 주파수 설정
    /// </summary>
    private void SetLowPassFilter(bool isActive, float frequency)
    {
        if (lowPassFilter == null) return;

        lowPassFilter.cutoffFrequency = frequency;
        lowPassFilter.enabled = isActive;
    }

    /// <summary>
    /// 인트로 사운드 및 청각 효과 초기화
    /// </summary>
    private void ResetIntroAudio()
    {
        _audioSequence?.Kill();
        _audioSequence = null;

        if (tinnitusAudioSource != null)
        {
            tinnitusAudioSource.Stop();
        }

        SetLowPassFilter(false, normalCutoffFrequency);
    }

    #endregion

    #region 인트로 시야
    /// <summary>
    /// 의식을 되찾으면서 시야가 선명해지는 연출
    /// </summary>
    private void PlayVisionRecovery()
    {
        if (wakeUpVolume == null) return;

        _visionTween?.Kill();

        wakeUpVolume.weight = 1f;

        _visionTween = DOTween.To(
            () => wakeUpVolume.weight,
            value => wakeUpVolume.weight = value,
            0f,
            visionRecoveryDuration
        )
        .SetDelay(visionRecoveryDelay)
        .SetEase(Ease.InOutSine)
        .SetUpdate(true)
        .OnComplete(() =>
        {
            wakeUpVolume.weight = 0f;

            Debug.Log("[인트로] 시야 회복 완료");
        });
    }
    #endregion
}
