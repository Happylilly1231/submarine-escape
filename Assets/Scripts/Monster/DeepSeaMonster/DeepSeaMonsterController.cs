using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using DeepSeaMonsterStates;
using System;
using DG.Tweening;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;

/// <summary>
/// 심해 괴물 움직임 관리
/// </summary>
public class DeepSeaMonsterController : MonoBehaviour, IStateMachineOwner<DeepSeaMonsterController>
{
    private StateMachine<DeepSeaMonsterController> _fsm; // 상태 머신

    [Header("참조")]
    public UnderwaterPlayerMove underwaterPlayerMove; // 바닷속 플레이어 이동
    public UnderwaterInput underwaterInput; // 바닷속 플레이어 입력
    public UnderwaterPlayerStat underwaterPlayerStat; // 바닷속 플레이어 스탯 (산소, 체온, 대미지)
    public UnderwaterCameraController underwaterCameraController; // 바닷속 플레이어 카메라 컨트롤러
    [SerializeField] private Transform playerTransform; // 플레이어 트랜스폼
    public Transform PlayerTransform => playerTransform;
    public GameObject monsterGeo; // 몬스터 외형 모습
    public Light monsterLight; // 괴물 빛
    public Animator animator; // 괴물 모델의 애니메이터
    public EnergyGunController energyGunController; // 에너지 건 컨트롤러 (약화에 필요)


    [Header("끌어내리기 UI")]
    public GameObject dragDownUI;
    public Image leftTimeImage;
    public TextMeshProUGUI spaceCountText;
    public TextMeshProUGUI targetSpaceCountText;

    [Header("상태에서 필요한 변수들")]
    public Transform playerGrabPos;
    public LayerMask obstacleLayerMask;
    public ShockwaveTrigger shockwaveTrigger; // 충격파
    public float shockwaveDuration = 1f;

    [Header("최종 패턴 연출")]
    public RectTransform topBlackScreen;    // 위쪽 검은 상단 막(UI)
    public RectTransform bottomBlackScreen; // 아래쪽 검은 하단 막(UI)
    public Volume finalPatternVolume; // 최종 패턴 볼륨

    [Header("오디오")]
    public AudioSource audioSource;
    public AudioSource heartBeatAudioSource;
    public AudioSource finalPatternAudioSource;
    public AudioClip spawnSound;
    public AudioClip dragDownAttackCloseSound;
    public AudioClip moveSound;
    public AudioClip shockwaveSound;
    public AudioClip bigAttackSound;
    public AudioClip behindPlayerSound; // 플레이어 뒤에 있을 때 나는 소리
    public AudioClip weakenSound;
    public AudioClip deadSound;
    public AudioClip hideSound;

    [Header("페이드 아웃")]
    public Image vignetteImage;
    public Image blackImage;

    [Header("약화 UI")]
    [SerializeField] private GameObject weakenUI;
    [SerializeField] private Image[] weakenCountImgs;
    [SerializeField] private Image deathImage;
    // 약화 카운트 이미지 색상
    private readonly Color _inactiveWeakenColor = new Color(1f, 0f, 0f, 40f / 255f);
    private readonly Color _activeWeakenColor = new Color(1f, 0f, 0f, 240f / 255f);

    private Rigidbody _rb;
    public Rigidbody Rb => _rb;

    // 약화
    private int _weakenCount = 0; // 현재 약화 수
    public bool IsWeakenFully => _weakenCount >= 3;
    public bool IsRetreatingByPlayerAttack { get; set; } = false;

    // 최종 패턴
    private float _finalPatternDepth = 100f; // 최종 패턴 수심: 100m
    private bool _isFinalPatternClear = false; // 최종 패턴 클리어 여부
    public bool IsFinalPatternClear => _isFinalPatternClear;
    public bool IsFinalPatternPending { get; private set; } = false; // 최종 패턴 예약 여부
    public bool IsExecutingFinalPattern { get; private set; } = false; // 최종 패턴 중 여부
    public int CurrentFinalPatternCount { get; set; } = 0; // 현재 몇 번째 패턴인가
    public int MaxFinalPatternCount { get; private set; } = 5;
    private HelicopterRotor _helicopterRotor; // 헬기 로터

