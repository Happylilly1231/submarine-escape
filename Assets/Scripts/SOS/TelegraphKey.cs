using System.Collections;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;

public class TelegraphKey : PuzzleController, IInteractable
{
    public enum EPuzzleState
    {
        WaitingSOS,             // SOS 입력 대기
        PlayingSIL,             // SIL 재생 (재입장 시 WaitingSOS로 복귀)
        PlayingRPT,             // RPT 재생 (재입장 시 WaitingSOS로 복귀)
        PlayingSOSIntro,        // SOS 입력 후 컷씬/안내 연출
        PlayingChallengeCode,   // 본부 랜덤 3자리 모스부호 송신
        WaitingChallengeInput,  // 플레이어 대응 3자리 입력 대기 (다시 듣기 가능)
        PlayingRetryPrompt,     // 재응답, 마지막 기회 안내
        PlayingConfirmSuccess,  // 응답 확인, 헬기 지원 안내
        PlayingNoResponseFail,  // "... ..." 실패 안내
        CompletedSuccess,       // 종료: 헬기 지원 확정
        CompletedFail           // 종료: 응답 없음/실패
    }

    #region 상수
    private const char DOT = '.';
    private const char DASH = 'ㅡ';

    private const string MORSE_SOS = "...ㅡㅡㅡ...";
    private const string MORSE_SIL = "... .. .ㅡ..";
    private const string MORSE_RPT = ".ㅡ. .ㅡㅡ. ㅡ";

    // 입력 판정
    private const float HOLD_THRESHOLD = 0.2f;      // 이 시간 이상 누르면 장음
    private const float MAX_HOLD_DURATION = 0.3f;   // 이 시간이 넘으면 강제 장음 확정
    private const float AUTO_SESSION_END_TIME = 5f;
    private const int MAX_ATTEMPTS = 2;

    // 모스 재생 타이밍
    private const float DOT_DURATION = 0.2f;
    private const float DASH_DURATION = 0.6f;
    private const float SYMBOL_GAP = 0.5f;
    private const float LETTER_GAP = 1.2f;
    private const float WORD_GAP = 2.5f;

    // 텍스트 연출
    private const float TEXT_INTERVAL = 0.1f;
    private const float NOISY_TEXT_HOLD = 1.5f;

    // 송신기 버튼/모션
    private const float BUTTON_ORIGINAL_Y = 0.09396236f;
    private const float BUTTON_PRESS_Y = 0.09f;
    private const float TRANSMITTER_WAYPOINT_Z = 0.215f;

    // 피아식별 치환표: 본부 문자 -> 플레이어 응답 문자
    // ※ 인게임 피아식별 코드표 UI/오브젝트와 반드시 일치시켜야 함.
    private const string CIPHER_LETTERS = "FTMXKARZPWENCLYIVGUBSQJDOH"; // A~Z 순서
    private const string CIPHER_DIGITS = "5698701432";                   // 0~9 순서
    #endregion

    #region 인스펙터 필드
    [SerializeField] private GameObject telegraphUI;            // 통신 UI
    [SerializeField] private GameObject morseCodeChartUI;       // 모스부호 표
    [SerializeField] private GameObject communicationTextUI;    // 하단 통신 텍스트 UI
    [SerializeField] private Item morseCodeChartItem;           // 모스부호 표 아이템
    [SerializeField] private Renderer communicationLightRenderer; // 통신 신호등
    [SerializeField] private TextMeshProUGUI contextText;       // 통신 내용 텍스트
    [SerializeField] private RadarController radarController;   // 레이더 컨트롤러
    [SerializeField] private Transform communicationText;       // (미사용: 인스펙터 연결 유지용)

    [Header("송신기 모션")]
    [SerializeField] private Transform transmitterTransform;
    [SerializeField] private Transform transmitterOriginalTransform;
    [SerializeField] private Transform transmitterPickUpTransform;
    [SerializeField] private Transform transmitterButtonTransform;
    [SerializeField] private TwoBoneIKConstraint rightHandIK;   // (미사용: 인스펙터 연결 유지용)

    [Header("Audio")]
    [SerializeField] private AudioSource morseAudioSource;
    [SerializeField] private AudioSource noiseAudioSource;

