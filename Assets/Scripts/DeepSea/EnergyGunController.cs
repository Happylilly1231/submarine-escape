using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 삼키기 공격 시 약점 포인트 원
/// </summary>
[System.Serializable]
public class SwallowWeakPoint
{
    public Transform point;
    public RectTransform circleUI;
    public Image circleUIImage;
    public bool isDestroyed; // 약점 파괴되었는지 여부
}

/// <summary>
/// 에너지 건 컨트롤러 - 에너지 건 충전, 조준, 발사, UI 관리 담당
/// </summary>
public class EnergyGunController : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private UnderwaterInput underwaterInput;
    [SerializeField] private UnderwaterPlayerMove underwaterPlayerMove;
    [SerializeField] private UnderwaterCameraController underwaterCameraController;
    [SerializeField] private UnderwaterPlayerStat underwaterPlayerStat;
    [SerializeField] private ItemEquipController itemEquipController;
    [SerializeField] private DeepSeaMonsterController deepSeaMonsterController;

    [Header("조준 UI")]
    [SerializeField] private GameObject aimUI; // 조준 UI
    [SerializeField] private RectTransform targetCircleUI; // 괴물 적중 범위 원
    private Image _targetCircleUIImage; // 괴물 적중 범위 원 이미지
    [SerializeField] private RectTransform crosshairUI; // 조준점 UI
    private Image _crosshairUIImage; // 조준점 UI 이미지
    [SerializeField] private RectTransform muzzleUIPoint; // 총구 위치
    [SerializeField] private RectTransform aimLineRect; // 총구와 조준점을 잇는 선 RectTransform
    [SerializeField] private Image chargeFireGuageImage; // 현재 충전 중인 발사 게이지 이미지

    [Header("발사 연출")]
    [SerializeField] private ParticleSystem gunFireExlposionParticle; // 총 발사로 일어나는 폭발 파티클
    [SerializeField] private AudioSource gunFireExlposionAudio;
    [SerializeField] private AudioClip explosionSound;

    [Header("괴물 삼키기 시 입 약화")]
    [SerializeField] private List<Transform> candidatePoints = new List<Transform>();
    [SerializeField] private SwallowWeakPoint[] swallowWeakPoints = new SwallowWeakPoint[2];
    private bool _isSwallowMode = false;
    private SwallowWeakPoint _currentAimingSwallowWeakPoint = null; // 현재 조준 중인 삼키기 약점

    // 참조
    private Camera _mainCam;

    // 에너지 (충전 게이지)
    private float _currentGauge = 0f; // 현재 충전 게이지 (칸)
    private float _fullChargeTime = 30f;
    private int _maxCellCount = 10;
    private Image[] _gaugeCellImgs = null;
    private Sequence _checkGaugeSequence = null;
    private bool _isEquipingGun = false;

    // 발사 게이지
    private float _currentFireGauge = 0f; // 현재 발사 게이지
    private float _hitRadius = 100f; // UI 상에서 적중으로 판정할 반지름
    private float _chargeFireGaugeDuration = 1.5f; // 발사 게이지 완충 시간
    private float _decaySpeed = 1.5f; // 벗어났을 때 게이지 감소 속도
    // 원 UI 기본 색상(빨강)과 완충 색상(초록)
    private Color _normalCircleColor = new Color(1f, 0f, 0f, 40f / 255f);
    private Color _readyCircleColor = new Color(0f, 1f, 0f, 40f / 255f);

    // 조준
    private bool isTargetVisible = false;
    private float _detectDistance = 50f; // UI가 활성화될 최대 거리
    private float _normalFov = 60f;
    private float _aimFov = 50f;
    private float _duration = 0.25f;
    private Tween _fovTween = null;

    public bool IsFullCharged => _currentGauge >= _maxCellCount; // 현재 게이지 완충 여부
    private bool CanFire => _currentFireGauge >= 1f; // 현재 발사 가능 여부 (발사 게이지 완충 여부)
    private GameObject HeldGunObj => itemEquipController.HeldItemObject; // 현재 들고 있는 총 오브젝트
    private Item HeldGunItemData => itemEquipController.HeldItemData; // 현재 들고 있는 총 아이템 데이터

    public bool IsAming { get; private set; } = false; // 현재 조준 중 여부
    public bool IsMouseOpen { get; set; } = false; // 현재 괴물이 입 벌리고 있는지 여부 (현재 사용 안 함)

    #region 생명주기

    private void OnEnable()
    {
        underwaterInput.holdGunEvent += OnHoldGun;
        underwaterInput.fireEvent += OnFire;
    }

    private void OnDisable()
    {
        underwaterInput.holdGunEvent -= OnHoldGun;
        underwaterInput.holdGunCancelEvent -= ExitAimMode;
        underwaterPlayerStat.OnPlayerDamaged -= ExitAimMode;
        underwaterInput.fireEvent -= OnFire;

        _fovTween?.Kill();
    }

    private void Start()
    {
        if (_mainCam == null) _mainCam = Camera.main;

        aimUI.gameObject.SetActive(false);
        chargeFireGuageImage.fillAmount = 0f;

        _targetCircleUIImage = targetCircleUI.GetComponent<Image>();
        foreach (var wp in swallowWeakPoints)
        {
            if (wp.circleUIImage == null) wp.circleUIImage = wp.circleUI.GetComponent<Image>();
        }
        _crosshairUIImage = crosshairUI.GetComponent<Image>();

        enabled = false;
    }

    // private void Update()
    // {
    //     if (GameManager.instance.IsPausing) return; // 정지 중에 실행 X

    //     // 현재 게이지가 충전 완료되지 않은 상태면 -> 충전 (30초에 10칸)
    //     if (_currentGauge < _maxCellCount)
    //     {
    //         float chargePerSec = _maxCellCount / _fullChargeTime;
    //         _currentGauge = Mathf.Min(_currentGauge + chargePerSec * Time.deltaTime, _maxCellCount);
    //     }

    //     // 현재 총 아이템 들고 있는지 여부에 따른 로직
    //     if (_isEquipingGun) // 들고 있을 때
    //     {
    //         if (DeepSeaInventoryManager.Instance.CurrentSlotIndex == 0) // 들고 있을 때는 계속 -> 게이지 UI 갱신
    //         {
    //             UpdateGaugeUI(); // 게이지 UI 갱신
    //         }
    //         else // 내려놓았으면 -> 게이지 이미지 등 초기화 (들고 있던 아이템이 파괴되었으므로)
    //         {
    //             _isEquipingGun = false;
    //             _gaugeCellImgs = null;

    //             // 게이지 확인 코루틴이 실행 중이었다면 -> 즉시 종료
    //             if (_checkGaugeSequence != null)
    //             {
    //                 _checkGaugeSequence.Kill();
    //                 _checkGaugeSequence = null;
    //             }
    //         }
    //     }
    //     else // 들고 있지 않다가
    //     {
    //         if (DeepSeaInventoryManager.Instance.CurrentSlotIndex == 0) // 들었으면 -> 들고 있음으로 설정. 게이지 이미지 배열 갖고 오기
    //         {
    //             _isEquipingGun = true;
    //             Transform parentImage = HeldGunObj.GetComponentInChildren<Canvas>().transform.GetChild(0);
    //             _gaugeCellImgs = parentImage.GetComponentsInChildren<Image>(true)
    //                                         .Skip(1) // 자기 자신 제외
    //                                         .ToArray();

    //             // 게이지 색 갱신
    //             UpdateGaugeColor(); // 일반: 하늘색 / 삼키기 공격: 빨간색
    //         }
    //     }

    //     // 조준 중일 때만 -> 조준 UI 업데이트 및 발사 가능 여부 판단
    //     if (IsAming)
    //     {
    //         // 현재 조준 가능한 상태가 아니면 -> 조준 즉시 종료
    //         if (!CheckCanAim())
    //         {
    //             ExitAimMode();
    //             return;
    //         }

    //         // 조준점 위치 갱신 및 조준선 잇기
    //         UpdateCrosshairPosition();
    //         UpdateAimLine();

    //         // 최종 패턴의 삼키기 상태인지 아닌지에 따라 약점 개수 달라짐
    //         if (_isSwallowMode) // 최종 패턴 삼키기 상태 -> 약점 2개 동시 갱신 & 플레이어가 조준하고 있는 약점 발사 게이지 충전
    //         {
    //             // 괴물이 입을 벌렸을 때
    //             if (IsMouseOpen)
    //                 UpdateSwallowMode(); // 약점 2개 동시 갱신 & 해당 약점 충전
    //         }
    //         else // 최종 패턴 전 / 최종 패턴에서의 일반 공격 -> 단일 타겟 원 갱신 & 발사 게이지 충전
    //         {
    //             HandleFireGaugeCharging(); // 단일 타겟 충전
    //         }
    //     }
    // }

    private void Update()
    {
        if (GameManager.instance.IsPausing) return;

        // 1. 에너지 게이지 충전
        if (_currentGauge < _maxCellCount)
        {
            float chargePerSec = _maxCellCount / _fullChargeTime;
            _currentGauge = Mathf.Min(_currentGauge + chargePerSec * Time.deltaTime, _maxCellCount);
        }

        // 2. 총 장착 상태 및 게이지 UI 갱신
        if (_isEquipingGun)
        {
            if (DeepSeaInventoryManager.Instance.CurrentSlotIndex == 0)
            {
                UpdateGaugeUI();
            }
            else
            {
                _isEquipingGun = false;
                _gaugeCellImgs = null;

                if (_checkGaugeSequence != null)
                {
                    _checkGaugeSequence.Kill();
                    _checkGaugeSequence = null;
                }
            }
        }
        else
        {
            if (DeepSeaInventoryManager.Instance.CurrentSlotIndex == 0)
            {
                _isEquipingGun = true;
                Transform parentImage = HeldGunObj.GetComponentInChildren<Canvas>().transform.GetChild(0);
                _gaugeCellImgs = parentImage.GetComponentsInChildren<Image>(true)
                                            .Skip(1)
                                            .ToArray();

                UpdateGaugeColor();
            }
        }

        // 3. 조준 가능 여부 체크
        if (IsAming && !CheckCanAim())
        {
            ExitAimMode();
        }
    }

    private void LateUpdate()
    {
        if (GameManager.instance.IsPausing || !IsAming) return;

        UpdateCrosshairPosition();

        if (_isSwallowMode)
        {
            if (IsMouseOpen)
                UpdateSwallowMode();
        }
        else
        {
            isTargetVisible = UpdateTargetCircleActiveAndPos(deepSeaMonsterController.transform, targetCircleUI);
            HandleFireGaugeCharging();
        }

        UpdateAimLine();
    }

    #endregion

    #region 조준

    /// <summary>
    /// 조준 가능 여부 반환
    /// </summary>
    /// <returns></returns>
    private bool CheckCanAim()
    {
        // 기습 공격에서 조준 불가
        // 플레이어가 대시/회피/넉백 중이면 불가
        // 플레이어가 끌어내려지고 있는 상태면 불가
        return !(deepSeaMonsterController.currentPattern is AmbushAttack || underwaterPlayerMove.IsActionLocked || deepSeaMonsterController.IsGrabbing);
    }

    /// <summary>
    /// 조준 모드 활성화
    /// </summary>
    private void EnterAimMode()
    {
        if (!CheckCanAim())
            return;

        Debug.Log("조준 모드 활성화");

        if (_checkGaugeSequence != null)
        {
            _checkGaugeSequence.Kill();
            _checkGaugeSequence = null;
        }

        IsAming = true;
        FocusManager.Instance.PushFocusState(GameFocusState.DeepSeaControlAim);
        // PlayerManager.Instance.SetPlayerCanMoveAndCameraEnable(false); // 플레이어 이동/회전 불가능
        // GameManager.instance.SetCursorVisible(true); // 커서 보이게
        // PlayerManager.Instance.playerInput.actions["ToggleMenu"].Disable(); // ESC 키 비활성화 (다른 포커스로 넘어가지 않게)

        Time.timeScale = 0.3f; // 슬로우 시작
        Time.fixedDeltaTime = 0.02f * Time.timeScale; // 물리 주기도 슬로우 적용 
        SetAimZoom(true);

        underwaterInput.holdGunCancelEvent += ExitAimMode;
        underwaterPlayerStat.OnPlayerDamaged += ExitAimMode;
        GameManager.instance.OnBeforePause += ExitAimMode;

        aimUI.SetActive(true);

        HeldGunObj.transform.localPosition = new Vector3(0f, -0.6f, 0.4f);
        HeldGunObj.transform.localRotation = Quaternion.Euler(HeldGunItemData.GripRotationOffset);
    }

    /// <summary>
    /// 조준 모드 비활성화
    /// </summary>
    public void ExitAimMode()
    {
        if (!IsAming || FocusManager.Instance.CurrentFocusState != GameFocusState.DeepSeaControlAim) return;

        Debug.Log("조준 모드 비활성화");

        IsAming = false;

        FocusManager.Instance.PopFocusState();
        // PlayerManager.Instance.SetPlayerCanMoveAndCameraEnable(true); // 플레이어 가능
        // GameManager.instance.SetCursorVisible(false); // 커서 안 보이게
        // PlayerManager.Instance.playerInput.actions["ToggleMenu"].Enable(); // ESC 키 활성화

        Time.timeScale = 1f; // 슬로우 끝
        Time.fixedDeltaTime = 0.02f;
        SetAimZoom(false);

        underwaterInput.holdGunCancelEvent -= ExitAimMode;
        underwaterPlayerStat.OnPlayerDamaged -= ExitAimMode;
        GameManager.instance.OnBeforePause -= ExitAimMode;

        aimUI.SetActive(false);

        HeldGunObj.transform.localPosition = HeldGunItemData.GripPositionOffset;
        HeldGunObj.transform.localRotation = Quaternion.Euler(HeldGunItemData.GripRotationOffset);
    }

    // public void ForceExitAimMode()
    // {
    //     if (!IsAming) return;

    //     Debug.Log("조준 모드 강제 비활성화");

    //     IsAming = false;

    //     Time.timeScale = 1f; // 슬로우 끝
    //     SetAimZoom(false);

    //     underwaterInput.holdGunCancelEvent -= ExitAimMode;
    //     underwaterPlayerStat.OnPlayerDamaged -= ExitAimMode;
    //     GameManager.instance.OnBeforePause -= ExitAimMode;

    //     aimUI.SetActive(false);

    //     HeldGunObj.transform.localPosition = HeldGunItemData.GripPositionOffset;
    //     HeldGunObj.transform.localRotation = Quaternion.Euler(HeldGunItemData.GripRotationOffset);
    // }

    public void SetAimZoom(bool isAiming)
    {
        float targetFov = isAiming ? _aimFov : _normalFov;
        _fovTween?.Kill(); // 중복 실행 방지
        _fovTween = _mainCam.DOFieldOfView(targetFov, _duration).SetEase(Ease.OutQuad); // 지정된 시간(duration) 동안 부드럽게 FOV 변경
    }


    /// <summary>
    /// 조준점 위치 갱신 - 조준점 UI가 마우스 커서 따라가도록 위치 갱신
    /// </summary>
    private void UpdateCrosshairPosition()
    {
        crosshairUI.position = Mouse.current.position.ReadValue();
    }

    /// <summary>
    /// 조준 선 갱신 - 총구에서 조준점 UI까지 선 잇기
    /// </summary>
    private void UpdateAimLine()
    {
        Vector2 startPos = muzzleUIPoint.position;
        Vector2 endPos = crosshairUI.position;
        Vector2 direction = endPos - startPos;

        // 시작점을 총구 UI 위치에 고정
        aimLineRect.position = startPos;

        // 두 점 사이의 거리만큼 가로 길이(Width) 조절 (해상도 스케일 보정 포함)
        float distance = direction.magnitude;
        float scaleFactor = aimLineRect.lossyScale.x > 0 ? aimLineRect.lossyScale.x : 1f;
        aimLineRect.sizeDelta = new Vector2(distance / scaleFactor, aimLineRect.sizeDelta.y);

        // 조준점 방향으로 각도 회전
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        aimLineRect.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    #endregion

    #region 타겟 원

    /// <summary>
    /// 해당 타겟 원 갱신 - 타겟 원 활성화 및 위치 갱신
    /// </summary>
    /// <param name="targetTransform">타겟 트랜스폼(괴물 / 약점)</param>
    /// <param name="targetCircleUI">타겟 원 RectTransform</param>
    /// <returns>현재 타겟 원 활성화 여부</returns>
    private bool UpdateTargetCircleActiveAndPos(Transform targetTransform, RectTransform targetCircleUI)
    {
        // 현재 카메라와 타겟 사이의 거리 계산
        float dist = Vector3.Distance(_mainCam.transform.position, targetTransform.position);

        // 현재 타겟의 카메라 화면 상 위치 screenPos 계산
        Vector3 screenPos = _mainCam.WorldToScreenPoint(targetTransform.position);

        // 타겟 보여야하는지 여부 계산
        bool visible = dist <= _detectDistance && // 감지 거리 내에 타겟이 있고
                       screenPos.z > 0f && // 카메라 앞에 타겟이 있고 (타겟이 뒤에 있는데 표시되면 안되므로)
                       screenPos.x >= 0f && screenPos.x <= Screen.width && // x좌표가 화면 내에 있고
                       screenPos.y >= 0f && screenPos.y <= Screen.height; // y좌표도 화면 내에 있음

        // 타겟 보여야하는지 여부에 따라 타겟 원 보이기 여부 설정
        targetCircleUI.gameObject.SetActive(visible);

        // 타겟 보이는 상태면 -> 타겟 원 z 0으로 설정
        if (visible)
        {
            // 타겟 보이는 상태면
            // 원의 z좌표를 0으로 만들어서 화면에 똑바로 보이도록 함
            screenPos.z = 0f;
            targetCircleUI.position = screenPos;
        }

        // 현재 타겟 원 활성화 여부 반환
        return visible;
    }

    // /// <summary>
    // /// 타겟 원 보이기 여부 설정 (현재 활성화 상태와 다른 상태로 변경하려할 때만 활성화/비활성화)
    // /// </summary>
    // /// <param name="active"></param>
    // public void SetTargetUIActive(bool active)
    // {
    //     isTargetVisible = active;
    //     if (targetCircleUI.gameObject.activeSelf != active)
    //     {
    //         targetCircleUI.gameObject.SetActive(active);
    //     }
    // }

    /// <summary>
    /// 타겟 원 색 갱신 - 게이지 완충: 초록색 / 미완: 빨간색
    /// </summary>
    private void UpdateTargetCircleColor()
    {
        Color targetColor = _currentFireGauge >= 1f ? _readyCircleColor : _normalCircleColor;

        if (_isSwallowMode)
        {
            if (swallowWeakPoints == null) return;

            foreach (var wp in swallowWeakPoints)
            {
                if (wp == null || wp.circleUIImage == null) continue;

                // 현재 조준 중인 약점만 초록색으로 변경
                Color wpColor = (_currentFireGauge >= 1f && wp == _currentAimingSwallowWeakPoint) ? _readyCircleColor : _normalCircleColor;
                // Color wpColor = targetColor;

                wp.circleUIImage.color = wpColor;
            }
        }
        else
        {
            _targetCircleUIImage.color = targetColor;
        }
        Color crosshairColor = targetColor;
        crosshairColor.a = 1f;
        _crosshairUIImage.color = crosshairColor;
    }

    #endregion

    #region 에너지 (게이지)

    /// <summary>
    /// 게이지 UI 갱신
    /// </summary>
    private void UpdateGaugeUI()
    {
        if (_gaugeCellImgs == null)
        {
            Debug.Log("칸 이미지 배열을 찾을 수 없음");
            return;
        }

        int filledCount = Mathf.FloorToInt(_currentGauge);
        for (int i = 0; i < _gaugeCellImgs.Length; i++)
        {
            _gaugeCellImgs[i].enabled = i < filledCount;
        }
    }

    /// <summary>
    /// 현재 게이지 확인
    /// </summary>
    public void CheckCurrentGauge()
    {
        if (_checkGaugeSequence != null) return; // 중복 실행 금지

        _checkGaugeSequence = DOTween.Sequence();
        Debug.Log("HeldGunObj: " + HeldGunObj + " / " + DeepSeaInventoryManager.Instance.CurrentSlotIndex);
        _checkGaugeSequence.Append(HeldGunObj.transform.DOLocalMove(new Vector3(0.5f, -0.35f, 0.5f), 0.3f));
        _checkGaugeSequence.Join(HeldGunObj.transform.DOLocalRotate(new Vector3(0f, 120f, 10f), 0.3f));
        _checkGaugeSequence.AppendInterval(2f);
        _checkGaugeSequence.Append(HeldGunObj.transform.DOLocalRotate(HeldGunItemData.GripRotationOffset, 0.3f));
        _checkGaugeSequence.Join(HeldGunObj.transform.DOLocalMove(HeldGunItemData.GripPositionOffset, 0.3f));
        _checkGaugeSequence.OnComplete(() =>
        {
            DeepSeaInventoryManager.Instance.UnselectSlot(); // 슬롯 선택 해제 (UnequipItem)
            _checkGaugeSequence = null;
        });
    }

    /// <summary>
    /// 게이지 색 갱신 - 일반: 하늘색 / 삼키기 공격: 빨간색
    /// </summary>
    private void UpdateGaugeColor()
    {
        // 최종 패턴 삼키기 상태일 때 -> 게이지 빨강으로 변경
        if (_isSwallowMode)
        {
            Color color = Color.red;
            color.a = 220f / 255f;
            for (int i = 0; i < _gaugeCellImgs.Length; i++)
            {
                _gaugeCellImgs[i].color = color;
            }
        }
        else // 아닐 때 -> 게이지 원래 색으로 변경
        {
            Color color = Color.white;
            color.a = 220f / 255f;
            for (int i = 0; i < _gaugeCellImgs.Length; i++)
            {
                _gaugeCellImgs[i].color = color;
            }
        }
    }

    #endregion

    #region 발사 가능 판단

    /// <summary>
    /// 발사 게이지 충전/감소 관리 - 조준점이 타겟 원 안에 있으면 충전 / 아니면 감소
    /// </summary>
    private void HandleFireGaugeCharging()
    {
        // 현재 타겟 조준 중인지 여부 초기화
        bool isAimingTarget = false;

        bool isTargetVisible = UpdateTargetCircleActiveAndPos(deepSeaMonsterController.transform, targetCircleUI); // 단일 타겟 원 갱신

        // 타겟이 보이고 있으면 -> 조준점 UI가 타겟 원 안에 있는지 검사해서 타겟 조준 중 여부 갱신
        if (isTargetVisible)
        {
            // 조준점 UI가 타겟 원 안에 있으면 -> 타겟 조준 중으로 설정
            float uiDistance = Vector2.Distance(crosshairUI.position, targetCircleUI.position);
            isAimingTarget = uiDistance <= _hitRadius;
        }

        // 발사 게이지 증감
        // 조준 중일 때 느려지는 timeScale에 영향 받지 않도록 unscaledDeltaTime 사용
        float dt = Time.unscaledDeltaTime;
        if (isAimingTarget) // 타겟 조준 중 -> 발사 게이지 증가
        {
            _currentFireGauge += (1f / _chargeFireGaugeDuration) * dt;
        }
        else // 조준 x -> 발사 게이지 감소
        {
            _currentFireGauge -= _decaySpeed * dt;
        }

        // 발사 게이지 범위에 맞게 보정 (0~1)
        _currentFireGauge = Mathf.Clamp01(_currentFireGauge);

        // 발사 게이지 UI 갱신
        chargeFireGuageImage.fillAmount = _currentFireGauge;

        // 현재 타겟 원 색 갱신
        UpdateTargetCircleColor();
    }

    #endregion

    #region 우클릭 -> 게이지 확인 / 조준

    /// <summary>
    /// 우클릭
    /// </summary>
    private void OnHoldGun()
    {
        DeepSeaInventoryManager.Instance.SelectSlot(0); // 1번째 아이템인 에너지 건 슬롯 선택 (EquipItem)

        if (IsFullCharged)
        {
            EnterAimMode(); // 조준 모드 활성화
        }
        else
        {
            CheckCurrentGauge(); // 게이지 확인
        }
    }

    #endregion

    #region 좌클릭 -> 발사

    /// <summary>
    /// 좌클릭 -> 발사
    /// </summary>
    private void OnFire()
    {
        if (!CanFire) return; // 발사 가능한 상태 아니면 -> 발사 불가
        if (_isSwallowMode && !IsMouseOpen) return; // 괴물이 삼키기 상태에서 입을 벌리고 있지 않으면 -> 무효

        Debug.Log("발사!");

        // 현재 충전된 발사 게이지 0으로 초기화
        _currentFireGauge = 0f;
        if (chargeFireGuageImage != null)
            chargeFireGuageImage.fillAmount = 0f;

        // 타겟 원 색 갱신    
        UpdateTargetCircleColor();

        // 삼키기 공격일 때
        if (_isSwallowMode)
        {
            // 현재 조준 중이던 약점 1개 파괴 처리
            if (_currentAimingSwallowWeakPoint != null && !_currentAimingSwallowWeakPoint.isDestroyed)
            {
                // 약점 파괴
                _currentAimingSwallowWeakPoint.isDestroyed = true;
                _currentAimingSwallowWeakPoint.circleUI.gameObject.SetActive(false); // 원 비활성화

                // 폭발 파티클 맞은 위치에서 재생 & 폭발 소리 재생
                gunFireExlposionParticle.transform.position = _currentAimingSwallowWeakPoint.point.position;
                gunFireExlposionParticle.Play();
                gunFireExlposionAudio.PlayOneShot(explosionSound);
            }

            // 현재 조준 중인 약점 없음으로 초기화
            _currentAimingSwallowWeakPoint = null;

            // 아직 파괴되지 않은 남은 약점이 있다면 -> 삼키기 상태 유지 (남은 1개 바로 이어서 공략)
            bool hasRemaining = swallowWeakPoints.Any(wp => wp != null && !wp.isDestroyed && wp.point != null);
            if (hasRemaining)
            {
                deepSeaMonsterController.OnSwallowWeakPointHit(); // 괴물이 약점에 맞았을 때 넉백
                return; // 종료
            }

            // 넉백 중이었으면 -> 넉백 시퀀스 종료
            deepSeaMonsterController.knockbackSequence?.Kill();
            deepSeaMonsterController.knockbackSequence = null;

            // 2개 모두 파괴 완료 -> 삼키기 모드 종료 후 일반 약화/종료 처리로 진행
            EndSwallowMode();
        }
        else
        {
            // 일반 패턴: 괴물 위치에서 폭발 파티클 & 소리 재생
            gunFireExlposionParticle.transform.position = deepSeaMonsterController.transform.position;
            gunFireExlposionParticle.Play();
            gunFireExlposionAudio.PlayOneShot(explosionSound);

            // 괴물이 모두 약화된 상태가 아니라면 -> 괴물 약화
            if (!deepSeaMonsterController.IsWeakenFully)
                deepSeaMonsterController.Weaken(); // 괴물 약화
        }

        // 일반 발사 또는 삼키기 약점 2개 모두 격파 시 공통 종료 처리
        _currentGauge = 0f; // 발사 게이지 0으로 초기화
        UpdateGaugeUI(); // 게이지 UI 갱신

        // 조준 종료
        ExitAimMode();
    }

    #endregion

    #region 삼키기 모드

    /// <summary>
    /// 삼키기 모드 시작 - 최종 패턴 삼키기 공격 시작 시 호출
    /// </summary>
    public void BeginSwallowMode()
    {
        _isSwallowMode = true;
        _currentAimingSwallowWeakPoint = null;
        _currentFireGauge = 0f;
        if (chargeFireGuageImage != null) chargeFireGuageImage.fillAmount = 0f;

        // 삼키기 상태일 때 범위 원 불투명도 높이기
        _normalCircleColor.a = 70f / 255f;
        _readyCircleColor.a = 70f / 255f;
        UpdateTargetCircleColor();

        _currentGauge = 0f;
        _fullChargeTime = 1f;
        _chargeFireGaugeDuration = 0.5f;

        UpdateGaugeColor();

        List<Transform> picked = candidatePoints
            .Where(p => p != null)
            .OrderBy(_ => Random.value)
            .Take(2)
            .ToList();

        for (int i = 0; i < swallowWeakPoints.Length; i++)
        {
            swallowWeakPoints[i].point = i < picked.Count ? picked[i] : null;
            swallowWeakPoints[i].isDestroyed = swallowWeakPoints[i].point == null;
            if (swallowWeakPoints[i].circleUI != null)
                swallowWeakPoints[i].circleUI.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 삼키기 상태 종료
    /// </summary>
    public void EndSwallowMode()
    {
        _isSwallowMode = false;
        _currentAimingSwallowWeakPoint = null;
        _currentFireGauge = 0f;
        if (chargeFireGuageImage != null) chargeFireGuageImage.fillAmount = 0f;
        IsMouseOpen = false;

        // 삼키기 상태 끝났을 때 범위 원 불투명도 낮추기
        _normalCircleColor.a = 40f / 255f;
        _readyCircleColor.a = 40f / 255f;
        UpdateTargetCircleColor();

        _fullChargeTime = 30f;
        _chargeFireGaugeDuration = 1.5f;

        UpdateGaugeColor();

        foreach (var wp in swallowWeakPoints)
        {
            wp.isDestroyed = true;
            if (wp.circleUI != null)
                wp.circleUI.gameObject.SetActive(false);
        }

        if (IsAming)
            ExitAimMode(); // 조준 모드 비활성화

        // 괴물이 카메라 화면 바라보도록 회전
        Vector3 dirToPlayer = Camera.main.transform.position - deepSeaMonsterController.transform.position;
        if (dirToPlayer.sqrMagnitude > 0.001f)
        {
            Quaternion lookRot = Quaternion.LookRotation(dirToPlayer);
            deepSeaMonsterController.transform.rotation = lookRot;
            deepSeaMonsterController.Rb.rotation = lookRot;
        }
        deepSeaMonsterController.IsRetreatingByPlayerAttack = true;
        deepSeaMonsterController.currentPattern.OnAttackMiss();
    }

    /// <summary>
    /// 삼키기 모드일 때 갱신 - 삼키기 모드일 때 살아있는 약점들 UI 위치 갱신 & 발사 게이지 충전/감소
    /// </summary>
    private void UpdateSwallowMode()
    {
        SwallowWeakPoint aimingTarget = null;

        foreach (var wp in swallowWeakPoints)
        {
            // 해당 약점 포인트가 파괴되었다면
            if (wp.isDestroyed)
            {
                wp.circleUI.gameObject.SetActive(false);
                continue;
            }

            bool wpVisible = UpdateTargetCircleActiveAndPos(wp.point, wp.circleUI);

            // 약점 보이지 않는 상태면 -> 여기서 다른 약점 갱신으로 넘어감
            if (!wpVisible) continue;

            // 만약 조준점이 약점 원 안에 있다면 -> 해당 약점을 조준 중인 약점으로 설정
            if (Vector2.Distance(crosshairUI.position, wp.circleUI.position) <= _hitRadius)
                aimingTarget = wp;
        }

        // 조준 중일 때 느려지는 timeScale에 영향 받지 않도록 unscaledDeltaTime 사용
        float dt = Time.unscaledDeltaTime;

        // 현재 조준 중인 타겟이 있을 경우 -> 발사 게이지 충전
        if (aimingTarget != null)
        {
            // 현재 조준 중인 약점과 다른 타겟을 조준하고 있는 경우
            if (_currentAimingSwallowWeakPoint != aimingTarget)
            {
                // 현재 조준 중인 약점을 해당 타겟으로 갱신
                _currentAimingSwallowWeakPoint = aimingTarget;

                // 발사 게이지는 다시 0부터 시작
                _currentFireGauge = 0f;
            }
            // 발사 게이지 충전
            _currentFireGauge += (1f / _chargeFireGaugeDuration) * dt;
        }
        else // 없을 경우 -> 발사 게이지 감소
        {
            _currentFireGauge -= _decaySpeed * dt;
        }

        // 발사 게이지 범위에 맞게 보정 (0~1)
        _currentFireGauge = Mathf.Clamp01(_currentFireGauge);

        // 발사 게이지 UI fillAmount 갱신
        if (chargeFireGuageImage != null)
            chargeFireGuageImage.fillAmount = _currentFireGauge;

        // 현재 타겟 원 색 갱신
        UpdateTargetCircleColor();
    }

    #endregion
}