    // 공격
    public List<DeepSeaMonsterAttackBase> AllPatternList { get; private set; } = new List<DeepSeaMonsterAttackBase>();
    public DeepSeaMonsterAttackBase currentPattern = null;
    public float AttackCoolDown { get; private set; } = 10f; // 공격 쿨타임
    public bool IsAmbush { get; set; } = false; // 현재 기습 공격인지 여부
    public bool IsBehindPlayer { get; set; } = false; // 현재 플레이어 뒤에 있는지 여부
    public float CurrentDamageScale { get; private set; } = 1f; // 현재 대미지 배율
    public Type LastAttackPatternType { get; set; } // 이전 공격 타입
    public int ConsecutiveAttackCount { get; set; } // 이전 공격 타입의 연속 횟수
    public int MaxConsecutive { get; set; } = 2; // 최대 연속 횟수
    public bool isLastAmbushReady { get; set; } = false; // 바로 직전에 기습 공격 준비했었는지 여부 (실제 공격 성공한 것도 포함)

    // 끌어내리기
    public bool IsGrabbing { get; set; } = false; // 현재 플레이어를 잡고 있는지(끌어내리기 상태) 여부
    public int TargetSpaceCount { get; set; } = 10; // 필요한 Space 연타 횟수

    // 기타
    public int TorpedoHitCount { get; private set; } = 0; // 어뢰 발사 맞은 횟수
    public bool IsWaitingForPlayerAtCenter { get; private set; } = false; // 플레이어가 중앙에 오기를 기다리고 있는 중인지 여부
    public bool IsFSMPause { get; private set; } = false; // FSM 정지

    // 괴물 체력
    private float _hp = 100f;
    public float Hp => _hp;

    public Sequence knockbackSequence = null;

    #region 생명주기

    private void Awake()
    {
        if (underwaterPlayerMove == null) return;

        _fsm = new StateMachine<DeepSeaMonsterController>(this);
        _rb = GetComponent<Rigidbody>();

        monsterLight.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (underwaterPlayerMove == null) return;

        _helicopterRotor = FindAnyObjectByType<HelicopterRotor>(FindObjectsInactive.Include); // 비활성화된 오브젝트도 찾음

        shockwaveTrigger.gameObject.SetActive(false);
        weakenUI.SetActive(false); // 약화 UI 꺼놓기
        ResetWeakenUI();

        // 심해 탈출 세이브 포인트 로드 시 FSM 시작 방지
        if (SavePointManager.Instance != null &&
            SavePointManager.Instance.IsDeepSeaEscapeLoad)
        {
            IsFSMPause = true;
            _isFinalPatternClear = true;

            monsterGeo.SetActive(false);
            monsterLight.gameObject.SetActive(false);

            _rb.isKinematic = true;

            return;
        }

        if (IsFSMPause)
            StopFSM(); // FSM 정지
        else
            StartFSM(); // FSM 시작
    }

    private void Update()
    {
        if (underwaterPlayerMove == null || IsFSMPause) return;
        if (GameManager.instance.IsPausing) return;
        if (_isFinalPatternClear) return;

        if (underwaterPlayerMove.DisplayDepth <= _finalPatternDepth && !IsFinalPatternPending && !IsExecutingFinalPattern)
        {
            IsFinalPatternPending = true;
        }

        _fsm.Update();
    }

    private void FixedUpdate()
    {
        if (underwaterPlayerMove == null || IsFSMPause) return;
        if (GameManager.instance.IsPausing) return;
        if (_isFinalPatternClear) return;

        _fsm.FixedUpdate();

        _rb.velocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
    }