    [SerializeField] private Renderer bodyRenderer;
    #endregion

    // 퍼즐 컨트롤러 필수 변수
    protected override bool IsHoverRequired => false;
    protected override bool IsMouseRequiredAtFirst => true;

    // 통신 신호등
    private Material _lightMaterial;
    private static readonly Color ShortPressColor = new Color(191f / 255f, 40f / 255f, 0f) * 4f; // 주황
    private static readonly Color LongPressColor = new Color(191f / 255f, 0f, 0f) * 4f;          // 빨강
    private static readonly Color ReplayColor = Color.green * 4f;

    // 소리
    private float _maxAudioVolume;
    private const float FADE_OUT_DURATION = 0.05f;

    // 상태 / 입력
    private EPuzzleState _currentState = EPuzzleState.WaitingSOS;
    private readonly StringBuilder _currentWord = new StringBuilder();
    private float _clickStartedTime;
    private bool _isHoldForceOver;
    private bool _isResponding;
    private bool _isPlayingReplay; // 녹음 재생 중 여부

    // 코루틴 핸들
    private Coroutine _activeSequenceCoroutine;
    private Coroutine _holdCheckCoroutine;
    private Coroutine _autoSessionEndCheckCoroutine;
    private Coroutine _audioFadeCoroutine;

    // 연출
    private Sequence _transmitterSequence;
    private Sequence _buttonSequence;

    // 피아식별 퍼즐 데이터
    private int _remainingAttempts = MAX_ATTEMPTS;
    private string _challengePlainCode = string.Empty;       // 예: "A3B"
    private string _challengeMorseCode = string.Empty;       // 본부가 송신하는 모스부호
    private string _expectedReplyMorseCode = string.Empty;   // 플레이어가 입력해야 할 정답

    // 외부 공개 상태
    public bool IsSubmarineLeft { get; set; } // 본부 잠수함이 떠났는지 여부
    public bool IsSuccessed { get; private set; }            // 헬기 지원 최종 성공 여부
    public bool IsCommunicating { get; private set; }        // 통신 중 여부 (심해 괴물 자극 판단용)
    public bool IsBrokenWithJumpscare { get; private set; }
    public bool HasSentSOS { get; private set; }

    public bool CanInputMorse => _currentState == EPuzzleState.WaitingSOS || _currentState == EPuzzleState.WaitingChallengeInput;
    public bool CanReplayChallenge => _currentState == EPuzzleState.WaitingChallengeInput || _currentState == EPuzzleState.CompletedSuccess || _currentState == EPuzzleState.CompletedFail; // 피아식별 응답 입력을 기다릴 때나 통신이 종료됐을 때 녹음 재생 가능

    private bool IsHQSubmarineHit => radarController != null && radarController.IsHQSubmarineHit;
    private bool IsUsable => !IsBrokenWithJumpscare && !IsHQSubmarineHit && LightingManager.instance.IsPowerOn;

    private void Awake()
    {
        telegraphUI.SetActive(false);
        morseCodeChartUI.SetActive(false);

        _lightMaterial = communicationLightRenderer.material;
        SetLamp(false);

        _maxAudioVolume = morseAudioSource.volume;
        morseAudioSource.loop = true;
        morseAudioSource.volume = 0f;

        ClearWord();
    }

    #region IInteractable

    public bool CanInteractwithSelectedItem(Item item) => false;

    public string GetInteractText()
    {
        if (IsBrokenWithJumpscare) return LocalizationHelper.GetLocalizedText("Interact/PermanentFailure");
        if (IsHQSubmarineHit) return LocalizationHelper.GetLocalizedText("Interact/CommunicationUnavailable");
        if (!LightingManager.instance.IsPowerOn) return LocalizationHelper.GetLocalizedText("Interact/PowerRestorationRequired");

        return LocalizationHelper.GetLocalizedText("Interact/UseMorseRadio", "E");
    }

    public void Interact()
    {
        if (!IsUsable) return;
        ActivatePuzzle();
    }

    #endregion

    #region PuzzleController

