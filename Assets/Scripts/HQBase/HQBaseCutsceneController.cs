using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;

public class HQBaseCutsceneController : MonoBehaviour
{
    [Header("Camera Movement")]
    [SerializeField] private Transform targetCamera;
    [SerializeField] private float moveDistanceX = -16.0f;
    [SerializeField] private float moveDuration = 11.0f;

    [Header("RescueAgent Walk")]
    [SerializeField] private RescueAgentMove rescueAgentMove;
    [SerializeField] private AudioSource walkAudio;
    [SerializeField] private bool enableWalkBob = true;
    [SerializeField] private float stepFrequency = 2.0f;   // 초당 발걸음 리듬
    [SerializeField] private float verticalBobAmp = 0.045f; // 상하 흔들림 폭
    [SerializeField] private float horizontalBobAmp = 0.025f; // 좌우 흔들림 폭
    [SerializeField] private float rollTiltAmp = 0.7f;      // 좌우 미세 기울기

    [Header("Bomb QTE")]
    [SerializeField] private GameObject bombQtePanel;
    [SerializeField] private Image bombQteTimerFill;
    [SerializeField] private TextMeshProUGUI bombQteTimerText;
    [SerializeField] private float qteStartTime = 7.0f; // QTE 시작 시간
    [SerializeField] private float qteEndTime = 9.0f;   // QTE 종료 시간
    [SerializeField] private ParticleSystem gasParticleSystem;
    [SerializeField] private AudioSource bombExplosionAudio;
    [SerializeField] private AudioSource smokeAudio;

    [Header("Fade")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private float normalFadeDuration = 1f;

    private bool _shouldShowQte = false;
    private bool _isQteActive = false;
    private bool _isBombTriggered = false;
    private bool _isEndingStarted = false;
    private Coroutine _walkRoutine;

    private void Awake()
    {
        if (bombQtePanel != null)
            bombQtePanel.SetActive(false);

        if (gasParticleSystem != null)
            gasParticleSystem.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main.transform;

        // FocusManager.Instance.PushFocusState(GameFocusState.HQBase);

        _shouldShowQte = HQBaseBridge.Instance != null && HQBaseBridge.Instance.ShouldTriggerBombQTE;
        _walkRoutine = StartCoroutine(MoveForward());

        // 직전 씬에서 HQBaseBridge에 저장한 플레이 시간을 현재 GameTime에 동기화
        if (GameTime.Instance != null && HQBaseBridge.Instance != null)
            GameTime.Instance.SetTime(HQBaseBridge.Instance.PlayTime);
    }

    private IEnumerator MoveForward()
    {
        Vector3 startPos = targetCamera.position;
        Vector3 endPos = startPos + new Vector3(moveDistanceX, 0f, 0f);
        Quaternion startRot = targetCamera.localRotation;

        float elapsed = 0f;
        float bobPhase = 0f;

        // QTE 종료 이후 페이드 아웃 시작
        float fadeStartTime = Mathf.Max(
            moveDuration - normalFadeDuration,
            _shouldShowQte ? qteEndTime : 0f
        );

        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);

            UpdateQteWindow(elapsed);

            // 이동 끝부분에서 흔들림이 자연스럽게 잦아들도록 감쇠 계수 적용
            float bobWeight = enableWalkBob ? Mathf.Sin(t * Mathf.PI) : 0f;
            bobWeight = Mathf.Clamp01(bobWeight * 2.5f); // 시작·끝 구간만 부드럽게 페이드 인/아웃

            Vector3 basePos = Vector3.Lerp(startPos, endPos, t);

            if (bobWeight > 0.001f)
            {
                bobPhase += Time.deltaTime * stepFrequency * Mathf.PI * 2f;

                // 한 걸음 내디딜 때마다 아래로 살짝 꺼지고, 좌우로 번갈아 흔들림
                float yOffset = -Mathf.Abs(Mathf.Sin(bobPhase * 0.5f)) * verticalBobAmp * bobWeight;
                float sideOffset = Mathf.Cos(bobPhase * 0.5f) * horizontalBobAmp * bobWeight;
                float rollAngle = -Mathf.Cos(bobPhase * 0.5f) * rollTiltAmp * bobWeight;

                // 카메라가 +X 또는 -X를 바라볼 때 로컬 오른쪽 축 기준으로 좌우 흔들림 적용
                Vector3 rightAxis = targetCamera.right;
                rightAxis.y = 0f;
                if (rightAxis.sqrMagnitude > 0.0001f)
                    rightAxis.Normalize();

                targetCamera.position = basePos + new Vector3(0f, yOffset, 0f) + rightAxis * sideOffset;
                targetCamera.localRotation = startRot * Quaternion.Euler(0f, 0f, rollAngle);
            }
            else
            {
                targetCamera.position = basePos;
                targetCamera.localRotation = startRot;
            }

            if (!_isBombTriggered && elapsed >= fadeStartTime)
            {
                if (fadeCanvasGroup != null)
                {
                    if (!fadeCanvasGroup.gameObject.activeSelf)
                        fadeCanvasGroup.gameObject.SetActive(true);

                    float fadeT = Mathf.InverseLerp(
                        fadeStartTime,
                        moveDuration,
                        elapsed
                    );

                    fadeCanvasGroup.alpha = fadeT;
                }
            }

            yield return null;
        }