    private void OnDisable()
    {
        if (underwaterPlayerMove == null || IsFSMPause) return;

        _fsm.ExitState(); // 비활성화(파괴 직전)될 때 -> 무조건 상태 종료

        if (finalPatternAudioSource != null && finalPatternAudioSource.isPlaying)
            finalPatternAudioSource.Stop();
    }

    #endregion

    #region FSM

    /// <summary>
    /// FSM 시작
    /// </summary>
    public void StartFSM()
    {
        Debug.Log("괴물 FSM 시작");

        IsFSMPause = false; // 정지 여부 false로 변경

        monsterLight.gameObject.SetActive(true);

        // 패턴 비우고 추가
        AllPatternList.Clear();
        AllPatternList.Add(new SlamAttack(this));
        AllPatternList.Add(new SweepAttack(this));
        AllPatternList.Add(new DragDownAttack(this));

        monsterGeo.SetActive(true); // 외관 활성화
        _rb.isKinematic = false;

        // 능력 사용 게임이라면 -> 어뢰 발사 여부와 상관 없이 일단 대미지 반으로 감소
        if (GameManager.instance.IsAbilityActive)
        {
            CurrentDamageScale *= 0.5f;
        }

        // 약화 UI 켜기
        weakenUI.SetActive(true);

        // // 어뢰 맞은 횟수 설정 (로드)
        // SetTorpedoHitCountAndApplyEffect(3);

        // // 최종 패턴 테스트용
        // Weaken();
        // Weaken();
        // Weaken();

        // 스폰 상태
        _fsm.ChangeState(new StealthMoveState());
    }

    /// <summary>
    /// FSM 정지
    /// </summary>
    public void StopFSM()
    {
        IsFSMPause = true; // 정지 여부 true로 변경

        _fsm.ExitState(); // 상태 종료

        monsterGeo.SetActive(false); // 외관 비활성화
        _rb.isKinematic = true;
    }

    /// <summary>
    /// 상태 전환
    /// </summary>
    /// <param name="newState"></param>
    public void ChangeState(IState<DeepSeaMonsterController> newState)
    {
        _fsm.ChangeState(newState); // 상태 변경
    }

    #endregion

    #region 어뢰 맞기

    /// <summary>
    /// 어뢰 맞았을 시
    /// </summary>
    public void OnTorpedoHit()
    {
        TorpedoHitCount++;
        Debug.Log("심해 괴물이 어뢰에 맞음! 현재 맞은 횟수: " + TorpedoHitCount);
    }

    /// <summary>
    /// 어뢰 발사 개수 설정 및 효과 적용 (본씬 데이터 로드 및 세이브 파일 불러올 시 사용)
    /// </summary>
    public void SetTorpedoHitCountAndApplyEffect(int count)
    {
        TorpedoHitCount = count;

        if (TorpedoHitCount >= 1)
        {
            CurrentDamageScale *= 0.5f; // 대미지 1/2배
        }

        if (TorpedoHitCount >= 2)
        {
            AttackCoolDown = 15f; // 일반 공격 쿨타임 5초 증가 -> 괴물 출현 횟수 감소
        }
        if (TorpedoHitCount == 3)
        {
            TargetSpaceCount = 5; // 끌어내리기 탈출 스페이스 횟수 10 -> 5로 감소
            shockwaveDuration = 1.5f; // 충격파 1.5배 느리게
        }
    }

    #endregion

    #region 애니메이션 이벤트

    // 애니메이션 이벤트 1 (공격 내지르는 순간)
    public void OnAttackStart()
    {
        // hitBox.EnableHitbox(
        //     onSuccess: () => currentPattern.OnAttackSuccess(), // 적중 시
        //     onMiss: () => currentPattern.OnAttackMiss()       // 빗나갔을 때
        // );
    }

    // 애니메이션 이벤트 2 (공격 휘두르기가 끝나는 순간)
    public void OnAttackEnd()
    {
        // hitBox.DisableHitbox();
    }