    public override void ActivatePuzzle()
    {
        SubmarineInGameManager.instance.SetActiveInGameUI(false);
        inventoryManager.CloseInventory();
        itemEquipController.UnequipItem();
        SubmarineInGameManager.instance.InteractorUI.SetActive(true);

        telegraphUI.SetActive(true);
        communicationTextUI.SetActive(false);
        morseCodeChartUI.SetActive(inventoryManager.CheckHasItemInInventory(morseCodeChartItem));

        base.ActivatePuzzle();
    }

    public override void StartPuzzle()
    {
        PickUpTransmitter();
    }

    public override void ExitPuzzle()
    {
        UnsubscribeEvents();
        ClearWord();

        telegraphUI.SetActive(false);
        SubmarineInGameManager.instance.SetActiveInGameUI(true);

        StopRoutine(ref _holdCheckCoroutine);
        StopRoutine(ref _autoSessionEndCheckCoroutine);
        StopFeedback();
        StopAllActiveSequences();

        _isResponding = false;
        IsCommunicating = false;
        // 녹음 재생 중 여부는 초기화하지 않음 -> 녹음 재생 중에 나갔다 들어와서 재생되는 경우에도 녹음 재생 중으로 처리되어야 통신 중이 아닌 걸로 되기 때문

        // SIL / RPT 재생 중 나갔다면 다음 입장 시 WaitingSOS 상태로 복귀
        if (_currentState == EPuzzleState.PlayingSIL || _currentState == EPuzzleState.PlayingRPT)
            _currentState = EPuzzleState.WaitingSOS;
        else if (_currentState == EPuzzleState.PlayingChallengeCode && IsSubmarineLeft)
        {
            _currentState = IsSuccessed ? EPuzzleState.CompletedSuccess : EPuzzleState.CompletedFail;
        }

        SetMorseInputLock(false);
        PutDownTransmitter();
    }

    protected override void UnsubscribeEvents()
    {
        base.UnsubscribeEvents();
        UnbindInputEvents();
    }

    #endregion

    #region 입력 이벤트
    private void BindMorseInputEvents()
    {
        Click.started += OnClickStarted;
        Click.canceled += OnClickCanceled;
        RightClick.performed += OnRightClickPerformed;
    }

    private void UnbindInputEvents()
    {
        Click.started -= OnClickStarted;
        Click.canceled -= OnClickCanceled;
        RightClick.performed -= OnRightClickPerformed;
        KeyE.performed -= OnKeyEPerformed;
    }

    public void OnClickStarted(InputAction.CallbackContext ctx)
    {
        RightClick.Disable();
        KeyE.Disable();

        PressButton(true);
        PlayFeedback();

        _clickStartedTime = Time.time;
        _isHoldForceOver = false;

        StopRoutine(ref _autoSessionEndCheckCoroutine);
        _autoSessionEndCheckCoroutine = StartCoroutine(AutoSessionEndCheckCoroutine());
        _holdCheckCoroutine = StartCoroutine(HoldCheckCoroutine());
    }

    public void OnClickCanceled(InputAction.CallbackContext ctx)
    {
        RightClick.Enable();
        if (CanReplayChallenge) KeyE.Enable(); // 다시 듣기는 대응 입력 대기 상태에서만

        PressButton(false);

        if (_isHoldForceOver) return; // 이미 HoldCheckCoroutine에서 장음 처리됨

        StopRoutine(ref _holdCheckCoroutine);
        AppendSymbol(Time.time - _clickStartedTime < HOLD_THRESHOLD ? DOT : DASH);
        StopFeedback();
    }

    // 우클릭 -> 완성된 모스부호 제출
    public void OnRightClickPerformed(InputAction.CallbackContext ctx)
    {
        StopRoutine(ref _autoSessionEndCheckCoroutine);
        if (_currentWord.Length == 0) return;
        SubmitCode(_currentWord.ToString());
    }

    // E키 -> 본부 코드 다시 듣기
    public void OnKeyEPerformed(InputAction.CallbackContext ctx)
    {
        if (!CanReplayChallenge) return;
        _isPlayingReplay = true; // 녹음 재생 중으로 설정
        ChangeState(EPuzzleState.PlayingChallengeCode);
    }

    #endregion

