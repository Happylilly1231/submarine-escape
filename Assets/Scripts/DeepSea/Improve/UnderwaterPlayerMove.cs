using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class UnderwaterPlayerMove : PlayerMoveBase
{
    [Header("참조")]
    [SerializeField] private Transform modelTransform; // 실제 3D 모델의 트랜스폼
    [SerializeField] private UnderwaterCameraController underwaterCameraController;
    [SerializeField] private DeepSeaAreaController deepSeaAreaController;

    [Header("회전")]
    [SerializeField] private float turnSpeed = 10f; // 초당 좌우 회전 속도(도)
    [SerializeField] private float maxYawOffset = 60f; // 기준 방향에서 좌우 최대 회전 각도

    [Header("오디오")]
    [SerializeField] private AudioSource suitMotorAudioSource;
    [SerializeField] private AudioClip suitMotorSound;

    [Header("산소")]
    [SerializeField] private float fastMovingOxygenCost = 6f; // 빠른 이동 시 산소 소모량

    [Header("상승 이펙트 파티클")]
    [SerializeField] private ParticleSystem upEffectParticle;
    [SerializeField] private float baseAscentSpeed = 2f; // 속도 비율 1.0 기준값
    [SerializeField] private float baseFallVelocity = -10f; // 기준 상승 속도일 때의 파티클 속도(-10)
    private ParticleSystem[] _effectParticles = null;

    // 참조
    private UnderwaterInput _underwaterInput;
    private UnderwaterPlayerStat _underwaterPlayerStat;
    private Rigidbody _rb;

    // 기본 이동
    private float _moveAscentSpeed = 2f;
    public float MoveAscentSpeed => _moveAscentSpeed;
    public Vector3 BasePosition { get; private set; }

    // 회전
    private float _currentYaw;
    private float _baseYaw; // 기준 Y축 각도
    private float _yawOffset; // 기준 각도 대비 현재 좌우 회전 오프셋 (-30 ~ +30)

    // 좌우 회피
    public bool IsDodging { get; private set; } = false;
    private float _dodgeDistance = 5f;

    // 위로 대시
    public bool IsUpwardDashing { get; private set; } = false;
    private float _dashDistance = 5f;

    // 넉백
    public bool IsKnockedBack { get; private set; } // 넉백 중 여부
    private Sequence _actionSequence; // 회피, 대시, 넉백 시퀀스

    // 애니메이션
    private readonly int _swimSpeedHash = Animator.StringToHash("SwimSpeed");

    public bool IsActionLocked => IsDodging || IsUpwardDashing || IsKnockedBack; // 플레이어 액션 락된 상태 변수

    /// <summary>
    /// 게임 표기용 현재 수심 (1/2배 적용된 Y좌표 - 수심 350 ~ 0m(수면))
    /// 외부 UI나 다른 스크립트에서 playerMove.DisplayDepth 로 접근
    /// </summary>
    public float DisplayDepth
    {
        get
        {
            // 700 - (현재 y - (-50))
            float rawDepthY = deepSeaAreaController.MaxDepthY - (transform.position.y - deepSeaAreaController.BottomY);

            // 수심 계산: 반으로 나누기
            float calculatedDepth = Mathf.Max(0f, rawDepthY) * 0.5f;

            return calculatedDepth;
        }
    }

    #region 생명주기

    private void Awake()
    {
        _underwaterInput = GetComponent<UnderwaterInput>();
        _underwaterPlayerStat = GetComponent<UnderwaterPlayerStat>();
        _rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        if (GameManager.instance.IsAbilityActive)
            _moveAscentSpeed = 4f;

        InitEffectParticles();

        enabled = false; // 임시
    }

    private void OnEnable()
    {
        BasePosition = _rb.position;
        ResetYawReference(_rb.rotation.eulerAngles.y);

        UnsubscriveInputEvents();
        SubscriveInputEvents();
    }

    private void OnDisable()
    {
        UnsubscriveInputEvents();

        StopUpEffectParticle(); // 위로 상승 파티클 정지
    }

    private void Update()
    {
        if (GameManager.instance.IsPausing) return;

        // 상승 파티클 갱신
        UpdateUpEffectParticle();

        if (!CanMove) return;

        // 스탯 업데이트
        if (!GameManager.instance.IsAbilityActive) // 능력이 없는 일반 게임일 때
        {
            if (!_underwaterPlayerStat.IsSurvivalUpdateStopped) // 체온, 산소 업데이트 중단 상태가 아닐 때만
            {
                _underwaterPlayerStat.ConsumeBaseOxgen(); // 기본적으로 초당 산소 소모
                _underwaterPlayerStat.UpdateTemperature(); // 체온 저하
            }
        }
        else // 능력 사용 게임일 때
        {
            if (!_underwaterPlayerStat.IsSurvivalUpdateStopped) // 생존 스탯 업데이트 중단 상태가 아닐 때만
            {
                // 정신력 업데이트
                PlayerManager.Instance.playerStat.UpdateSanityInDeapSea(_underwaterPlayerStat.SurvivalTime);
            }
        }

        if (!_underwaterInput.IsStopping && !suitMotorAudioSource.isPlaying)
        {
            suitMotorAudioSource.Play();
        }
        else if (_underwaterInput.IsStopping && suitMotorAudioSource.isPlaying)
        {
            suitMotorAudioSource.Stop();
        }

        // 생존 경고 상태 전달
        DeepSeaUIManager.Instance.UpdateSurvivalWarning(_underwaterPlayerStat.IsOxygenLow, _underwaterPlayerStat.IsTemperatureLow);

        // 수영 애니메이션 속도 결정
        float speedMultiplier = 1f;
        if (IsDodging || IsUpwardDashing)
            speedMultiplier = 2f;
        else if (_underwaterInput.IsStopping)
            speedMultiplier = 0.3f;
        animator.SetFloat(_swimSpeedHash, speedMultiplier);
    }

    private void FixedUpdate()
    {
        if (GameManager.instance.IsPausing || !CanMove) return;

        // // 마우스 X 입력 기반 좌우 회전 적용 (뒤 보기 중에는 시선 유지)
        // if (!IsKnockedBack && !underwaterCameraController.IsLookingBack)
        // {
        //     float sensitivity = GameManager.instance.MouseSensitivity;
        //     float lookX = _underwaterInput.LookInput.x;
        //     _currentYaw += lookX * sensitivity * turnSpeed * Time.fixedDeltaTime;
        //     _rb.MoveRotation(Quaternion.Euler(0f, _currentYaw, 0f));
        // }
        // 마우스 X 입력 기반 좌우 회전 적용 (기준 각도 기준 -30도 ~ +30도 제한)
        if (!IsKnockedBack && (underwaterCameraController == null || !underwaterCameraController.IsLookingBack))
        {
            float sensitivity = GameManager.instance != null ? GameManager.instance.MouseSensitivity : 1f;
            float lookX = _underwaterInput != null ? _underwaterInput.LookInput.x : 0f;

            _yawOffset += lookX * sensitivity * turnSpeed * Time.fixedDeltaTime;
            _yawOffset = Mathf.Clamp(_yawOffset, -maxYawOffset, maxYawOffset);

            float targetYaw = _baseYaw + _yawOffset;
            _rb.MoveRotation(Quaternion.Euler(0f, targetYaw, 0f));
        }

        if (IsActionLocked) return;

        float verticalDir = _underwaterInput.IsStopping ? 0f : 1f;
        Vector3 verticalMovement = Vector3.up * verticalDir * _moveAscentSpeed * Time.fixedDeltaTime; // 수직 이동

        BasePosition += verticalMovement;

        // 움직임 적용
        _rb.MovePosition(_rb.position + verticalMovement);
    }

    #endregion

    #region 기본 함수들

    public override void SetMoveable(bool isMoveable)
    {
        base.SetMoveable(isMoveable);

        if (isMoveable)
        {
            BasePosition = _rb.position;
            ResetYawReference(_rb.rotation.eulerAngles.y);

            UnsubscriveInputEvents();
            SubscriveInputEvents();
        }
        else
        {
            // 진행 중인 대시/회피/넉백 트윈 즉시 중단 및 상태 초기화
            _actionSequence?.Kill();
            _actionSequence = null;
            IsDodging = false;
            IsUpwardDashing = false;
            IsKnockedBack = false;
            _rb.position = BasePosition;
            // BasePosition = _rb.position;

            if (suitMotorAudioSource.isPlaying) suitMotorAudioSource.Stop();

            UnsubscriveInputEvents();

            StopUpEffectParticle(); // 위로 상승 파티클 정지

            if (animator != null)
                animator.SetFloat(_swimSpeedHash, 0.3f);
        }
    }

    public void SubscriveInputEvents()
    {
        if (_underwaterInput == null)
        {
            Debug.Log("입력 컴포넌트 참조 필요");
            return;
        }

        _underwaterInput.horizontalDodgeEvent += OnHorizontalDodge;
        _underwaterInput.upwardDashEvent += OnUpwardDash;
        // _underwaterInput.glanceBackEvent += OnGlanceBack;
        // _underwaterInput.glanceBackCancelEvent += FinishGlanceBack;
    }

    public void UnsubscriveInputEvents()
    {
        if (_underwaterInput == null)
        {
            Debug.Log("입력 컴포넌트 참조 필요");
            return;
        }

        _underwaterInput.horizontalDodgeEvent -= OnHorizontalDodge;
        _underwaterInput.upwardDashEvent -= OnUpwardDash;
        // _underwaterInput.glanceBackEvent -= OnGlanceBack;
        // _underwaterInput.glanceBackCancelEvent -= FinishGlanceBack;
    }

    private void ResetYawReference(float yaw)
    {
        _baseYaw = yaw;
        _yawOffset = 0f;
    }

    /// <summary>
    /// 현재 바라보는 기준의 수평 오른쪽 벡터 반환
    /// </summary>
    private Vector3 GetViewHorizontalRight()
    {
        // Transform refTransform = underwaterCameraController != null
        //     ? underwaterCameraController.transform
        //     : transform;

        // Vector3 right = Vector3.ProjectOnPlane(refTransform.right, Vector3.up);
        // if (right.sqrMagnitude < 0.0001f)
        //     right = Vector3.ProjectOnPlane(transform.right, Vector3.up);

        // return right.normalized;

        if (underwaterCameraController != null && underwaterCameraController.IsLookingBack)
        {
            Vector3 backViewRight = Vector3.ProjectOnPlane(-transform.right, Vector3.up);
            if (backViewRight.sqrMagnitude > 0.0001f)
                return backViewRight.normalized;
        }

        Transform refTransform = underwaterCameraController != null
            ? underwaterCameraController.transform
            : transform;

        Vector3 right = Vector3.ProjectOnPlane(refTransform.right, Vector3.up);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.ProjectOnPlane(transform.right, Vector3.up);

        return right.normalized;
    }

    public Vector3 GetViewHorizontalForward()
    {
        Transform camTransform = Camera.main != null
            ? Camera.main.transform
            : (underwaterCameraController != null ? underwaterCameraController.transform : transform);

        Vector3 forward = Vector3.ProjectOnPlane(camTransform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);

        return forward.normalized;
    }

    #endregion

    #region 좌우 회피

    /// <summary>
    /// 좌우로 회피
    /// </summary>
    /// <param name="dir">-1: 좌 / 1: 우</param>
    private void OnHorizontalDodge(float dir)
    {
        if (IsActionLocked) return;

        if (!GameManager.instance.IsAbilityActive)
        {
            if (_underwaterPlayerStat.CurrentOxygen < fastMovingOxygenCost)
            {
                Debug.Log("회피에 필요한 산소가 부족합니다! 회피 실패!");
                return;
            }

            _underwaterPlayerStat.ConsumeOxygen(fastMovingOxygenCost); // 산소 소모
        }

        IsDodging = true;
        Debug.Log(dir + " 방향 회피");
        BasePosition = _rb.position;

        Vector3 dodgeRight = GetViewHorizontalRight();
        Vector3 dodgeTargetPos = BasePosition + dodgeRight * dir * _dodgeDistance;

        // underwaterCameraController.PlayActionLook(0f, -dir * 35f, 0.5f, 0.15f, 0.25f); // 반대 방향 바라보기

        _actionSequence?.Kill();
        _actionSequence = DOTween.Sequence().SetLink(gameObject);
        _actionSequence.Append(_rb.DOMove(dodgeTargetPos, 0.5f).SetEase(Ease.OutCubic));
        _actionSequence.AppendInterval(0.15f);
        _actionSequence.Append(_rb.DOMove(BasePosition, 0.25f).SetEase(Ease.InOutQuad));
        _actionSequence.OnComplete(() =>
        {
            IsDodging = false;
            BasePosition = _rb.position;
        });
    }

    #endregion

    #region 위로 대시

    /// <summary>
    /// 위로 대시
    /// </summary>
    private void OnUpwardDash()
    {
        if (IsActionLocked) return;

        if (!GameManager.instance.IsAbilityActive)
        {
            if (_underwaterPlayerStat.CurrentOxygen < fastMovingOxygenCost)
            {
                Debug.Log("대시에 필요한 산소가 부족합니다! 대시 실패!");
                return;
            }
            _underwaterPlayerStat.ConsumeOxygen(fastMovingOxygenCost); // 산소 소모
        }

        IsUpwardDashing = true;
        Debug.Log("위로 대시");

        underwaterCameraController.PlayActionLook(45f, 0f, 0.5f, 0.15f, 0.25f); // 반대 방향 바라보기

        _actionSequence?.Kill();
        _actionSequence = DOTween.Sequence().SetLink(gameObject);
        _actionSequence.Append(_rb.DOMove(Vector3.up * _dashDistance, 0.5f).SetRelative().SetEase(Ease.OutCubic));
        _actionSequence.AppendInterval(0.15f);
        _actionSequence.Append(_rb.DOMove(Vector3.down * (_dashDistance / 2), 0.25f).SetRelative().SetEase(Ease.InOutQuad));
        _actionSequence.OnComplete(() =>
        {
            IsUpwardDashing = false;
            BasePosition = _rb.position;
        });
    }

    #endregion

    #region 넉백

    /// <summary>
    /// 넉백 (회피/대시 중이었다면 강제 캔슬 후 실행)
    /// </summary>
    /// <param name="distance">밀려날 거리</param>
    /// <param name="duration">넉백 지속 시간</param>
    public void ApplyKnockback(bool isBehindAttack = false, float distance = 20f, float knockbackDuration = 0.25f, float holdDuration = 0.1f, float returnDuration = 0.3f)
    {
        // 진행 중이던 액션 시퀀스 종료
        _actionSequence?.Kill();

        // 플래그 초기화
        IsDodging = false;
        IsUpwardDashing = false;
        IsKnockedBack = true;

        // 회피/대시로 돌아가 있던 카메라 시선이 있다면 정면으로 복구
        underwaterCameraController.SetInputEnabled(true);

        // Vector3 viewForward = GetViewHorizontalForward();
        Vector3 viewForward = Camera.main.transform.forward;

        // 현재 시선(160도 회전 + 오프셋 반영된 카메라) 기준 뒤쪽으로 넉백
        // (앞 공격일 때 반대로 튕겨야 한다면 isBehindAttack ? -viewForward : viewForward 로 변경)
        Vector3 knockbackDir = -viewForward;

        // // 플레이어 기준 뒤쪽 방향 계산
        // Vector3 knockbackDir = isBehindAttack ? transform.forward : -transform.forward; // 뒤 공격일 때 -> 앞으로 넉백
        // knockbackDir.y = 0f;
        // knockbackDir.Normalize();

        // 목표 위치 계산
        Vector3 targetPos = _rb.position + knockbackDir * distance;

        // 넉백 시퀀스 실행
        _actionSequence = DOTween.Sequence().SetLink(gameObject);
        _actionSequence.Append(_rb.DOMove(targetPos, knockbackDuration).SetEase(Ease.OutCubic));
        _actionSequence.AppendInterval(holdDuration);
        _actionSequence.Append(_rb.DOMove(BasePosition, returnDuration).SetEase(Ease.InOutQuad));
        _actionSequence.OnComplete(() =>
        {
            IsKnockedBack = false;
            BasePosition = _rb.position;
        });
    }

    #endregion

    #region 외부 호출용

    public void SetMoveAscentSpeed(float speed)
    {
        _moveAscentSpeed = speed;
    }

    #endregion

    #region 상승 파티클

    private void InitEffectParticles()
    {
        // 부모 + 자식 ParticleSystem 전부 수집 (비활성 오브젝트 포함)
        _effectParticles = upEffectParticle.GetComponentsInChildren<ParticleSystem>(true);

        for (int i = 0; i < _effectParticles.Length; i++)
        {
            var vel = _effectParticles[i].velocityOverLifetime;
            vel.enabled = true;
            vel.y = baseFallVelocity; // z축에 -10을 넣었다면 vel.z = baseFallVelocity;
        }
    }

    private void UpdateUpEffectParticle()
    {
        // 정지 중이거나 이동 불가/일시정지면 부모·자식 모두 정지
        if (!CanMove || GameManager.instance.IsPausing || _underwaterInput.IsStopping || IsDodging || IsKnockedBack)
        {
            StopUpEffectParticle();
            return;
        }

        float currentSpeed = IsUpwardDashing
            ? _dashDistance / 0.5f
            : _moveAscentSpeed;

        float ratio = Mathf.Max(0.2f, currentSpeed / Mathf.Max(0.01f, baseAscentSpeed));
        float targetVelY = baseFallVelocity * ratio;

        for (int i = 0; i < _effectParticles.Length; i++)
        {
            var ps = _effectParticles[i];
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = targetVelY; // z축 사용 시 vel.z = targetVelY;

            if (!ps.isPlaying)
                ps.Play(false);
        }
    }

    private void StopUpEffectParticle()
    {
        if (_effectParticles == null) return;

        for (int i = 0; i < _effectParticles.Length; i++)
        {
            if (_effectParticles[i] != null && _effectParticles[i].isPlaying)
                _effectParticles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        return;
    }

    #endregion
}