    /// <summary>
    /// 애니메이션 이벤트 - 공격 타이밍
    /// </summary>
    public void OnAttack()
    {
        Debug.Log(currentPattern + " - 애니메이션 공격 타이밍");

        if (currentPattern != null)
        {
            currentPattern.OnAnimationAttack();
        }
    }

    #endregion

    #region 공격, 충격파

    /// <summary>
    /// 플레이어에게 대미지 (산소 감소)
    /// </summary>
    public void DamagePlayer(float amount)
    {
        underwaterPlayerStat.TakeDamage(amount * CurrentDamageScale); // 현재 대미지 배율 적용하여 대미지 줌
        underwaterPlayerStat.TriggerHitStop(0.2f); // 히트 스탑 적용
    }

    /// <summary>
    /// 충격파 날리기
    /// </summary>
    public void LaunchShockwave(Quaternion rotation, Action onAttackSuccess = null, Action onAttackMiss = null)
    {
        shockwaveTrigger.Fire(underwaterPlayerMove.BasePosition + Vector3.up * underwaterPlayerMove.MoveAscentSpeed / 2f, rotation, shockwaveDuration, onAttackSuccess, onAttackMiss
        );
    }

    #endregion

    #region 죽음

    /// <summary>
    /// 죽기
    /// </summary>
    public void Die()
    {
        Debug.Log("심해 괴물 사망");
        _hp = 0;
        if (currentPattern != null)
            currentPattern.OnAttackMiss();

        // 괴물화 상태에서 심해 괴물 처단 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.DEEPSEA_MONSTER_KILLED);

        ChangeState(new DeadState()); // 죽은 상태로 전환
    }

    #endregion

    #region 약화

    /// <summary>
    /// 약화 시
    /// </summary>
    public void Weaken()
    {
        _weakenCount++;
        Debug.Log($"괴물 {_weakenCount}차 약화!");

        // 괴물이 카메라 화면 바라보도록 회전
        Vector3 dirToPlayer = Camera.main.transform.position - Rb.position;
        if (dirToPlayer.sqrMagnitude > 0.001f)
        {
            Quaternion lookRot = Quaternion.LookRotation(dirToPlayer);
            transform.rotation = lookRot;
            Rb.rotation = lookRot;
        }

        // 약화 UI 갱신
        weakenCountImgs[_weakenCount - 1].color = _activeWeakenColor;
        if (_weakenCount >= 3)
            deathImage.fillAmount = 0f;
        else
            deathImage.fillAmount = Mathf.Max(0f, 1f - ((float)_weakenCount / 3));

        switch (_weakenCount)
        {
            case 1:
                monsterLight.color = Color.yellow; // 노랑
                IsRetreatingByPlayerAttack = true;
                ChangeState(new RetreatState()); // 후퇴
                break;
            case 2:
                monsterLight.color = new Color(1f, 0.5f, 0f); // 주황
                IsRetreatingByPlayerAttack = true;
                ChangeState(new RetreatState()); // 후퇴
                break;
            case 3:
                monsterLight.color = Color.red; // 빨강
                StartFinalPattern(); // 최종 패턴 시작
                break;
        }
    }

    /// <summary>
    /// 약화 UI 초기화
    /// </summary>
    private void ResetWeakenUI()
    {
        for (int i = 0; i < weakenCountImgs.Length; i++)
        {
            weakenCountImgs[i].color = _inactiveWeakenColor;
        }
    }

    #endregion

    #region 최종 패턴