    #region 상태 머신

    private void ChangeState(EPuzzleState newState)
    {
        StopAllActiveSequences();
        StopRoutine(ref _autoSessionEndCheckCoroutine);

        _currentState = newState;

        UnbindInputEvents();
        KeyE.Disable(); // 송신 중 다시 듣기 방지

        // 현재 통신 완료된 상태에서 녹음 재생하는 경우가 아닐 때만 -> 화면 텍스트 초기화 (완료 후 녹음 재생 시에는 기존 완료 텍스트를 유지해야 하기 때문)
        bool isReplayingAfterComplete = IsSubmarineLeft && newState == EPuzzleState.PlayingChallengeCode;
        if (!isReplayingAfterComplete)
        {
            ClearWord();
        }

        switch (newState)
        {
            case EPuzzleState.WaitingSOS:
                EnterWaitingState(allowReplay: false);
                break;
            case EPuzzleState.WaitingChallengeInput:
                EnterWaitingState(allowReplay: true);
                break;

            case EPuzzleState.PlayingSIL:
                StartSequence(PlayMorseThen(MORSE_SIL, EPuzzleState.WaitingSOS));
                break;
            case EPuzzleState.PlayingRPT:
                StartSequence(PlayMorseThen(MORSE_RPT, EPuzzleState.WaitingSOS));
                break;
            case EPuzzleState.PlayingSOSIntro:
                StartSequence(PlaySOSIntroRoutine());
                break;
            case EPuzzleState.PlayingChallengeCode:
                StartChallengeCodePlayback();
                break;
            case EPuzzleState.PlayingRetryPrompt:
                StartSequence(PlayRetryPromptRoutine());
                break;
            case EPuzzleState.PlayingConfirmSuccess:
                StartSequence(PlayConfirmSuccessRoutine());
                break;
            case EPuzzleState.PlayingNoResponseFail:
                StartSequence(PlayNoResponseFailRoutine());
                break;

            case EPuzzleState.CompletedSuccess:
                EnterCompletedState("Puzzle/SOS/ConfirmSuccess");
                break;
            case EPuzzleState.CompletedFail:
                EnterCompletedState("Puzzle/SOS/NoResponse");
                break;
        }

        if (inventoryManager != null) inventoryManager.UpdateActionText();
    }

    private void EnterWaitingState(bool allowReplay)
    {
        IsCommunicating = false;
        BindMorseInputEvents();
        SetMorseInputLock(false);

        if (allowReplay)
        {
            KeyE.performed += OnKeyEPerformed;
            KeyE.Enable();
        }
    }

    private void EnterCompletedState(string localizationKey)
    {
        // 녹음 재생 가능
        KeyE.performed += OnKeyEPerformed;
        KeyE.Enable();

        IsCommunicating = false;
        SetMorseInputLock(true);

        // 이미 텍스트가 떠 있다면 덮어쓰지 않고 유지 (퍼즐 재입장/로드로 비어있을 때만 세팅)
        if (contextText != null && string.IsNullOrEmpty(contextText.text))
            contextText.text = LocalizationHelper.GetLocalizedText(localizationKey);
    }

    /// <summary>재생/연출 상태 공통 시작: 입력 잠금 + 시퀀스 코루틴 등록</summary>
    private void StartSequence(IEnumerator routine)
    {
        SetMorseInputLock(true);
        _activeSequenceCoroutine = StartCoroutine(routine);
    }

    /// <summary>시퀀스 코루틴 마지막에서 다음 상태로 전이</summary>
    private void FinishSequence(EPuzzleState next)
    {
        _activeSequenceCoroutine = null; // ChangeState가 자기 자신을 멈추지 않도록 먼저 비움
        ChangeState(next);
    }

    private void StartChallengeCodePlayback()
    {
        if (string.IsNullOrEmpty(_challengeMorseCode))
            GenerateChallengeCode();

        Debug.Log($"[본부 피아식별 코드 송신] 원문: {_challengePlainCode} / 모스: {_challengeMorseCode} / 기대 응답: {_expectedReplyMorseCode}");

        if (IsSubmarineLeft)
        {
            EPuzzleState completeState = IsSuccessed ? EPuzzleState.CompletedSuccess : EPuzzleState.CompletedFail;
            StartSequence(PlayMorseThen(_challengeMorseCode, completeState));
        }
        else
        {
            StartSequence(PlayMorseThen(_challengeMorseCode, EPuzzleState.WaitingChallengeInput));
        }
    }

