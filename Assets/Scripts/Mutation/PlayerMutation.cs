using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class PlayerMutation : MonoBehaviour
{
    [SerializeField] private GameObject[] spikes;
    [SerializeField] private Transform spawnSpikeViewPoint; // 가시 생성될 때 3인칭으로 보는 위치
    [SerializeField] private Transform hitViewPoint; // 가시가 바닥을 칠 때 바닥 바라보도록 하는 위치
    [SerializeField] private Image vignetteImg;
    [SerializeField] private Transform monsterHandsTransform; // 괴물 양손 트랜스폼
    [SerializeField] private GameObject itemOverlayCamera; // 아이템 든 거 보여주는 카메라

    private float _mutationInterval = 600f; // 10분 = 600초
    public int CurrentStage = 1; // 1 ~ 5단계 (게임 시작 시 1단계)
    private int _maxStage = 5;
    public bool IsCured = false; // 완전 치료 상태

    private float[] _vignetteTimes = { 1f, 2f, 5f, 10f };
    private float[] _temperatures = { 37f, 38f, 40f, 42f, 44f };

    public static event Action<Vector3> OnSpikeHitFloor; // 가시가 바닥을 쳤을 때 이벤트 
    public static event Action OnMutationCompleted; // 괴물화 완료 이벤트

    private TimerReservation _mutationTimerReservation;

    // 사운드
    [Header("Sound")]
    [SerializeField] private AudioSource mutationAudioSource;
    [SerializeField] private AudioClip spikeHitSound; // 가시로 바닥을 쾅 치는 소리
    [SerializeField] private AudioClip tinnitusSound; // 이명 소리
    [SerializeField] private AudioClip rourSound; // 포효(완전 괴물화) 소리

    private void OnEnable()
    {
        LightingManager.instance.OnLightTurnedOn += ReactLightOrSound;
        SubmarineInGameManager.instance.OnAlertStarted += ReactLightOrSound;
    }

    private void Start()
    {
        // 가시들 비활성화
        foreach (var spike in spikes)
        {
            spike.SetActive(false);
        }

        // 비네트 이미지 비활성화
        vignetteImg.gameObject.SetActive(false);

        // 괴물 손 비활성화
        monsterHandsTransform.gameObject.SetActive(false);

        if (!GameManager.instance.IsAbilityActive) // 능력 사용 게임이 아닌 일반 게임일 때만
        {
            // 괴물화 타이머 이벤트 예약 (인게임 시간에서 괴물화 간격 시간마다 괴물화 단계 진행되도록 해줌)
            _mutationTimerReservation = GameTime.Instance.ReserveEvent(_mutationInterval, () => SpawnSpike(), true);
        }
    }

    /// <summary>
    /// 완전 괴물화
    /// </summary>
    private void CompleteMutation()
    {
        SubmarineInGameManager.instance.SetActiveInGameUI(false); // 인게임 UI 비활성화

        // 완전 괴물화 이벤트 알림 -> 괴물이 더 이상 플레이어를 추적 & 공격 대상으로 여기지 않도록 함
        OnMutationCompleted?.Invoke();

        AudioManager.Instance.PlayGlobalOneShot(rourSound); // 포효 소리 재생

        Sequence seq = DOTween.Sequence();

        Quaternion playerOriginalRotation = SubmarineInGameManager.instance.player.transform.rotation;

        // 플레이어 포효 (마구 움직임)
        seq.Append(SubmarineInGameManager.instance.player.transform
            .DORotate(new Vector3(0, 15f, 0), 0.1f)
            .SetRelative()
            .SetLoops(20, LoopType.Yoyo)
            .SetEase(Ease.InOutFlash));

        seq.AppendCallback(() =>
        {
            // 회전값 다시 원상복구
            SubmarineInGameManager.instance.player.transform.rotation = playerOriginalRotation;

            // 1인칭 시점으로 바뀌고 아래 보도록 클로즈업
            Camera.main.transform.position = hitViewPoint.position;
            Camera.main.transform.rotation = hitViewPoint.rotation;

            // 플레이어 머리 다시 안 보이게 함
            SubmarineInGameManager.instance.playerHeadRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

            // 괴물 손 활성화
            monsterHandsTransform.gameObject.SetActive(true);
        });

        // 손 시야 밖에서 서서히 가운데로 나옴
        seq.Append(monsterHandsTransform.DOLocalMoveZ(0f, 3f)).SetEase(Ease.InSine);

        // 완전 암전 & 이명 일정 시간 지속
        seq.AppendCallback(() =>
        {
            FXManager.instance.FadeOut(Color.black, 3f, () =>
            {
                FadeOutAndGameOver();
            });
            AudioManager.Instance.PlaySoundSafe(mutationAudioSource, tinnitusSound); // 이명 소리 재생
        });
    }

    private void FadeOutAndGameOver()
    {
        Sequence seq = DOTween.Sequence();

        seq.Append(FXManager.instance.fadeImage.DOFade(1f, 1f)); // 화면이 완전히 검게 변함

        // 완료되면 -> 게임 오버
        seq.OnComplete(() =>
        {
            mutationAudioSource.Stop();
            // 게임 오버
            GameManager.instance.GameOver(EEndingType.Mutation); // 괴물화 엔딩
        });
    }

    /// <summary>
    /// 가시 생성
    /// </summary>
    /// <param name="isImmediate">즉각적인 완전 괴물화 여부</param>
    public void SpawnSpike(bool isImmediate = false)
    {
        if (isImmediate)
            CurrentStage = _maxStage;
        else
            CurrentStage++; // 단계 증가

        // 현재 가시
        GameObject spike = spikes[CurrentStage - 2];

        // 포커스
        FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence); // 게임 시간 정지 포커스 상태로 변경
        // SubmarineInGameManager.instance.SetFocus(true);

        // 플레이어 머리 보이게 함
        SubmarineInGameManager.instance.playerHeadRenderer.shadowCastingMode = ShadowCastingMode.On;

        // 3인칭 시점으로 즉시 바뀌고 가시가 생성되는 등을 비춤
        Camera.main.transform.position = spawnSpikeViewPoint.position;
        Camera.main.transform.rotation = spawnSpikeViewPoint.rotation;

        itemOverlayCamera.SetActive(false); // 아이템 든 거 비추는 카메라 비활성화 (3인칭에서는 우하단에 아이템이 보이지 않으므로)

        // 1초 기다리기
        Sequence seq = DOTween.Sequence();
        seq.AppendInterval(1f);

        // 가시 생성(나중에 쑥 나오는 식으로 바꿀 예정, 지금은 그냥 딱 활성화됨) & 가시 마구 움직임 
        seq.AppendCallback(() =>
        {
            AudioManager.Instance.PlayGlobalOneShot(rourSound); // 포효 소리 재생
            if (isImmediate) // 완전 괴물화 -> 아직 활성화되지 않았던 가시들 전부 활성화
            {
                // 아직 활성화되지 않았던 가시들 전부 활성화
                foreach (var spike in spikes)
                {
                    if (!spike.activeSelf)
                    {
                        spike.SetActive(true);
                        spike.GetComponentInChildren<Animator>().SetTrigger("Rage");
                    }
                }
            }
            else // 기본 괴물화 -> 가시 1개 활성화
            {
                spike.SetActive(true);
                spike.GetComponentInChildren<Animator>().SetTrigger("Rage");
            }
        });

        // 2초 기다리기 (등 가시 움직이는 거 보여주는 중)
        seq.AppendInterval(2f);

        seq.OnComplete(() =>
        {
            if (CurrentStage == _maxStage) // 최종 단계 -> 바닥 치지 않고 그냥 나감
                CompleteMutation();
            else
                HitFloor(spike); // 최종 단계 아님 -> 바닥 치기
        });
    }

    /// <summary>
    /// 바닥 치기
    /// </summary>
    /// <param name="spike">가시</param>
    private void HitFloor(GameObject spike)
    {
        // 바닥 치기 애니메이션 재생
        spike.GetComponentInChildren<Animator>().SetTrigger("Hit");

        // 1인칭 시점으로 바뀌고 가시가 칠 바닥 즉시 클로즈업
        Camera.main.transform.position = hitViewPoint.position;
        Camera.main.transform.rotation = hitViewPoint.rotation;

        // 플레이어 머리 다시 안 보이게 함
        SubmarineInGameManager.instance.playerHeadRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        itemOverlayCamera.SetActive(true); // 아이템 든 거 비추는 카메라 활성화 (1인칭으로 다시 돌아왔으므로)

        OnSpikeHitFloor?.Invoke(transform.position + Vector3.forward * 0.5f); // 이벤트 알림

        AudioManager.Instance.PlayGlobalOneShot(spikeHitSound); // 쾅 소리 재생

        Sequence seq = DOTween.Sequence();

        // 카메라 흔들림
        seq.Append(Camera.main.transform.DOShakePosition(1f, 0.3f, 10, 90f));

        // 완료되면 포커스 종료 
        seq.OnComplete(() =>
        {
            FocusManager.Instance.PopFocusState(); // 이전 포커스 복구
            // SubmarineInGameManager.instance.SetFocus(false);
        });
    }

    /// <summary>
    /// 빛이나 소리에 대한 반응
    /// </summary>
    private void ReactLightOrSound()
    {
        if (CurrentStage == 0)
            return;

        // 초기 설정
        vignetteImg.gameObject.SetActive(true);
        float scale = _maxStage - CurrentStage;
        vignetteImg.rectTransform.localScale = new Vector3(scale, scale, 1f);

        // 이명 소리 재생
        mutationAudioSource.volume = 0f; // 볼륨 0으로 설정
        AudioManager.Instance.PlaySoundSafe(mutationAudioSource, tinnitusSound);

        Sequence seq = DOTween.Sequence();

        // 1초 페이드 인 - 비네트 알파 & 이명 볼륨
        seq.Append(vignetteImg.DOFade(1f, 1f)).SetEase(Ease.InQuad);
        seq.Join(mutationAudioSource.DOFade(1f, 1f));

        // 지속
        seq.AppendInterval(_vignetteTimes[CurrentStage - 1]);

        // 1초 페이드 아웃 - 비네트 알파 & 이명 볼륨
        seq.Append(vignetteImg.DOFade(0f, 1f)).SetEase(Ease.InQuad);
        seq.Join(mutationAudioSource.DOFade(0f, 1f));

        // 종료 처리
        seq.OnComplete(() =>
        {
            mutationAudioSource.Stop(); // 이명 소리 정지
            vignetteImg.gameObject.SetActive(false); // 비네트 이미지 비활성화
            mutationAudioSource.volume = 1f; // 볼륨 다시 1로 초기화
        });
    }

    /// <summary>
    /// 현재 체온 반환
    /// </summary>
    /// <returns>현재 체온</returns>
    public float GetCurrentTemperature()
    {
        if (IsCured) return 36.5f; // 치료 후 정상 체온
        if (CurrentStage == _maxStage) return 44.0f;

        return Mathf.Floor(Mathf.Lerp(_temperatures[CurrentStage - 1], _temperatures[CurrentStage], GameTime.Instance.TimeSinceStart / _mutationInterval) * 10f) / 10f;
    }

    private void OnDisable()
    {
        LightingManager.instance.OnLightTurnedOn -= ReactLightOrSound;
        SubmarineInGameManager.instance.OnAlertStarted -= ReactLightOrSound;

        //  모든 DOTween 연출 끄기
        transform.DOKill();
    }

    /// <summary>
    /// 치료제 투여 처리
    /// </summary>
    /// <param name="isSuccess">성공(치료) 여부</param>
    public void InjectSerum(bool isSuccess)
    {
        // 치료제 투여 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.CURE_INJECTED);

        // 포커스
        FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence); // 게임 시간 정지 포커스 상태로 변경

        // 치료 결과 데이터 바로 적용 (게임 로직)
        if (isSuccess)
        {
            Debug.Log("<color=green>치료제 투여 성공: 괴물화 진행이 억제<color>");
            Cure(); // 괴물화 치료

            SavePointManager.Instance.UpdateSavePoint(ESavePointType.CureInjected, GameTime.Instance.TimeSinceStart);
        }

        // [핵심] FXManager에게 '사운드 + 화면 효과' 통합 연출 요청
        FXManager.instance.ShowInjectionResultEffect(isSuccess, () =>
        {
            // 포커스 해제
            FocusManager.Instance.PopFocusState(); // 이전 포커스 복구

            if (!isSuccess)
            {
                // 괴물화 가속 (즉시 다음 단계 스폰)
                Debug.Log("<color=red>치료제 투여 실패: 괴물화가 가속<color>");

                // 최종 단계가 아닐 때만 즉시 다음 단계 스폰 함수 호출
                if (CurrentStage < _maxStage)
                {
                    SpawnSpike();
                }
            }
        });
    }

    /// <summary>
    /// 괴물화 치료
    /// </summary>
    public void Cure()
    {
        // 괴물화 중단(종료)
        IsCured = true;
        if (GameManager.instance.IsAbilityActive) // 만약 능력 사용 게임 중이었으면
        {
            GameManager.instance.SetAbilityActive(false); //  능력 사용 불가(금지) 게임으로 변경
            PlayerManager.Instance.playerAbility.OnChangeAbilityActive(false);
        }
        GameTime.Instance.CancelEvent(_mutationTimerReservation); // 괴물화 타이머 이벤트 취소(괴물화 종료)

        // 현재 진행 중이던 괴물화 효과(생성된 가시, 이명, 비네트) 중단
        StopMutationEffects();
    }

    /// <summary>
    /// 현재 진행 중이던 괴물화 효과(생성된 가시, 이명, 비네트) 중단
    /// </summary>
    private void StopMutationEffects()
    {
        // 모든 가시 비활성화 (이미 돋아난 가시가 있다면 제거)
        foreach (var spike in spikes)
        {
            spike.SetActive(false);
        }

        // 사운드 및 비네트 즉시 종료
        mutationAudioSource.Stop();
        vignetteImg.gameObject.SetActive(false);
    }

    /// <summary>
    /// 저장된 괴물화 상태 복원
    /// <para> - 괴물화 단계 및 치료 여부 복원 </para>
    /// <para> - 연출 없이 단계에 맞는 가시 활성화 </para>
    /// </summary>
    public void RestoreMutationState(int mutationStage, bool isCured)
    {
        CurrentStage = Mathf.Clamp(mutationStage, 1, _maxStage);
        IsCured = isCured;

        // 현재 단계에 따른 활성화할 가시 개수
        int activeSpikeCount = IsCured ? 0 : Mathf.Clamp(CurrentStage - 1, 0, spikes.Length);

        // 괴물화 단계에 맞게 가시 활성화
        for (int i = 0; i < spikes.Length; i++)
        {
            spikes[i].SetActive(i < activeSpikeCount);
        }

        // 치료된 상태라면 괴물화 타이머 취소
        if (IsCured)
        {
            GameTime.Instance.CancelEvent(_mutationTimerReservation);
            StopMutationEffects();
        }

        Debug.Log($"[PlayerMutation] 괴물화 상태 복원 완료 " + $"(단계: {CurrentStage}, 치료 여부: {IsCured})");
    }
}