    /// <summary>
    /// 최종 패턴 시작
    /// </summary>
    public void StartFinalPattern()
    {
        if (IsExecutingFinalPattern) return;

        Debug.Log("<color=red>최종 패턴 시작</color>");

        // 약화가 완전히 되었을 때만 -> 약화 UI 끄기
        if (IsWeakenFully)
        {
            weakenUI.SetActive(false); // 약화 UI 끄기
        }

        IsExecutingFinalPattern = true;
        IsFinalPatternPending = false;

        AttackCoolDown = 2f; // 공격 쿨타임 2초

        finalPatternAudioSource.Play();
        DOTween.To(() => finalPatternVolume.weight, x => finalPatternVolume.weight = x, 1f, 1f);
        underwaterCameraController.cameraLight.color = Color.red; // 카메라 손전등 빨간 빛으로 변경

        // 최종 패턴에서 나올 일반 공격만 일반 공격 패턴 리스트에 넣음 (내려치기, 휩쓸기)
        AllPatternList.Clear();
        AllPatternList.Add(new SlamAttack(this));
        AllPatternList.Add(new SweepAttack(this));

        // 은신 이동 상태로 이동
        ChangeState(new StealthMoveState());
    }

    /// <summary>
    /// 최종 패턴 클리어
    /// </summary>
    public void ClearFinalPattern()
    {
        Debug.Log("<color=cyan>★ 최종 패턴 클리어!</color>");

        IsExecutingFinalPattern = false;
        _isFinalPatternClear = true;
        IsRetreatingByPlayerAttack = false;

        // 수면에 이미 도달한 경우 심해 탈출 저장 조건 확인
        DeepSeaAreaController.Instance?.TrySaveDeepSeaEscape();

        // 능력 o -> 죽음 상태로 전환 / 능력 x -> 사라진 상태로 전환
        if (!GameManager.instance.IsAbilityActive)
            ChangeState(new HiddenState());
        else
            ChangeState(new DeadState());

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.AppendInterval(1f);
        seq.Append(DOTween.To(() => finalPatternVolume.weight, x => finalPatternVolume.weight = x, 0f, 1f)); // 볼륨 되돌리기
        seq.Join(DOTween.To(() => finalPatternAudioSource.volume, x => finalPatternAudioSource.volume = x, 0f, 2f)); // 오디오 페이드 아웃
        seq.JoinCallback(() =>
        {
            underwaterPlayerStat.IsSurvivalUpdateStopped = true; // 체온 감소 중단
            _helicopterRotor.IsMainRotorActive = true; // 헬기 로터 회전 시작
            DeepSeaUIManager.Instance.DisableSurvialWarning(); // 체온 경고 UI 끄기

            underwaterCameraController.cameraLight.color = Color.white; // 카메라 손전등 하얀 빛으로 되돌리기 
        });
        seq.OnComplete(() =>
        {
            underwaterPlayerMove.SetMoveAscentSpeed(15f); // 클리어 이후 -> 상승 속도 매우 빠르게(플레이어 기본 상승 속도의 약 7배 정도)
        });
    }

    /// <summary>
    /// 실패 시 게임 오버 연출 코루틴 -> 먹히면서 눈 감기고 게임 오버
    /// </summary>
    public IEnumerator GameOverSequenceCoroutine()
    {
        Debug.Log("게임 오버 연출 시작");

        energyGunController.ExitAimMode();
        FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence);

        // UI 끄기
        DeepSeaUIManager.Instance?.gameObject.SetActive(false); // 헬멧 UI 끄기
        weakenUI.SetActive(false); // 약화 UI 끄기
        if (GameManager.instance.IsAbilityActive) // 능력 게임일 때 -> 스탯 UI, 능력 UI 끄기
        {
            DeepSeaUIManager.Instance.StatUI.SetActive(false); // 스탯 UI 끄기
            PlayerManager.Instance.playerAbility.abilityUI.SetShowAbilityUI(false); // 능력 UI 끄기
        }

        animator.speed = 0.1f;

        // 연출 시작
        Sequence gameOverSequence = DOTween.Sequence();
        gameOverSequence.SetUpdate(true); // timeScale 영향을 받지 않도록 unscaled time 설정

        // 먹혀서 비네트 & 페이드아웃 UI 연출
        gameOverSequence.Append(blackImage.DOFade(1f, 0.1f)); // 화면이 완전히 검게 변함
        gameOverSequence.Join(vignetteImage.rectTransform.DOScale(Vector3.one, 0.1f));