        targetCamera.position = endPos;
        targetCamera.localRotation = startRot;

        _walkRoutine = null;

        // QTE를 안 눌렀거나 _shouldShowQte가 false인 경우 기본 엔딩으로 진행
        if (!_isBombTriggered && !_isEndingStarted)
        {
            PlayNormalEnding();
        }
    }

    /// <summary>
    /// 7초 ~ 9초 구간에서 _shouldShowQte가 true일 때만 QTE 패널 활성화
    /// </summary>
    private void UpdateQteWindow(float elapsed)
    {
        if (!_shouldShowQte || _isBombTriggered || _isEndingStarted)
        {
            if (_isQteActive)
                CloseQtePanel();

            return;
        }

        // QTE 제한 시간 구간
        if (elapsed >= qteStartTime && elapsed < qteEndTime)
        {
            if (!_isQteActive)
            {
                _isQteActive = true;

                if (bombQtePanel != null)
                    bombQtePanel.SetActive(true);
            }

            // 전체 제한 시간 및 남은 시간
            float totalTime = qteEndTime - qteStartTime;
            float remainingTime = Mathf.Max(0f, qteEndTime - elapsed);

            // 빨간색 시간바 감소
            if (bombQteTimerFill != null)
            {
                bombQteTimerFill.fillAmount =
                    Mathf.Clamp01(remainingTime / totalTime);
            }

            // 남은 시간 표시
            if (bombQteTimerText != null)
            {
                int totalCentiseconds =
                    Mathf.CeilToInt(remainingTime * 100f);

                int seconds = totalCentiseconds / 100;
                int centiseconds = totalCentiseconds % 100;

                bombQteTimerText.text =
                    $"{seconds:00}:{centiseconds:00}";
            }
        }
        else if (elapsed >= qteEndTime && _isQteActive)
        {
            // 제한 시간 초과
            CloseQtePanel();
        }
    }

    private void CloseQtePanel()
    {
        _isQteActive = false;
        if (bombQtePanel != null)
            bombQtePanel.SetActive(false);
    }

    /// <summary>
    /// E키 입력을 통한 폭탄 QTE 실행
    /// </summary>
    public void OnKeyE(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        TriggerBombQte();
    }

    /// <summary>
    /// QTE 성공 처리
    /// </summary>
    private void TriggerBombQte()
    {
        if (!_isQteActive || _isBombTriggered || _isEndingStarted)
            return;

        _isBombTriggered = true;

        CloseQtePanel();

        // 기존 복도 이동 중지
        if (_walkRoutine != null)
        {
            StopCoroutine(_walkRoutine);
            _walkRoutine = null;
        }

        // 폭탄 엔딩 실행
        StartCoroutine(PlayBombEnding());
    }

    private IEnumerator PlayBombEnding()
    {
        Debug.Log("QTE 성공! 폭탄 엔딩 실행");
        _isEndingStarted = true;

        // 걷기 사운드 정지
        if (walkAudio != null)
            walkAudio.Stop();

        if (bombExplosionAudio != null)
            bombExplosionAudio.Play();

        // 가스 파티클 재생
        if (gasParticleSystem != null)
        {
            gasParticleSystem.gameObject.SetActive(true);
        }

        // 폭발 직후 가스 분출 사운드 재생
        yield return new WaitForSeconds(0.3f);

        if (smokeAudio != null)
            smokeAudio.Play();

        yield return new WaitForSeconds(2f);

        // 구조 요원의 괴물화 연출
        yield return StartCoroutine(rescueAgentMove.ShowBackSpikesRoutine());

        yield return new WaitForSeconds(1f);

        gasParticleSystem.gameObject.SetActive(false);
        smokeAudio.Stop();

        // 구조 요원의 괴물화 모습 확인 시간
        yield return new WaitForSeconds(2.5f);

        // 뒤로 돌아보기
        yield return StartCoroutine(TurnAround());

        // 걸어가면서 페이드 아웃
        yield return StartCoroutine(EscapeWithFade());

        // 괴물화 가스 폭탄 터트려 본부 감염 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.GAS_BOMB_DETONATED);

        // 복수 엔딩 - 가스 폭탄을 터트리고 떠남
        GameManager.instance.GameClear(EEndingType.GasBombDetonation);

        yield break;
    }

    /// <summary>
    /// 몸을 돌리면서 자연스럽게 뒤돌아가는 연출
    /// </summary>
    private IEnumerator TurnAround()
    {
        Vector3 startPos = targetCamera.position;

        Vector3 forward = targetCamera.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Quaternion startRot = targetCamera.rotation;
        Quaternion baseRot = Quaternion.LookRotation(forward);

        float elapsed = 0f;
        float turnDuration = 2.0f;
        float turnMoveDistance = 1.0f; // 회전하면서 뒤로 이동하는 거리
        float turnSideDistance = 0.5f; // 회전하면서 옆으로 이동하는 거리
        float turnPitchAmount = 3f; // 회전하면서 시선이 아래로 향하는 정도
        float turnRollAmount = 3f;  // 회전하면서 몸이 기울어지는 정도

        while (elapsed < turnDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / turnDuration);

            // 회전 가속 및 감속
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            // Y축 기준 180도 회전
            float yaw = 180f * smoothT;

            // 몸을 돌릴 때 시선이 살짝 아래로 향하도록
            float pitch = Mathf.Sin(t * Mathf.PI)
                * turnPitchAmount;

            // 몸을 돌리는 방향으로 미세하게 기울어짐
            float roll = -Mathf.Sin(t * Mathf.PI)
                * turnRollAmount;

            Quaternion turnRot =
                Quaternion.AngleAxis(yaw, Vector3.up)
                * baseRot
                * Quaternion.Euler(pitch, 0f, roll);

            // 기존 카메라 기울기에서 자연스럽게 연결
            targetCamera.rotation = Quaternion.Slerp(
                startRot,
                turnRot,
                Mathf.Clamp01(t * 5f)
            );

            // 회전하면서 옆으로 살짝 이동
            float sideOffset =
                Mathf.Sin(smoothT * Mathf.PI)
                * turnSideDistance;

            // 회전하면서 뒤쪽으로 이동
            float backwardOffset =
                smoothT * turnMoveDistance;

            // 발을 디딜 때 카메라가 살짝 내려감
            float verticalOffset =
                -Mathf.Sin(t * Mathf.PI) * 0.035f;

            targetCamera.position =
                startPos
                + right * sideOffset
                - forward * backwardOffset
                + Vector3.up * verticalOffset;

            yield return null;
        }

        targetCamera.rotation =
            Quaternion.LookRotation(-forward);

        targetCamera.position =
            startPos - forward * turnMoveDistance;
    }

    /// <summary>
    /// 반대 방향으로 걸어가면서 페이드 아웃
    /// </summary>
    private IEnumerator EscapeWithFade()
    {
        float escapeMoveDistance = 6f; // 이동 거리
        float escapeMoveDuration = 3f; // 이동 시간
        float escapeFadeDelay = 1f;    // 페이드 시작 지연 시간

        Vector3 startPos = targetCamera.position;
        Quaternion startRot = targetCamera.rotation;

        // 카메라가 바라보는 방향으로 이동
        Vector3 moveDirection = targetCamera.forward;
        moveDirection.y = 0f;
        moveDirection.Normalize();

        Vector3 endPos =
            startPos + moveDirection * escapeMoveDistance;

        Vector3 rightAxis = targetCamera.right;
        rightAxis.y = 0f;
        rightAxis.Normalize();

        float elapsed = 0f;
        float bobPhase = 0f;

        // 걷기 사운드 재생
        if (walkAudio != null)
            walkAudio.Play();

        // 페이드 패널 활성화
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.alpha = 0f;
        }

        while (elapsed < escapeMoveDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / escapeMoveDuration
            );

            Vector3 basePos = Vector3.Lerp(
                startPos, endPos, t
            );

            // 걷기 시작과 끝에서 흔들림 감쇠
            float bobWeight = enableWalkBob
                ? Mathf.Clamp01(Mathf.Sin(t * Mathf.PI) * 2.5f)
                : 0f;

            bobPhase += Time.deltaTime
                * stepFrequency * Mathf.PI * 2f;

            float yOffset =
                -Mathf.Abs(Mathf.Sin(bobPhase * 0.5f))
                * verticalBobAmp * bobWeight;

            float sideOffset =
                Mathf.Cos(bobPhase * 0.5f)
                * horizontalBobAmp * bobWeight;

            float rollAngle =
                -Mathf.Cos(bobPhase * 0.5f)
                * rollTiltAmp * bobWeight;

            // 카메라 이동 및 흔들림 적용
            targetCamera.position =
                basePos
                + Vector3.up * yOffset
                + rightAxis * sideOffset;

            targetCamera.rotation =
                startRot * Quaternion.Euler(0f, 0f, rollAngle);

            // 이동 중 페이드 아웃
            if (fadeCanvasGroup != null &&
                elapsed >= escapeFadeDelay)
            {
                float fadeT = Mathf.InverseLerp(
                    escapeFadeDelay,
                    escapeMoveDuration,
                    elapsed
                );

                fadeCanvasGroup.alpha = fadeT;
            }

            yield return null;
        }

        targetCamera.position = endPos;
        targetCamera.rotation = startRot;

        if (fadeCanvasGroup != null)
            fadeCanvasGroup.alpha = 1f;

        if (walkAudio != null)
            walkAudio.Stop();
    }

    private void PlayNormalEnding()
    {
        Debug.Log("기본 엔딩 실행 (QTE 미발동 또는 시간 초과)");
        _isEndingStarted = true;

        CloseQtePanel();

        // 화면 완전히 가리기
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.alpha = 1f;
        }

        // 발걸음 소리 정지
        if (walkAudio != null)
            walkAudio.Stop();

        // 본부에 희생당함 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.SACRIFICED);

        // 기밀 유지를 위해 제거됨
        GameManager.instance.GameOver(EEndingType.Silenced);
    }
}