    /// <summary>제출된 모스부호 판정 (상태에 따라 SOS 판정 또는 피아식별 판정)</summary>
    private void SubmitCode(string submittedMorse)
    {
        ClearWord();

        switch (_currentState)
        {
            case EPuzzleState.WaitingSOS:
                SubmitSOSStage(submittedMorse);
                break;
            case EPuzzleState.WaitingChallengeInput:
                SubmitChallengeStage(submittedMorse);
                break;
        }
    }

    private void SubmitSOSStage(string submittedMorse)
    {
        if (IsSubmarineLeft)
        {
            ChangeState(EPuzzleState.CompletedFail);
            return;
        }

        if (submittedMorse == MORSE_SOS)
        {
            Debug.Log("SOS 신호 성공! 본부 잠수함 응답 시퀀스 시작.");
            HasSentSOS = true;
            _remainingAttempts = MAX_ATTEMPTS;
            GenerateChallengeCode();
            ChangeState(EPuzzleState.PlayingSOSIntro);
            return;
        }

        // 유효한 모스 문자면 SIL, 아니면 RPT
        bool isValidCode = MorseDictionary.MorseToText.ContainsKey(submittedMorse);
        ChangeState(isValidCode ? EPuzzleState.PlayingSIL : EPuzzleState.PlayingRPT);
    }

    private void SubmitChallengeStage(string submittedMorse)
    {
        // 글자 사이 공백 없이 연속 입력해도 정답 인정
        bool isCorrect = submittedMorse.Replace(" ", "") == _expectedReplyMorseCode.Replace(" ", "");

        if (isCorrect)
        {
            Debug.Log($"[피아식별 성공] 입력: {submittedMorse} / 정답: {_expectedReplyMorseCode}");
            ChangeState(EPuzzleState.PlayingConfirmSuccess);
            return;
        }

        _remainingAttempts--;
        Debug.Log($"[피아식별 오답] 입력: {submittedMorse} / 정답: {_expectedReplyMorseCode} / 남은 기회: {_remainingAttempts}");
        ChangeState(_remainingAttempts > 0 ? EPuzzleState.PlayingRetryPrompt : EPuzzleState.PlayingNoResponseFail);
    }

    #endregion

    #region 상태별 시퀀스

    /// <summary>모스부호 재생 후 지정 상태로 전이 (SIL / RPT / 본부 코드 송신 공통)</summary>
    private IEnumerator PlayMorseThen(string pattern, EPuzzleState next)
    {
        // 녹음 재생이 아니라 처음 들을 때만 통신 중으로 판정
        IsCommunicating = !_isPlayingReplay;
        yield return PlayMorse(pattern);
        IsCommunicating = false;
        _isPlayingReplay = false;
        FinishSequence(next);
    }

    private IEnumerator PlaySOSIntroRoutine()
    {
        IsCommunicating = true;
        noiseAudioSource.Play();

        yield return TypeAndWait(LocalizationHelper.GetLocalizedText("Puzzle/SOS/SosDetails"), TEXT_INTERVAL, 2f);
        yield return TypeAndWait("... ...", TEXT_INTERVAL, 1f, speedUpForEnglish: false);

        if (contextText != null) contextText.text = "";
        noiseAudioSource.Stop();

        FinishSequence(EPuzzleState.PlayingChallengeCode);
    }

    private IEnumerator PlayRetryPromptRoutine()
    {
        IsCommunicating = true;
        // "재응답하라. 마지막 기회다."
        yield return PlayNoisyText(LocalizationHelper.GetLocalizedText("Puzzle/SOS/RetryLastChance"));
        IsCommunicating = false;

        FinishSequence(EPuzzleState.WaitingChallengeInput);
    }