        // 오디오 페이드 아웃
        gameOverSequence.Join(DOTween.To(() => finalPatternAudioSource.volume, x => finalPatternAudioSource.volume = x, 0f, 1f));

        // 해당 연출이 완전히 끝날 때까지 코루틴 대기
        yield return gameOverSequence.WaitForCompletion();

        // 게임 오버
        Debug.Log("게임 오버! 플레이어가 괴물에게 삼켜졌습니다.");
        GameManager.instance.GameOver(EEndingType.DeepSeaMonsterDeath);
        yield break;
    }

    /// <summary>
    /// 삼키기 공격 중 약점 맞았을 때 -> 넉백
    /// </summary>
    public void OnSwallowWeakPointHit()
    {
        Vector3 startPos = Rb.position;
        Vector3 targetPos = Rb.position + playerTransform.forward * 5f;

        knockbackSequence = DOTween.Sequence().SetLink(gameObject);
        knockbackSequence.Append(Rb.DOMove(targetPos, 1.5f).SetEase(Ease.OutExpo));
        knockbackSequence.Append(Rb.DOMove(startPos, 0.5f));
        knockbackSequence.OnComplete(() =>
        {
            Debug.Log("삼키기 공격 약점 맞았을 때 괴물 넉백 완료");
            knockbackSequence = null;
        });
    }
    #endregion

    #region 최종 패턴 상태 복원
    /// <summary>
    /// 세이브 포인트 로드 시 최종 패턴 완료 상태 복원
    /// </summary>
    public void RestoreFinalPatternClear()
    {
        // 최종 패턴 진행 상태 복원
        _isFinalPatternClear = true;
        IsExecutingFinalPattern = false;
        IsFinalPatternPending = false;

        CurrentFinalPatternCount = MaxFinalPatternCount;

        IsRetreatingByPlayerAttack = false;

        // 괴물 FSM 비활성화
        IsFSMPause = true;

        // 괴물 외관 및 공격 비활성화
        monsterGeo.SetActive(false);
        monsterLight.gameObject.SetActive(false);

        shockwaveTrigger.gameObject.SetActive(false);
        weakenUI.SetActive(false);

        if (_rb != null)
            _rb.isKinematic = true;

        // 최종 패턴 연출 초기화
        if (finalPatternVolume != null)
            finalPatternVolume.weight = 0f;

        if (finalPatternAudioSource != null)
            finalPatternAudioSource.Stop();

        // 산소 및 체온 감소 중단
        underwaterPlayerStat.IsSurvivalUpdateStopped = true;

        // 생존 경고 UI 비활성화
        DeepSeaUIManager.Instance?.DisableSurvialWarning();

        // 헬기 로터 회전
        if (_helicopterRotor != null)
            _helicopterRotor.IsMainRotorActive = true;

        // 손전등 색상 초기화
        underwaterCameraController.cameraLight.color = Color.white;

        // 최종 패턴 이후 상승 속도 복원
        underwaterPlayerMove.SetMoveAscentSpeed(15f);

        // 괴물 오브젝트 비활성화
        gameObject.SetActive(false);

        Debug.Log("[DeepSeaMonsterController] 최종 패턴 완료 상태 복원");
    }
    #endregion

    #region 플레이어 중앙

    public bool CheckPlayerAtCenter()
    {
        return !underwaterPlayerMove.IsActionLocked;
    }

    public IEnumerator WaitPlayerAtCenterRoutine(Action onWaitCompleted)
    {
        IsWaitingForPlayerAtCenter = true;

        if (underwaterPlayerMove.IsActionLocked)
            yield return new WaitUntil(() => underwaterPlayerMove.IsActionLocked == false);

        IsWaitingForPlayerAtCenter = false;

        onWaitCompleted?.Invoke();
    }

    #endregion
}
