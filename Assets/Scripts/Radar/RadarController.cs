using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;

public class RadarController : PuzzleController
{
    public RadarTarget deepSeaMonster = new RadarTarget(TargetType.DeepSeaMonster); // 심해 괴물 (데이터)
    public RadarTarget submarine2 = new RadarTarget(TargetType.Submarine2); // 다른 잠수함 (데이터)

    [SerializeField] private TorpedoTube loadAvailableTorpedoTube; // 탑재 가능한 어뢰 발사관
    [SerializeField] private TelegraphKey telegraphKey; // 신호기(통신)

    [Header("Sound")]
    [SerializeField] private AudioClip deepSeaMonsterCloseSound;
    [SerializeField] private AudioClip deepSeaImpactSound; // 충격(흔들림) 소리
    [SerializeField] private AudioClip radarOpenSound;
    [SerializeField] private AudioClip radarCloseSound;
    [SerializeField] private AudioClip modeChangeFailSound;
    [SerializeField] private AudioClip modeChangeSuccessSound;
    [SerializeField] private AudioClip submarineLeaveSound;
    [SerializeField] private AudioSource monsterAudioSource;
    public AudioSource MonsterAudioSource => monsterAudioSource;
    public AudioSource RadarControlPanelAudioSource { get; set; }

    protected override bool IsHoverRequired => false;
    protected override bool IsMouseRequiredAtFirst => false;

    // 수치
    public float RadarRadius { get; set; } = 0.225f; // 레이더 화면 너비 절반
    public float MaxPlanarDistance { get; private set; } = 100f; // 원점으로부터의 2차원 상 최대 거리
    public float MaxHeight { get; private set; } = 50f;  // 최대 높이(Z 최대 표현값)

    // 기본
    public bool IsUpdateStart { get; set; } = false;
    private bool _isTurnOn = false; // 켜졌는지 여부 (처음 딱 한 번 켜면, 이후 계속 켜져있도록 할 것임)

    // 수동 전환
    private bool _isManualModeActive = false; // 수동 모드 활성화 여부
    private bool _canType = true; // 코드 입력 가능 여부
    private const string CORRECT_CODE = "XJHU"; // 정답 코드
    private string _currentInput = ""; // 현재 입력
    public const int MAX_LENGTH = 4; // 입력 제한 길이

    // 선택
    public Vector2 CurrentSelectUIPos { get; set; } // 현재 선택 위치
    public bool IsPlanarPosSelected { get; private set; } = false;
    public bool IsHeightSelected { get; private set; } = false;
    private bool _isSelectingHeight = false;
    private float _currentHeightLeverAngle = -45f;
    private float _currentSelectHeight = 0f;

    // 괴물
    public int CurrentMonsterPeriodIndex { get; set; } = 0; // 심해 괴물 주기 인덱스(몇번째 출현인가)
    public float MonsterStartAngle { get; set; } = 50f; // 시작 각도(심해 괴물의 시작 위치 변경 시 사용)
    private float _monsterTimer = 0f; // 심해 괴물의 타이머(다시 나타날 때 0으로 초기화)
    public int LastShakeMinute { get; set; } = -1; // 마지막으로 카메라가 흔들린 분(시간)
    private float _monsterCloseTime = 300f; // 심해 괴물 가까워져서 소리 나기 시작하는 시간: 5분
    public float CurrentMonsterAppearTime { get; set; } = 0f; // 현재 심해 괴물 등장 시간

    // 발사
    public bool IsFiring { get; set; } = false;
    public int CurrentTorpedoIndex { get; set; } = 0; // 현재 어뢰 인덱스
    public TorpedoState CurrentTorpedoState { get; private set; } // 현재 어뢰 상태

    // 위험 거리 경보
    private float _dangerDistance = 50f; // 위험 거리
    private float _maxSpeedMultiplier = 2f; // 통신 시 괴물이 빨라질 최대 배속
    private float _accelerationSpeed = 1f; // 속도가 변하는 부드러운 정도 (Lerp용)
    private float _currentSpeedMultiplier = 1f; // 현재 괴물의 속도 배율
    private float _bonusMonsterTime = 0f; // 통신으로 인해 추가된 패널티 시간 누적치
    private bool _isDangerAlertActive = false; // 경보 상태 플래그

    // 레이더 저장 데이터
    public float MonsterReappearTime { get; private set; } = -1f; // 심해 괴물 재등장 예정 시간
    public bool IsMonsterRetreating => MonsterReappearTime >= 0f; // 심해 괴물 후퇴 여부
    public bool IsHQSubmarineHit { get; private set; } // 본부 잠수함 어뢰 명중 여부

    // 레이더 타겟 페이드 연출
    private Coroutine _monsterFadeCoroutine;
    private Coroutine _hqFadeCoroutine;