    private IEnumerator PlayConfirmSuccessRoutine()
    {
        IsCommunicating = true;
        // "응답 확인. 헬기를 지원하겠다."
        yield return PlayNoisyText(LocalizationHelper.GetLocalizedText("Puzzle/SOS/ConfirmSuccess"));

        IsSuccessed = true;
        IsCommunicating = false;

        DeepSeaBridge.Instance.SetContactedHQ(true);
        ObjectiveManager.Instance.CompleteObjective("RequestHelicopterSupport"); // 세이브보다 먼저 목표 갱신
        AchievementManager.UnlockAchievement(GameAchievementID.HQ_CONTACTED);
        radarController.LeaveSubmarine();
        SavePointManager.Instance.UpdateSavePoint(ESavePointType.HQContacted, GameTime.Instance.TimeSinceStart);

        FinishSequence(EPuzzleState.CompletedSuccess);
    }

    private IEnumerator PlayNoResponseFailRoutine()
    {
        IsCommunicating = true;
        // "... ..." 응답 없음
        yield return PlayNoisyText("... ...", speedUpForEnglish: false);

        IsSuccessed = false;
        IsCommunicating = false;
        radarController.LeaveSubmarine();

        FinishSequence(EPuzzleState.CompletedFail);
    }

    /// <summary>노이즈 재생 + 타이핑 + 대기 + 노이즈 정지</summary>
    private IEnumerator PlayNoisyText(string message, bool speedUpForEnglish = true)
    {
        noiseAudioSource.Play();
        yield return TypeAndWait(message, TEXT_INTERVAL, NOISY_TEXT_HOLD, speedUpForEnglish);
        noiseAudioSource.Stop();
    }

    private IEnumerator TypeAndWait(string message, float interval, float waitAfter, bool speedUpForEnglish = true)
    {
        yield return TypeText(message, interval, speedUpForEnglish);
        yield return new WaitForSeconds(waitAfter);
    }

    private IEnumerator TypeText(string message, float interval, bool speedUpForEnglish = true)
    {
        if (contextText == null) yield break;
        contextText.text = "";

        if (speedUpForEnglish && IsEnglishLocale())
            interval *= 0.5f;

        foreach (char letter in message)
        {
            contextText.text += letter;

            // 일반 대사일 때만 공백 스킵 (특수 기호 연출은 공백 간격 유지)
            if (speedUpForEnglish && letter == ' ') continue;

            yield return new WaitForSeconds(interval);
        }
    }