    private RadarDisplay _radarDisplay;
    private RadarLauncher _radarLauncher;

    private void Awake()
    {
        _radarDisplay = GetComponent<RadarDisplay>();
        _radarLauncher = GetComponent<RadarLauncher>();

        deepSeaMonster.SetRadarController(this);
        submarine2.SetRadarController(this);

        _radarDisplay.SetCodeInputText(_currentInput);
    }

    public override void Start()
    {
        base.Start();

        SetCurrentTorpedoState(TorpedoState.Normal);

        // 선택 여부 초기화
        SelectPlanarPos(false);
        SelectHeight(true); // 높이는 선택됨으로 설정

        GameTime.Instance.ReserveEvent(3600f, LeaveSubmarineOnTimeout, false);
    }

    private void OnEnable()
    {
        TorpedoLoadPanel.OnLoaded += SetCurrentTorpedoState;
        loadAvailableTorpedoTube.OnDoorOpenStateChanged += SetTorpedoStateByDoor;
    }

    private void Update()
    {
        // 정지 중이거나 아직 업데이트 시작 안됐을 때(전력 복구 X) -> 아무것도 안 함
        if (GameManager.instance.IsPausing)
            return;

        // 심해 괴물 후퇴 중 재등장 시간 확인
        if (IsMonsterRetreating)
        {
            UpdateMonsterReappearTime();
        }

        if (!IsUpdateStart)
            return;

        // 심해 괴물 타이머 계산 (보여지는 중 아닐 때는 사라졌을 때이므로 계산 X) & 위치 갱신
        if (deepSeaMonster.IsCurrentActive)
        {
            // 가속분만큼 패널티 시간 누적
            if (_currentSpeedMultiplier > 1f)
            {
                _bonusMonsterTime += Time.deltaTime * (_currentSpeedMultiplier - 1f);
            }

            // 가속도가 반영된 타이머 계산 및 괴물 위치 업데이트
            _monsterTimer = GameTime.Instance.TimeSinceStart - CurrentMonsterAppearTime + _bonusMonsterTime;
            deepSeaMonster.UpdatePosition(_monsterTimer);
            deepSeaMonster.UpdatePosUI();

            // 심해 괴물과 현 잠수함 사이 2차원 거리(화면 기준) 계산
            float currentDistance = Vector2.Distance(deepSeaMonster.CurrentPos, Vector2.zero);

            // 괴물이 위험 거리 내에 있는지 판정
            bool isDanger = currentDistance <= _dangerDistance;

            // 위험 
            if (isDanger && telegraphKey.IsCommunicating)
            {
                // 가까이 있고 통신 중이면 최대 속도로 부드럽게 가속
                _currentSpeedMultiplier = Mathf.MoveTowards(_currentSpeedMultiplier, _maxSpeedMultiplier, _accelerationSpeed * Time.deltaTime);
            }
            else if (_currentSpeedMultiplier > 1f)
            {
                // 멀어지거나 통신이 끝나면 원래 속도(1배속)로 부드럽게 감소
                _currentSpeedMultiplier = Mathf.MoveTowards(_currentSpeedMultiplier, 1f, _accelerationSpeed * Time.deltaTime);
            }

            // 위험 -> 빨간색 배경 / 아니면 기본 초록색 배경
            if (isDanger)
            {
                if (!_isDangerAlertActive)
                {
                    _isDangerAlertActive = true;
                    _radarDisplay.SetDangerUI(true);
                    // 깜빡거림 추가 예정
                    Debug.Log($"<color=red>[경보]</color> 괴물 접근 감지! 현재 거리: {currentDistance}m (경보 발령)");
                }
            }
            else
            {
                if (_isDangerAlertActive)
                {
                    _isDangerAlertActive = false;
                    _radarDisplay.SetDangerUI(false);
                    Debug.Log($"<color=green>[안정]</color> 괴물이 멀어졌습니다. 현재 거리: {currentDistance}m (경보 해제)");
                }
            }


            // 심해 괴물이 잠수함에 다가오기까지 5분 남으면
            if (_monsterTimer >= deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex] - _monsterCloseTime)
            {
                // 현재 심해 괴물이 잠수함에 도착하는 시간이 되면(첫 주기 10분, 그 후 17분) -> 심해 괴물 잠수함에 도착, 게임 종료
                if (_monsterTimer >= deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex])
                {
                    Debug.Log("폭발!!! " + _monsterTimer);
                    AudioManager.Instance.PlayDeepSeaMonsterExplosionSound(); // 폭발 소리
                    GameManager.instance.GameOver(EEndingType.SubmarineExplode);
                    return;
                }

                // 가까워지는 소리 재생
                float v = Mathf.InverseLerp(deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex] - _monsterCloseTime, deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex], _monsterTimer); // 시간에 따라 점점 커짐(최대 소리 - 도달하는 시간대)
                monsterAudioSource.volume = v; // 0~1
                AudioManager.Instance.PlaySoundSafe(monsterAudioSource, deepSeaMonsterCloseSound);

                // 1분 간격으로 카메라 흔들림
                int currentMinute = Mathf.FloorToInt(_monsterTimer / 60f); // 현재 몬스터 시간 분 단위로 변환
                if (currentMinute > LastShakeMinute) // 1분 간격마다만 실행됨
                {
                    LastShakeMinute = currentMinute; // 마지막으로 흔들린 분(시간)을 현재 분(시간)으로 갱신
                    AudioManager.Instance.PlayGlobalOneShot(deepSeaImpactSound); // 충격(흔들림) 소리 재생 (볼륨 달라지지 않음)
                    if (DOTween.IsTweening(Camera.main.transform))
                    {
                        FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence); // 게임 시간 정지 포커스 상태로 변경
                        // SubmarineInGameManager.instance.SetFocus(true); // 포커스 <- 카메라 흔들림을 위해서
                        Camera.main.transform.DOShakeRotation(2f, 0.2f, 10, 90f) // 카메라 흔들림
                            .OnComplete(() => // 끝나면
                            {
                                FocusManager.Instance.PopFocusState(); // 이전 포커스 복구
                                // SubmarineInGameManager.instance.SetFocus(false); // 포커스 해제
                            });
                    }
                }
            }
        }

        // 다른 잠수함 위치 갱신
        if (submarine2.IsCurrentActive && !IsHQSubmarineHit)
        {
            submarine2.UpdatePosition(GameTime.Instance.TimeSinceStart);
            submarine2.UpdatePosUI();
        }
    }

    private void LateUpdate()
    {
        // 심해 괴물 활성화 중 -> 심해 괴물 좌표 텍스트가 구역 바깥으로 나가서 가려지지 않도록 보정
        if (deepSeaMonster.IsCurrentActive)
            deepSeaMonster.ClampPosTextsInside();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        TorpedoLoadPanel.OnLoaded -= SetCurrentTorpedoState;
        loadAvailableTorpedoTube.OnDoorOpenStateChanged -= SetTorpedoStateByDoor;
    }

    #region PuzzleController
    public override void StartPuzzle()
    {
        base.StartPuzzle();

        // 인게임 UI 비활성화
        SubmarineInGameManager.instance.SetActiveInGameUI(false);

        // 수동 전환이 아직 되지 않았을 때 -> 키 입력 이벤트 구독(수동 전환 코드 입력 위해서)
        if (!_isManualModeActive)
        {
            Keyboard.current.onTextInput += OnTextInput;
        }
        else
        {
            Click.performed += OnClickPerformed;
            Click.started += OnClickStarted;
            Click.canceled += OnClickCanceled;
            Point.performed += OnPoint;

            // 잠금 UI 제거
            _radarDisplay.SetLockedUIActive(false);

            // 마우스 조작 활성화
            SetMouseRequired(true);
        }

        // 화면 꺼져있으면 -> 켜기
        if (!_isTurnOn)
            SetTurnOnScreen(true);

        // 인벤토리 숨기기
        inventoryManager.CloseInventory();
        itemEquipController.UnequipItem(); // 아이템 장착 해제

        // 선택 여부 초기화
        SelectPlanarPos(false);
        SelectHeight(true); // 높이는 선택됨으로 설정
    }

    public override void ExitPuzzle()
    {
        base.ExitPuzzle();

        // 인게임 UI 활성화
        SubmarineInGameManager.instance.SetActiveInGameUI(true);

        // 화면 끄지 않음

        // 선택 여부 초기화
        SelectPlanarPos(false);
        SelectHeight(true); // 높이는 선택됨으로 설정

        // 인벤토리 다시 보이게 하기
        inventoryManager.OpenInventory();

        // 발사 애니메이션 재생 중지
        _radarLauncher.StopFireAnimationLoop();
    }

    protected override void UnsubscribeEvents()
    {
        base.UnsubscribeEvents();

        // 수동 전환이 아직 되지 않았을 때 -> 키 입력 이벤트 구독 해제
        if (!_isManualModeActive)
        {
            Keyboard.current.onTextInput -= OnTextInput;
            _currentInput = "";
            _radarDisplay.SetCodeInputText(_currentInput);
        }
        else
        {
            Click.performed -= OnClickPerformed;
            Click.started -= OnClickStarted;
            Click.canceled -= OnClickCanceled;
            Point.performed -= OnPoint;
        }
    }
    #endregion

    #region 입력 이벤트 함수
    private void OnClickPerformed(InputAction.CallbackContext context)
    {
        // 발사 버튼을 누른 경우
        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.gameObject == _radarDisplay.fireButton)
            {
                // 발사 가능 -> 발사
                if (CheckFireAvailable())
                {
                    _radarLauncher.RealFire();
                }
            }
        }
    }

    private void OnClickStarted(InputAction.CallbackContext context)
    {
        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.collider.gameObject == _radarDisplay.heightLever)
            {
                _isSelectingHeight = true;
                _radarLauncher.StopFireAnimationLoop(); // 레버 움직이기 시작하면 발사 애니메이션은 재생 중지
            }
        }
    }

    private void OnClickCanceled(InputAction.CallbackContext context)
    {
        if (_isSelectingHeight)
        {
            _isSelectingHeight = false;
            if (CheckFireAvailable())
            {
                _radarLauncher.PlayFireAnimationLoop(); // 레버 움직이는 게 끝나면 발사 애니메이션 재생
            }
        }
    }

    public override void OnPoint(InputAction.CallbackContext context)
    {
        base.OnPoint(context);

        // 높이 설정 중
        if (_isSelectingHeight)
        {
            // Delta 값을 읽어서 각도 계산
            Vector2 delta = Mouse.current.delta.ReadValue();

            // 0 ~ -90도 제한 로직
            _currentHeightLeverAngle -= delta.y * 0.2f;
            _currentHeightLeverAngle = Mathf.Clamp(_currentHeightLeverAngle, -90f, 0f);

            // 현재 각도(_currentAngle)를 0 ~ 1 사이의 비율(t)로 변환
            float t = Mathf.InverseLerp(0f, -90f, _currentHeightLeverAngle);

            _currentSelectHeight = Mathf.RoundToInt(Mathf.Lerp(-50f, 50f, t)); // 실제 높이로 변환(정수로 반올림)
            float targetY = Mathf.Lerp(0.55f, -0.55f, t); // 비율(t)을 UI 이동 범위(0.55 ~ -0.55)로 변환

            // 높이 UI 갱신(레버, 눈금)
            _radarDisplay.UpdateHeightUI(_currentHeightLeverAngle, targetY);

            SelectHeight(true);
        }
    }
    #endregion

    #region 화면 켜기/끄기
    public void SetTurnOnScreen(bool isTurnOn, bool playSound = true)
    {
        _isTurnOn = isTurnOn;

        // 레이더 UI 활성화 여부 설정
        _radarDisplay.SetRadarUIActive(isTurnOn);

        if (isTurnOn)
        {
            if (!_isManualModeActive)
                _radarDisplay.SetLockedUIActive(true);

            // 레이더 켜지는 소리 재생
            if (playSound)
                RadarControlPanelAudioSource.PlayOneShot(radarOpenSound);
        }
        else
        {
            _radarDisplay.SetLockedUIActive(false);

            // 레이더 꺼지는 소리 재생
            if (playSound)
                RadarControlPanelAudioSource.PlayOneShot(radarCloseSound);
        }
    }
    #endregion

    #region 수동 모드 전환
    /// <summary>
    /// 텍스트 입력될 때 실행되는 함수
    /// </summary>
    /// <param name="c">입력된 문자</param>
    private void OnTextInput(char c)
    {
        // 입력 불가 시 or 게임 정지 중 -> 아무것도 안 하고 종료
        if (!_canType || GameManager.instance.IsPausing) return;

        // 엔터 -> 제출
        if (c == '\n' || c == '\r')
        {
            StartCoroutine(SubmitCoroutine()); // 제출
            return;
        }

        // 백스페이스 -> 지우기
        if (c == '\b')
        {
            if (_currentInput.Length > 0)
                _currentInput = _currentInput[..^1];

            _radarDisplay.SetCodeInputText(_currentInput);

            return;
        }

        // 현재 길이가 4글자 이상이면 -> 더 이상 입력 불가
        if (_currentInput.Length >= MAX_LENGTH)
            return;

        // 알파벳 아닌 경우 -> 입력 불가
        if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z'))
        {
            return;
        }

        // 대문자로 변경 후 현재 입력 텍스트에 추가
        _currentInput += char.ToUpper(c);

        // 로그 텍스트 변경
        _radarDisplay.SetCodeInputText(_currentInput);
    }

    /// <summary>
    /// 제출 코루틴(성공 / 실패)
    /// </summary>
    /// <returns></returns>
    IEnumerator SubmitCoroutine()
    {
        SetInputLock(true);

        if (_currentInput == CORRECT_CODE) // 정답 코드
        {
            // 수동 모드로 전환
            _isManualModeActive = true;

            // 입력 이벤트 구독
            Click.performed += OnClickPerformed;
            Click.started += OnClickStarted;
            Click.canceled += OnClickCanceled;
            Point.performed += OnPoint;

            _radarDisplay.UpdateUIAfterSubmit(true);

            // 키 입력 불가
            _canType = false;
            Keyboard.current.onTextInput -= OnTextInput; // 입력 이벤트 구독 해제

            AudioManager.Instance.PlayGlobalOneShot(modeChangeSuccessSound);

            // 1.5초 대기
            yield return new WaitForSeconds(1.5f);

            // 잠금 UI 제거
            _radarDisplay.SetLockedUIActive(false);

            // 텍스트 초기화
            _currentInput = "";
            _radarDisplay.SetCodeInputText(_currentInput);

            SetMouseRequired(true);
        }
        else // 실패
        {
            // 실패 메시지 띄우기
            _radarDisplay.UpdateUIAfterSubmit(false);

            AudioManager.Instance.PlayGlobalOneShot(modeChangeFailSound);

            // 1.5초 대기(대기하는 동안 입력 불가)
            _canType = false;
            yield return new WaitForSeconds(1.5f);
            _canType = true;

            // 텍스트 초기화
            _currentInput = "";
            _radarDisplay.SetCodeInputText(_currentInput);
            _radarDisplay.ResetHeaderText();
        }

        SetInputLock(false);
    }
    #endregion

    #region 선택
    /// <summary>
    /// 평면 상 위치(좌표) 선택
    /// </summary>
    /// <param name="isSelect">선택 여부</param>
    public void SelectPlanarPos(bool isSelect)
    {
        IsPlanarPosSelected = isSelect;
        _radarDisplay.UpdateFireButtonActive(); // 발사 버튼 활성화 여부 갱신

        if (CheckFireAvailable())
        {
            _radarLauncher.PlayFireAnimationLoop();
        }
    }

    /// <summary>
    /// 높이 선택
    /// </summary>
    /// <param name="isSelect">선택 여부</param>
    public void SelectHeight(bool isSelect)
    {
        IsHeightSelected = isSelect;
        _radarDisplay.UpdateFireButtonActive(); // 발사 버튼 활성화 여부 갱신
    }
    #endregion

    #region 발사
    /// <summary>
    /// 발사 가능 여부 검사
    /// </summary>
    /// <returns>발사 가능 여부</returns>
    public bool CheckFireAvailable()
    {
        if (!IsPlanarPosSelected || !IsHeightSelected || CurrentTorpedoIndex >= 3 || IsFiring || SubmarineInGameManager.instance.IsAlerting || CurrentTorpedoState != TorpedoState.Normal)
            return false;
        else
            return true;
    }

    /// <summary>
    /// 현재 선택 위치 실제 좌표 가져오기
    /// </summary>
    /// <returns>선택 위치 실제 좌표</returns>
    public Vector3 GetCurrentRealSelectPos()
    {
        return new Vector3(
                    CurrentSelectUIPos.x / RadarRadius * MaxPlanarDistance,
                    CurrentSelectUIPos.y / RadarRadius * MaxPlanarDistance,
                    _currentSelectHeight);
    }

    /// <summary>
    /// 해당 실제 좌표를 UI 좌표로 변환
    /// </summary>
    /// <returns>실제 좌표</returns>
    public Vector3 GetUIPos(Vector2 realPos)
    {
        return new Vector2(
                    realPos.x / MaxPlanarDistance * RadarRadius,
                    realPos.y / MaxPlanarDistance * RadarRadius);
    }

    /// <summary>
    /// 현재 어뢰 상태 설정
    /// </summary>
    /// <param name="torpedoState">어뢰 상태</param>
    public void SetCurrentTorpedoState(TorpedoState torpedoState)
    {
        CurrentTorpedoState = torpedoState;
        _radarDisplay.UpdateCurrentTorpedoStateUI();
    }

    /// <summary>
    /// 문 열린 여부에 따른 현재 어뢰 상태 설정
    /// </summary>
    public void SetTorpedoStateByDoor(bool isOpen)
    {
        if (isOpen)
            SetCurrentTorpedoState(TorpedoState.Unloaded);
        else
            SetCurrentTorpedoState(TorpedoState.Normal);
    }

    // /// <summary>
    // /// 괴물 타이머 초기화
    // /// </summary>
    // public void ResetMonsterTimer()
    // {
    //     _monsterTimer = 0f;
    // }
    #endregion

    #region 심해 괴물 후퇴 및 재등장

    /// <summary>
    /// 심해 괴물 어뢰 명중 시 후퇴
    /// </summary>
    public void BeginMonsterRetreat(float waitTime, float fadeDuration)
    {
        if (IsMonsterRetreating)
            return;

        // 접근 중지
        deepSeaMonster.IsCurrentActive = false;

        // 재등장 예정 시간 설정
        MonsterReappearTime = GameTime.Instance.TimeSinceStart + waitTime;

        // 좌표 텍스트 제거
        deepSeaMonster.posText.text = "";

        // 심해 괴물 접근 소리 제거
        monsterAudioSource.Stop();
        monsterAudioSource.volume = 0f;

        // 타이머 및 가속 상태 초기화
        _monsterTimer = 0f;
        _bonusMonsterTime = 0f;
        _currentSpeedMultiplier = 1f;

        LastShakeMinute = -1;

        // 위험 경보 해제
        _isDangerAlertActive = false;
        _radarDisplay.SetDangerUI(false);

        // 기존 페이드 연출 중지
        if (_monsterFadeCoroutine != null)
        {
            StopCoroutine(_monsterFadeCoroutine);
        }

        // 심해 괴물 후퇴 연출
        _monsterFadeCoroutine = StartCoroutine(
            _radarDisplay.FadeInOut(false, deepSeaMonster, fadeDuration)
        );

        Debug.Log(
            $"[RadarController] 심해 괴물 후퇴\n" +
            $"현재 시간: {GameTime.Instance.TimeSinceStart}\n" +
            $"재등장 예정 시간: {MonsterReappearTime}"
        );
    }

    /// <summary>
    /// 심해 괴물 재등장까지 남은 시간 갱신
    /// </summary>
    private void UpdateMonsterReappearTime()
    {
        float remainingTime = MonsterReappearTime - GameTime.Instance.TimeSinceStart;

        if (remainingTime <= 0f)
        {
            ReappearMonster();
            return;
        }
    }

    /// <summary>
    /// 심해 괴물 재등장
    /// </summary>
    private void ReappearMonster()
    {
        if (!IsMonsterRetreating)
            return;

        // 새로운 접근 시작 시간
        CurrentMonsterAppearTime = MonsterReappearTime;

        // 후퇴 상태 해제
        MonsterReappearTime = -1f;

        // 다음 접근 주기 설정
        CurrentMonsterPeriodIndex = Mathf.Min(
            CurrentMonsterPeriodIndex + 1,
            deepSeaMonster.MonsterPeriods.Length - 1
        );

        deepSeaMonster.CurrentMonsterPeriod =
            deepSeaMonster.MonsterPeriods[
                CurrentMonsterPeriodIndex
            ] / 0.7712f;

        // 기존 등장 각도 변경 방식 유지
        MonsterStartAngle += 90f;

        // 접근 관련 상태 초기화
        _bonusMonsterTime = 0f;
        _currentSpeedMultiplier = 1f;
        LastShakeMinute = -1;

        _monsterTimer = Mathf.Max(
            0f,
            GameTime.Instance.TimeSinceStart
            - CurrentMonsterAppearTime
        );

        // 기존 페이드 연출 중지
        if (_monsterFadeCoroutine != null)
        {
            StopCoroutine(_monsterFadeCoroutine);
        }

        // 심해 괴물 활성화
        deepSeaMonster.IsCurrentActive = true;
        deepSeaMonster.IsFading = false;

        // 새로운 등장 위치 계산
        deepSeaMonster.UpdatePosition(_monsterTimer);
        deepSeaMonster.UpdatePosUI();

        // 페이드 인 연출
        _monsterFadeCoroutine = StartCoroutine(
            _radarDisplay.FadeInOut(true, deepSeaMonster, 3f)
        );

        Debug.Log(
            $"[RadarController] 심해 괴물 재등장\n" +
            $"현재 주기: {CurrentMonsterPeriodIndex}\n" +
            $"접근 시작 시간: {CurrentMonsterAppearTime}\n" +
            $"다음 접근 시간: " +
            $"{deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex]}"
        );
    }
    #endregion

    #region 본부 잠수함

    /// <summary>
    /// 적중 이외의 원인으로 본부 잠수함 떠나는 함수 (통신 or 타임아웃)
    /// </summary>
    public void LeaveSubmarine(bool isTimeOut = false)
    {
        // 이미 명중했거나 이탈한 경우
        if (IsHQSubmarineHit || telegraphKey.IsSubmarineLeft || !submarine2.IsCurrentActive)
            return;

        AudioManager.Instance.PlayGlobalOneShot(submarineLeaveSound); // 떠나는 소리 재생

        // 본부 잠수함 위치 갱신 중 아님으로 설정
        submarine2.IsCurrentActive = false;

        // 본부 잠수함 좌표 텍스트 초기화
        submarine2.posText.text = "";

        if (isTimeOut) // 1시간 타임아웃 시
            telegraphKey.OnSubmarineForcedLeaveCommFail(); // 통신 강제 실패 처리
        else // 일반적인 경우
            telegraphKey.IsSubmarineLeft = true; // 통신에서 잠수함 떠난 것으로 설정

        // 후퇴
        StartCoroutine(_radarDisplay.FadeInOut(false, submarine2, 3f)); // 본부 잠수함 페이드 아웃되면서 물러남
        Debug.Log("본부 잠수함이 떠났습니다.");
    }

    /// <summary>
    /// 1시간 타임아웃 시 본부 잠수함 떠나는 함수
    /// </summary>
    public void LeaveSubmarineOnTimeout()
    {
        LeaveSubmarine(true);
    }

    /// <summary>
    /// 어뢰로 본부 잠수함 명중
    /// </summary>
    public void HitHQSubmarine()
    {
        if (IsHQSubmarineHit || !submarine2.IsCurrentActive)
        {
            return;
        }

        // 통신도 실패 상태로 강제 전환
        telegraphKey.OnSubmarineForcedLeaveCommFail();

        IsHQSubmarineHit = true;

        submarine2.IsCurrentActive = false;
        submarine2.posText.text = "";

        if (_hqFadeCoroutine != null)
        {
            StopCoroutine(_hqFadeCoroutine);
        }

        _hqFadeCoroutine = StartCoroutine(
            _radarDisplay.FadeInOut(false, submarine2, 3f)
        );

        Debug.Log("[RadarController] 본부 잠수함 어뢰 명중");
    }

    /// <summary>
    /// 본부 잠수함 상태 복원
    /// </summary>
    public void RestoreHQSubmarineState(bool isSubmarineLeft, bool isHQSubmarineHit)
    {
        if (_hqFadeCoroutine != null)
        {
            StopCoroutine(_hqFadeCoroutine);
            _hqFadeCoroutine = null;
        }

        IsHQSubmarineHit = isHQSubmarineHit;

        // 아래 로직은 TelegraphKey에서 명중/통신완료/타임아웃 시 모두 isSubmarineLeft를 false로 바꾸고, 해당 스크립트에서 직접 복구하기 때문에 지워줌
        // bool isRemoved =
        //     isHQSubmarineHit || isSubmarineLeft || GameTime.Instance.TimeSinceStart >= 3600f;
        // telegraphKey.IsSubmarineLeft = isRemoved; // 통신 가능 여부 복원

        // 이미 명중했거나 떠난 경우
        if (isSubmarineLeft)
        {
            submarine2.RestoreTargetUI(false);

            Debug.Log(
                $"[RadarController] 본부 잠수함 제거 상태 복원\n" +
                $"어뢰 명중: {isHQSubmarineHit}\n" +
                $"본부 이탈: {isSubmarineLeft}"
            );

            return;
        }

        // 현재 인게임 시간에 맞게 위치 복원
        submarine2.UpdatePosition(GameTime.Instance.TimeSinceStart);

        submarine2.RestoreTargetUI(true);

        Debug.Log("[RadarController] 본부 잠수함 활성 상태 복원");
    }
    #endregion

    #region 세이브 시스템
    /// <summary>
    /// 심해 괴물 레이더 상태 저장
    /// </summary>
    public DeepSeaMonsterTimerData SaveMonsterTimerData()
    {
        return new DeepSeaMonsterTimerData
        {
            isUpdateStart = IsUpdateStart,

            isCurrentActive = deepSeaMonster.IsCurrentActive,

            currentMonsterPeriodIndex = CurrentMonsterPeriodIndex,

            currentMonsterAppearTime = CurrentMonsterAppearTime,

            monsterStartAngle = MonsterStartAngle,

            bonusMonsterTime = _bonusMonsterTime,

            currentSpeedMultiplier = _currentSpeedMultiplier,

            lastShakeMinute = LastShakeMinute,

            monsterReappearTime = MonsterReappearTime
        };
    }

    /// <summary>
    /// 심해 괴물 레이더 상태 복원
    /// </summary>
    public void RestoreMonsterTimerData(DeepSeaMonsterTimerData data)
    {
        if (data == null)
        {
            Debug.LogWarning("[RadarController] 심해 괴물 저장 데이터 없음");

            return;
        }

        // 기존 페이드 연출 중지
        if (_monsterFadeCoroutine != null)
        {
            StopCoroutine(_monsterFadeCoroutine);
            _monsterFadeCoroutine = null;
        }

        // 레이더 활성화 이력 복원
        IsUpdateStart = data.isUpdateStart;

        // 접근 주기 복원
        CurrentMonsterPeriodIndex = Mathf.Clamp(
            data.currentMonsterPeriodIndex,
            0,
            deepSeaMonster.MonsterPeriods.Length - 1
        );

        deepSeaMonster.CurrentMonsterPeriod =
            deepSeaMonster.MonsterPeriods[CurrentMonsterPeriodIndex] / 0.7712f;

        // 기본 타이머 상태 복원
        CurrentMonsterAppearTime = data.currentMonsterAppearTime;

        MonsterStartAngle = data.monsterStartAngle;

        LastShakeMinute = data.lastShakeMinute;

        // 통신 가속 상태 복원
        _bonusMonsterTime = Mathf.Max(0f, data.bonusMonsterTime);

        _currentSpeedMultiplier = Mathf.Clamp(
            data.currentSpeedMultiplier,
            1f,
            _maxSpeedMultiplier
        );

        // 접근 소리 및 경보 초기화
        monsterAudioSource.Stop();
        monsterAudioSource.volume = 0f;

        _isDangerAlertActive = false;

        _radarDisplay.SetDangerUI(false);

        // 재등장 예정 시간 복원
        MonsterReappearTime =
            !data.isCurrentActive && data.monsterReappearTime > 0f
            ? data.monsterReappearTime : -1f;

        // 1. 심해 괴물 후퇴 상태
        if (IsMonsterRetreating)
        {
            IsUpdateStart = true;

            _monsterTimer = 0f;

            // 괴물 UI 즉시 제거
            deepSeaMonster.RestoreTargetUI(false);

            float remainingTime = MonsterReappearTime - GameTime.Instance.TimeSinceStart;

            // 이미 재등장 시간이 지난 경우
            if (remainingTime <= 0f)
            {
                ReappearMonster();
                return;
            }

            Debug.Log(
                $"[RadarController] 후퇴 상태 복원 완료\n" +
                $"현재 시간: {GameTime.Instance.TimeSinceStart}\n" +
                $"재등장 시간: {MonsterReappearTime}\n" +
                $"남은 시간: {remainingTime}"
            );

            return;
        }

        // 2. 심해 괴물 접근 상태
        _monsterTimer = IsUpdateStart
            ? Mathf.Max(
                0f,
                GameTime.Instance.TimeSinceStart
                - CurrentMonsterAppearTime
                + _bonusMonsterTime
            ) : 0f;

        // 괴물 위치 복원
        deepSeaMonster.UpdatePosition(_monsterTimer);

        // 괴물 UI 즉시 활성화
        deepSeaMonster.RestoreTargetUI(true);

        // 위험 경보 상태 복원
        if (IsUpdateStart)
        {
            float distance = Vector2.Distance(deepSeaMonster.CurrentPos, Vector2.zero);

            _isDangerAlertActive = distance <= _dangerDistance;

            _radarDisplay.SetDangerUI(_isDangerAlertActive);
        }

        Debug.Log(
            $"[RadarController] 접근 상태 복원 완료\n" +
            $"주기: {CurrentMonsterPeriodIndex}\n" +
            $"접근 시작 시간: {CurrentMonsterAppearTime}\n" +
            $"접근 타이머: {_monsterTimer}\n" +
            $"가속 누적 시간: {_bonusMonsterTime}"
        );
    }

    /// <summary>
    /// 어뢰 발사 횟수 및 레이더 수동 모드 복원
    /// </summary>
    public void RestoreTorpedoLaunchCount(int launchCount)
    {
        CurrentTorpedoIndex = Mathf.Clamp(launchCount, 0, 3);

        IsFiring = false;

        // 기존 발사 연출 초기화
        _radarDisplay.ResetUIAfterFire();
        _radarDisplay.ResetExplosionRange();

        // 어뢰 개수 UI 복원
        _radarDisplay.RestoreTorpedoUI(CurrentTorpedoIndex);

        // 1차 발사 이후에는 비밀번호 해제 상태 복원
        RestoreManualMode(CurrentTorpedoIndex >= 1);

        Debug.Log($"[RadarController] 어뢰 발사 횟수 복원: " + $"{CurrentTorpedoIndex}");
    }

    /// <summary>
    /// 레이더 수동 모드 및 비밀번호 해제 상태 복원
    /// </summary>
    private void RestoreManualMode(bool isUnlocked)
    {
        // 수동 모드 활성화 여부
        _isManualModeActive = isUnlocked;

        // 비밀번호 입력 가능 여부
        _canType = !isUnlocked;

        // 기존 입력값 초기화
        _currentInput = "";
        _radarDisplay.SetCodeInputText(_currentInput);

        // 잠금 UI 복원
        _radarDisplay.SetLockedUIActive(_isTurnOn && !isUnlocked);

        Debug.Log($"[RadarController] 수동 모드 복원: {isUnlocked}");
    }
    #endregion
}