    private static bool IsEnglishLocale()
    {
        string code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "";
        return code.StartsWith("en", System.StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerator PlayMorse(string pattern)
    {
        _isResponding = true;
        noiseAudioSource.Play();
        SetLampFeedback(ReplayColor);
        yield return new WaitForSeconds(1f);

        foreach (char c in pattern)
        {
            if (c == ' ')
            {
                yield return new WaitForSeconds(LETTER_GAP);
                continue;
            }
            if (c == '*')
            {
                yield return new WaitForSeconds(WORD_GAP);
                continue;
            }

            morseAudioSource.Play();
            yield return new WaitForSeconds(c == DOT ? DOT_DURATION : DASH_DURATION);
            StopFeedback();
            yield return new WaitForSeconds(SYMBOL_GAP);
        }

        yield return new WaitForSeconds(0.5f);
        SetLamp(false);
        noiseAudioSource.Stop();
        _isResponding = false;
    }

    /// <summary>입력 없이 일정 시간이 지나면 안내 문구를 띄우고 입력 초기화</summary>
    private IEnumerator AutoSessionEndCheckCoroutine()
    {
        IsCommunicating = true;
        yield return new WaitForSeconds(AUTO_SESSION_END_TIME);
        IsCommunicating = false;

        SetMorseInputLock(true);
        yield return TypeAndWait(LocalizationHelper.GetLocalizedText("Puzzle/SOS/AutoCloseNoInput"), 0.05f, 1f);

        ClearWord();
        SetMorseInputLock(false);
        _autoSessionEndCheckCoroutine = null;
    }

    private IEnumerator HoldCheckCoroutine()
    {
        yield return new WaitForSeconds(HOLD_THRESHOLD);
        SetLampFeedback(LongPressColor);

        yield return new WaitForSeconds(MAX_HOLD_DURATION - HOLD_THRESHOLD);
        _isHoldForceOver = true;
        AppendSymbol(DASH);
        StopFeedback();
        _holdCheckCoroutine = null;
    }

    #endregion

    #region 피아식별 코드 생성

    /// <summary>본부 랜덤 3자리(알파벳 + 숫자 + 중복 없는 알파벳) 및 정답 모스부호 생성</summary>
    private void GenerateChallengeCode()
    {
        int firstIdx = Random.Range(0, 26);
        int secondIdx = Random.Range(0, 25);
        if (secondIdx >= firstIdx) secondIdx++; // 첫 알파벳과 중복 방지

        char[] chars =
        {
            (char)('A' + firstIdx),
            (char)('0' + Random.Range(0, 10)),
            (char)('A' + secondIdx)
        };

        var challengeMorse = new string[chars.Length];
        var replyMorse = new string[chars.Length];
        for (int i = 0; i < chars.Length; i++)
        {
            challengeMorse[i] = MorseDictionary.CharToMorse[chars[i]];
            replyMorse[i] = MorseDictionary.CharToMorse[ToReplyChar(chars[i])];
        }

        _challengePlainCode = new string(chars);
        _challengeMorseCode = string.Join(" ", challengeMorse);
        _expectedReplyMorseCode = string.Join(" ", replyMorse);
    }

    private static char ToReplyChar(char c)
    {
        return char.IsDigit(c) ? CIPHER_DIGITS[c - '0'] : CIPHER_LETTERS[c - 'A'];
    }
    #endregion

    #region 송신기 모션 / 피드백 / 유틸
    private void PickUpTransmitter()
    {
        _transmitterSequence?.Kill();
        _transmitterSequence = DOTween.Sequence();
        _transmitterSequence.Append(transmitterTransform.DOLocalMoveZ(TRANSMITTER_WAYPOINT_Z, 0.5f).SetEase(Ease.OutQuad));
        _transmitterSequence.Append(transmitterTransform.DOMove(transmitterPickUpTransform.position, 1f).SetEase(Ease.OutQuad));
        _transmitterSequence.Join(transmitterTransform.DORotateQuaternion(transmitterPickUpTransform.rotation, 1f).SetEase(Ease.OutQuad));
        _transmitterSequence.OnComplete(() =>
        {
            base.StartPuzzle();
            communicationTextUI.SetActive(true);
            ChangeState(_currentState); // base.StartPuzzle() 이후에 호출하여 입력 잠금 보장
        });
    }

    private void PutDownTransmitter()
    {
        _transmitterSequence?.Kill();
        SetInputLock(true);

        Vector3 waypointPos = transmitterOriginalTransform.localPosition;
        waypointPos.z = TRANSMITTER_WAYPOINT_Z;

        _transmitterSequence = DOTween.Sequence();
        _transmitterSequence.Append(transmitterTransform.DOLocalMove(waypointPos, 1f).SetEase(Ease.OutQuad));
        _transmitterSequence.Join(transmitterTransform.DORotateQuaternion(Quaternion.identity, 1f).SetEase(Ease.OutQuad));
        _transmitterSequence.Append(transmitterTransform.DOLocalMoveZ(0f, 0.5f).SetEase(Ease.OutQuad));
        _transmitterSequence.OnComplete(() =>
        {
            SetInputLock(false);
            base.ExitPuzzle();
        });
    }

    private void PressButton(bool isPress)
    {
        if (_buttonSequence != null && _buttonSequence.IsActive())
            _buttonSequence.Kill();

        _buttonSequence = DOTween.Sequence();
        _buttonSequence.Append(transmitterButtonTransform
            .DOLocalMoveY(isPress ? BUTTON_PRESS_Y : BUTTON_ORIGINAL_Y, 0.05f)
            .SetEase(Ease.OutQuad));
    }

    private void AppendSymbol(char symbol)
    {
        _currentWord.Append(symbol);
        UpdateMorseDisplayUI();
    }

    private void ClearWord()
    {
        _currentWord.Clear();
        UpdateMorseDisplayUI();
    }

    private void UpdateMorseDisplayUI()
    {
        if (contextText != null)
            contextText.text = _currentWord.ToString();
    }

    private void SetLamp(bool on)
    {
        if (on) _lightMaterial.EnableKeyword("_EMISSION");
        else _lightMaterial.DisableKeyword("_EMISSION");
    }

    private void SetLampFeedback(Color color)
    {
        _lightMaterial.SetColor("_EmissionColor", color);
        SetLamp(true);
    }

    private void PlayFeedback()
    {
        StopRoutine(ref _audioFadeCoroutine);
        SetLampFeedback(ShortPressColor);

        if (morseAudioSource != null)
        {
            morseAudioSource.volume = _maxAudioVolume;
            if (!morseAudioSource.isPlaying) morseAudioSource.Play();
        }
    }

    private void StopFeedback()
    {
        if (morseAudioSource == null || !morseAudioSource.isPlaying) return;

        StopRoutine(ref _audioFadeCoroutine);
        _audioFadeCoroutine = StartCoroutine(FadeOutAudio());
    }

    private IEnumerator FadeOutAudio()
    {
        float startVolume = morseAudioSource.volume;
        float timer = 0f;
        while (timer < FADE_OUT_DURATION)
        {
            timer += Time.deltaTime;
            morseAudioSource.volume = Mathf.Lerp(startVolume, 0f, timer / FADE_OUT_DURATION);
            yield return null;
        }

        if (!_isResponding) SetLamp(false);
        morseAudioSource.Stop();
        morseAudioSource.volume = _maxAudioVolume;
    }

    private void SetMorseInputLock(bool isLock)
    {
        if (isLock)
        {
            Click.Disable();
            RightClick.Disable();
        }
        else
        {
            Click.Enable();
            RightClick.Enable();
        }
    }

    private void StopRoutine(ref Coroutine routine)
    {
        if (routine == null) return;
        StopCoroutine(routine);
        routine = null;
    }

    private void StopAllActiveSequences()
    {
        StopRoutine(ref _activeSequenceCoroutine); // 중첩(yield return) 코루틴도 함께 정지됨
        StopRoutine(ref _audioFadeCoroutine);

        if (_lightMaterial != null) SetLamp(false);
        _isResponding = false;

        if (noiseAudioSource != null) noiseAudioSource.Stop();
        if (morseAudioSource != null) morseAudioSource.Stop();
    }

    public void BrokeWithJumpscare()
    {
        IsBrokenWithJumpscare = true;
        bodyRenderer.material.color = Color.black;
    }

    #endregion

    #region Save & Load

    public void RestoreCommunicationState(bool isSOSSuccessed, bool hasSentSOS, bool isSubmarineLeft)
    {
        IsSuccessed = isSOSSuccessed;
        HasSentSOS = hasSentSOS;
        IsSubmarineLeft = isSubmarineLeft;
        _remainingAttempts = MAX_ATTEMPTS; // 로드 시 기회는 항상 초기화

        if (IsSubmarineLeft)
        {
            _currentState = IsSuccessed ? EPuzzleState.CompletedSuccess : EPuzzleState.CompletedFail;
        }
        else if (HasSentSOS)
        {
            GenerateChallengeCode();
            _currentState = EPuzzleState.PlayingSOSIntro;
        }
        else
        {
            _currentState = EPuzzleState.WaitingSOS;
        }

        IsCommunicating = false;
        _isResponding = false;
        _isHoldForceOver = false;
        _isPlayingReplay = false;

        ClearWord();
        StopAllActiveSequences();
    }

    #endregion

    /// <summary>
    /// 잠수함이 떠났을 때 통신 강제 실패 처리
    /// </summary>
    public void OnSubmarineForcedLeaveCommFail()
    {
        // 이미 떠난 상태면 무시
        if (IsSubmarineLeft) return;

        IsSubmarineLeft = true;

        // 현재 퍼즐을 보고 있는 중이면 -> 현재 상태가 무엇이든 실패 상태로 ChangeState를 통해 전환
        if (IsPuzzleStarted)
            ChangeState(EPuzzleState.CompletedFail);
        else // 아니라면 -> 현재 상태 변수를 실패 상태로 변경
            _currentState = EPuzzleState.CompletedFail;
    }
}
