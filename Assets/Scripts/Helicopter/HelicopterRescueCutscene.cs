using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class HelicopterRescueCutscene : MonoBehaviour
{
    [Header("Camera")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private DeepSeaCameraController cameraController;

    [Header("Player")]
    [SerializeField] private DeepSeaPlayerMove playerMove;
    [SerializeField] private AudioSource playerAudioSource;

    [Header("Helicopter")]
    [SerializeField] private GameObject helicopter;
    [SerializeField] private HelicopterController helicopterController;

    [Header("Obj")]
    [SerializeField] private Transform player;
    [SerializeField] private GameObject ladder;
    [SerializeField] private BoxCollider ladderCollider;

    [Header("Pos")]
    [SerializeField] private Transform ladderClimbStartPoint; // 사다리 등반이 시작하는 위치
    [SerializeField] private Transform ladderClimbTargetPoint; // 사다리 등반이 끝나는 위치
    [SerializeField] private Transform helicopterSeatPoint; // 헬기 내부 플레이어 착석 위치

    [Header("Fade")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;

    [Header("UI")]
    [SerializeField] private GameObject choicesUI;
    [SerializeField] private GameObject mutationChoicesUI;

    [Header("Sleeping Gas Ending")]
    [SerializeField] private Transform rescuer;
    [SerializeField] private Animator rescuerAnimator;
    [SerializeField] private ParticleSystem sleepingGasParticle;
    [SerializeField] private AudioSource sleepingGasAudio;

    [Header("Mutation Ending")]
    [SerializeField] private Animator monsterAnimator;
    [SerializeField] private GameObject helicopterWreckage;
    [SerializeField] private GameObject rescuerClothes;
    [SerializeField] private Transform underwaterStartPoint;

    [Header("Kill Ending")]
    [SerializeField] private AudioClip killAttackSound;

    public bool IsCutScene { get; private set; } = false;

    #region 헬리콥터 구조 컷씬
    public void StartCutscene()
    {
        Debug.Log("헬리콥터 구조 컷씬 시작");

        IsCutScene = true;

        helicopterController.LockedHelicopterState();

        DeepSeaInventoryManager.Instance.UnselectSlot(); // 슬롯 장착 해제

        InputManager.instance.DisableAllInputs(); // 모든 인풋 비활성화

        // 인벤토리 사용 불가능 설정
        DeepSeaInventoryManager.Instance.SetInventoryUnavailable();

        // HUD 비활성화
        DeepSeaUIManager.Instance?.gameObject.SetActive(false);

        // 능력 게임일 때 -> 스탯 UI, 능력 UI 끄기 (더 이상 Stat은 필요 없으므로)
        if (GameManager.instance.IsAbilityActive)
        {
            DeepSeaUIManager.Instance.StatUI.SetActive(false); // 스탯 UI 끄기 (더 이상 Stat은 필요 없으므로)
            PlayerManager.Instance.playerAbility.AddTransformLock(); // 변신 금지 락
            PlayerManager.Instance.playerAbility.abilityUI.SetShowAbilityUI(false); // 능력 UI 끄기
        }

        // 카메라 입력 막기
        cameraController.SetInputEnabled(false);
        cameraController.IsInCutScene = true;

        playerMove.PrepareCutscene(); // 플레이어 컷씬 모드 활성화

        StartCoroutine(StartSequence());
    }

    /// <summary>
    /// 로프와 상호작용했을 때 컷씬
    /// <para> - 사다리 등반 시 위쪽으로 시선 고정, 상하 움직임과 미세한 좌우 흔들림 </para>
    /// <para> - 거친 숨소리와 바람 소리 재생 </para>
    /// <para> - 화면 페이드 아웃 후 페이드 인, 사다리 비활성화 </para>
    /// <para> - 헬기 내부 시점으로 전환되며 이륙 카메라 흔들림 </para>
    /// </summary>
    private IEnumerator StartSequence()
    {
        // =====================================
        // 1. 사다리 등반
        // - 시선을 위쪽으로 회전
        // - 플레이어 몸을 사다리 방향으로 회전
        // - 카메라에 상하 움직임과 좌우 흔들림 적용
        // - 거친 숨소리와 바람 소리 재생
        // =====================================
        yield return StartCoroutine(ClimbLadder());

        // =====================================
        // 2. 암전
        // - 페이드 아웃
        // - 사다리 비활성화
        // - 헬기 내부에 의자로 플레이어 이동
        // =====================================
        yield return StartCoroutine(EnterHelicopter());

        // =====================================
        // 3. 헬기 내부
        // - 페이드 인
        // - 헬기 내부 시점으로 전환
        // - 헬기 내부를 둘러봄
        // =====================================
        yield return StartCoroutine(LookAroundHelicopter());

        // =====================================
        // 4. 헬기 이륙
        // - 프로펠러 소리 증가
        // - 헬기 이동
        // - 카메라에 이륙 진동 적용
        // =====================================
        yield return StartCoroutine(HelicopterTakeoff());

        // 5. 선택지 표시
        ShowChoices();
    }

    /// <summary>
    /// 플레이어를 특정 위치로 이동시키고 완료될 때까지 대기
    /// </summary>
    private IEnumerator MovePlayerTo(Vector3 targetPosition, float duration)
    {
        bool isComplete = false;

        playerMove.MoveToLocationForCutscene(
            targetPosition,
            duration,
            () => isComplete = true
        );

        yield return new WaitUntil(() => isComplete);
    }

    /// <summary>
    /// 플레이어와 카메라를 특정 방향으로 회전시키고 완료될 때까지 대기
    /// </summary>
    private IEnumerator RotatePlayerTo(Quaternion targetRotation, float duration)
    {
        bool isComplete = false;

        playerMove.RotateToForCutscene(
            targetRotation,
            duration,
            () => isComplete = true
        );

        yield return new WaitUntil(() => isComplete);
    }

    /// <summary>
    /// 1. 사다리 등반
    /// </summary>
    private IEnumerator ClimbLadder()
    {
        Debug.Log("사다리 등반 시작");

        // 사다리 콜라이더 비활성화
        if (ladderCollider != null)
            ladderCollider.enabled = false;

        // 사다리 등반 시작 위치 및 정면 방향으로 회전
        if (ladderClimbStartPoint != null)
        {
            player.position = ladderClimbStartPoint.position;
            player.rotation = Quaternion.Euler(0f, ladderClimbStartPoint.eulerAngles.y, 0f);
            cameraController.SetCutSceneRotation(ladderClimbStartPoint.rotation);
        }

        // 사다리 위쪽을 올려다봄
        float baseYaw = player.eulerAngles.y;
        Quaternion climbRotation = Quaternion.Euler(-45f, baseYaw, 0f);
        yield return StartCoroutine(
            RotatePlayerTo(climbRotation, 3f)
        );

        // 사다리 등반
        Vector3 startPos = player.position;
        Vector3 targetPos = ladderClimbTargetPoint != null
            ? ladderClimbTargetPoint.position
            : player.position + Vector3.up * 3f;

        float elapsed = 0f;
        float climbDuration = 4f; // 등반 시간
        float climbStepCount = 4f; // 등반 스텝 수
        float stepFrequency = (climbStepCount * Mathf.PI) / climbDuration;

        while (elapsed < climbDuration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / climbDuration);

            float stepPulse = Mathf.Sin(normalizedTime * climbStepCount * Mathf.PI * 2f) / (climbStepCount * Mathf.PI * 2f);
            float steppedProgress = Mathf.Clamp01(normalizedTime - stepPulse * 0.45f);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, steppedProgress);
            player.position = currentPos;

            // 시선 및 흔들림 계산
            float handCycle = elapsed * stepFrequency;
            float roll = Mathf.Sin(handCycle) * 2f;         // 몸이 좌우로 살짝 기움
            float yawOffset = Mathf.Cos(handCycle) * 2f;     // 시선 좌우 미세 흔들림
            float pitchBob = Mathf.Abs(Mathf.Sin(handCycle)) * 3f; // 발 디딜 때 살짝 고개 숙임

            // 올라갈수록 위를 보는 각도를 서서히 완화
            float basePitch = Mathf.Lerp(-45f, -28f, normalizedTime);

            Quaternion currentCamRot = Quaternion.Euler(
                basePitch + pitchBob,
                baseYaw + yawOffset,
                roll
            );

            cameraController.SetCutSceneRotation(currentCamRot);

            yield return null;
        }

        // 최종 위치 및 정면 시선 보정
        player.position = targetPos;
        Quaternion finishLookRot = Quaternion.Euler(-20f, baseYaw, 0f);
        yield return StartCoroutine(RotatePlayerTo(finishLookRot, 0.5f));

        Debug.Log("사다리 등반 완료");
    }

    /// <summary>
    /// 2. 암전 후 헬기 내부로 이동
    /// </summary>
    private IEnumerator EnterHelicopter()
    {
        Debug.Log("헬기 내부 진입");

        // 페이드 아웃
        yield return StartCoroutine(Fade(1f));

        // 플레이어 애니메이션 비활성화
        Animator playerAnimator = player.GetComponentInChildren<Animator>();
        if (playerAnimator != null)
        {
            playerAnimator.enabled = true;
            playerAnimator.applyRootMotion = false;
            playerAnimator.SetBool("IsSitting", true);
        }

        if (ladder != null)
            ladder.SetActive(false);

        if (helicopterSeatPoint != null)
        {
            player.position = helicopterSeatPoint.position;
            player.rotation = Quaternion.Euler(0f, helicopterSeatPoint.eulerAngles.y, 0f);
            cameraController.SetCutSceneRotation(helicopterSeatPoint.rotation);

            // 플레이어를 헬기 자식으로 설정
            player.SetParent(helicopter.transform, true);
        }

        // 암전 유지 시간 동안 알파값 1 보장
        if (fadeCanvasGroup != null)
            fadeCanvasGroup.alpha = 1f;

        // 페이드 인
        yield return StartCoroutine(Fade(0f));

        Debug.Log("헬기 내부 전환 완료");
    }

    /// <summary>
    /// 3. 헬기 내부 둘러보기
    /// </summary>
    private IEnumerator LookAroundHelicopter()
    {
        Debug.Log("헬기 내부 둘러보기");

        Quaternion startRotation = cameraController.transform.rotation;

        float lookUpAngle = -10f;

        // 오른쪽 둘러보기
        Quaternion rightRotation =
            startRotation * Quaternion.Euler(0f, 35f, 0f) * Quaternion.Euler(lookUpAngle, 0f, 0f);

        yield return StartCoroutine(
            RotatePlayerTo(rightRotation, 1f)
        );

        yield return new WaitForSeconds(0.5f);

        // 왼쪽 둘러보기
        Quaternion leftRotation =
            startRotation * Quaternion.Euler(0f, -50f, 0f) * Quaternion.Euler(lookUpAngle, 0f, 0f);

        yield return StartCoroutine(
            RotatePlayerTo(leftRotation, 1.7f)
        );

        yield return new WaitForSeconds(0.5f);

        // 정면으로 복귀
        yield return StartCoroutine(
            RotatePlayerTo(startRotation, 0.7f)
        );

        yield return new WaitForSeconds(0.7f);

        Debug.Log("헬기 내부 둘러보기 완료");
    }

    /// <summary>
    /// 4. 헬기 이륙
    /// </summary>
    private IEnumerator HelicopterTakeoff()
    {
        Debug.Log("헬기 이륙 시작");

        Vector3 helicopterStartPosition = helicopter.transform.position;

        // 헬기의 수평 전진 방향
        Vector3 forwardDirection = helicopter.transform.forward;
        forwardDirection.y = 0f;
        forwardDirection.Normalize();

        // 위쪽 + 앞쪽으로 비스듬하게 상승
        Vector3 helicopterRisePosition =
            helicopterStartPosition
            + Vector3.up * 20f
            + forwardDirection * 6f;

        // 상승한 높이를 유지하며 앞으로 전진
        Vector3 helicopterTargetPosition =
            helicopterRisePosition + forwardDirection * 12f;

        float takeoffDuration = 4f;
        float riseDuration = 2f;
        float forwardDuration = 2f;
        float elapsedTime = 0f;

        while (elapsedTime < takeoffDuration)
        {
            elapsedTime += Time.deltaTime;

            if (elapsedTime < riseDuration)
            {
                // 1. 비스듬하게 상승
                float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsedTime / riseDuration));
                helicopter.transform.position = Vector3.Lerp(helicopterStartPosition, helicopterRisePosition, smoothT);
            }
            else
            {
                float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsedTime - riseDuration) / forwardDuration));
                helicopter.transform.position = Vector3.Lerp(helicopterRisePosition, helicopterTargetPosition, smoothT);
            }

            // 카메라 진동
            float shakeAmount = 1f;
            float shakeSpeed = 15f;

            float pitchShake =
                Mathf.Sin(elapsedTime * shakeSpeed)
                * shakeAmount * 0.5f;

            float yawShake =
                Mathf.Sin(elapsedTime * shakeSpeed * 0.7f)
                * shakeAmount * 0.3f;

            Quaternion shakeRotation = helicopterSeatPoint.rotation * Quaternion.Euler(pitchShake, yawShake, 0f);
            cameraController.SetCutSceneRotation(shakeRotation);

            yield return null;
        }

        helicopter.transform.position = helicopterTargetPosition;
        cameraController.SetCutSceneRotation(helicopterSeatPoint.rotation);

        Debug.Log("헬기 이륙 완료");
    }

    /// <summary>
    /// 화면 페이드
    /// </summary>
    public IEnumerator Fade(float targetAlpha)
    {
        if (fadeCanvasGroup == null)
            yield break;

        // 비활성화 상태라면 활성화
        if (!fadeCanvasGroup.gameObject.activeSelf)
            fadeCanvasGroup.gameObject.SetActive(true);

        float startAlpha = fadeCanvasGroup.alpha;
        float elapsedTime = 0f;

        while (elapsedTime < 1f)
        {
            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(elapsedTime / 1f);

            fadeCanvasGroup.alpha = Mathf.Lerp(
                startAlpha, targetAlpha, t
            );

            yield return null;
        }

        fadeCanvasGroup.alpha = targetAlpha;

        // // 페이드 아웃 완료 후 비활성화
        // if (targetAlpha >= 1f)
        //     fadeCanvasGroup.gameObject.SetActive(false);
    }
    #endregion

    #region 엔딩 선택지 표시
    /// <summary>
    /// 선택지 표시
    /// </summary>
    private void ShowChoices()
    {
        Debug.Log("헬기 구조 엔딩 선택지 표시");

        if (choicesUI != null)
            choicesUI.SetActive(true);

        FocusManager.Instance.PushFocusState(GameFocusState.InGameUI);
        PlayerManager.Instance.playerInput.actions.FindAction("DeepSea_SlotKeyPress")?.Enable();
    }
    #endregion

    #region 헬기 탈취 엔딩 컷씬
    /// <summary>
    /// 구조 요원 기절 및 헬기 탈취 엔딩
    /// </summary>
    public IEnumerator PlaySleepingGasEnding()
    {
        Debug.Log("헬기 탈취 엔딩 시작");

        // 1. 오른쪽으로 고개를 돌려 구조 요원 바라보기
        Quaternion startRotation = cameraController.transform.rotation;

        Quaternion rescuerLookRotation =
            startRotation * Quaternion.Euler(0f, 35f, 0f);

        yield return StartCoroutine(
            RotatePlayerTo(rescuerLookRotation, 0.8f)
        );

        yield return new WaitForSeconds(0.3f);

        // 2. 수면 가스 발포
        if (sleepingGasParticle != null)
        {
            sleepingGasParticle.gameObject.SetActive(true);
            sleepingGasParticle.Play();
        }

        if (sleepingGasAudio != null)
            sleepingGasAudio.Play();

        yield return new WaitForSeconds(1f);

        // 3. 구조 요원 기절
        rescuerAnimator.SetBool("IsSlumpForward", true);

        yield return new WaitForSeconds(2.5f);

        // 4. 페이드 아웃
        yield return StartCoroutine(Fade(1f));

        // 5. 수면 가스 제거
        if (sleepingGasParticle != null)
        {
            sleepingGasParticle.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            sleepingGasParticle.gameObject.SetActive(false);
        }

        if (sleepingGasAudio != null)
            sleepingGasAudio.Stop();

        // 6. 구조 요원과 플레이어 위치 조정
        Vector3 targetPosition = rescuer.position;
        targetPosition.y += 0.5f;
        player.position = targetPosition;
        player.rotation = Quaternion.Euler(0f, rescuer.eulerAngles.y, 0f);
        cameraController.SetCutSceneRotation(rescuer.rotation);

        float rescuerTargetX = -56f;
        Vector3 rescuerLocalPosition = rescuer.localPosition;
        rescuerLocalPosition.x = rescuerTargetX;
        rescuer.localPosition = rescuerLocalPosition;

        yield return new WaitForSeconds(0.5f);

        // 7. 페이드 인
        yield return StartCoroutine(Fade(0f));

        yield return new WaitForSeconds(0.5f);

        // 8. 오른쪽으로 고개를 돌려 구조 요원 확인
        Quaternion pilotForwardRotation = player.rotation;

        Quaternion secondLookRotation =
            pilotForwardRotation *
            Quaternion.Euler(0f, 35f, 0f);

        yield return StartCoroutine(
            RotatePlayerTo(secondLookRotation, 1f)
        );

        yield return new WaitForSeconds(1f);

        // 9. 다시 정면 바라보기
        yield return StartCoroutine(
            RotatePlayerTo(pilotForwardRotation, 0.8f)
        );

        yield return new WaitForSeconds(0.3f);

        // 10. 헬기 전진 및 페이드 아웃
        yield return StartCoroutine(HelicopterEscapeFlight());
    }

    /// <summary>
    /// 헬기를 탈취하여 앞으로 이동하면서 페이드 아웃
    /// </summary>
    private IEnumerator HelicopterEscapeFlight(EEndingType endingType = EEndingType.StunAndEscape)
    {
        Debug.Log("헬기 탈취 비행 시작");

        // 헬기의 수평 전진 방향
        Vector3 forwardDirection = player.forward;
        forwardDirection.y = 0f;
        forwardDirection.Normalize();

        Quaternion baseCameraRotation = player.rotation;

        float duration = 5f;
        float fadeDuration = 1f;
        float fadeStartTime = duration - fadeDuration;

        float elapsedTime = 0f;

        float startSpeed = 5f;
        float escapeSpeed = 30f;

        fadeCanvasGroup.gameObject.SetActive(true);
        fadeCanvasGroup.alpha = 0f;

        while (elapsedTime < duration)
        {
            float deltaTime = Mathf.Min(
                Time.deltaTime,
                duration - elapsedTime
            );

            elapsedTime += deltaTime;

            // 헬기 전진 - 부드러운 가속
            float progress = Mathf.Clamp01(
                elapsedTime / duration
            );

            float smoothProgress = Mathf.SmoothStep(
                0f, 1f, progress
            );

            float currentSpeed = Mathf.Lerp(
                startSpeed,
                escapeSpeed,
                smoothProgress
            );

            helicopter.transform.position +=
                forwardDirection * currentSpeed * deltaTime;

            // 카메라 진동
            float shakeAmount = 0.5f;
            float shakeSpeed = 12f;

            float pitchShake =
                Mathf.Sin(elapsedTime * shakeSpeed)
                * shakeAmount * 0.5f;

            float yawShake =
                Mathf.Sin(elapsedTime * shakeSpeed * 0.7f)
                * shakeAmount * 0.3f;

            float rollShake =
                Mathf.Sin(elapsedTime * shakeSpeed * 0.5f)
                * shakeAmount * 0.2f;

            Quaternion shakeRotation =
                baseCameraRotation *
                Quaternion.Euler(pitchShake, yawShake, rollShake);

            cameraController.SetCutSceneRotation(shakeRotation);

            // 페이드 아웃
            if (elapsedTime >= fadeStartTime)
            {
                float fadeT = Mathf.Clamp01(
                    (elapsedTime - fadeStartTime) / fadeDuration
                );

                fadeCanvasGroup.alpha = fadeT;
            }

            yield return null;
        }

        fadeCanvasGroup.alpha = 1f;

        cameraController.SetCutSceneRotation(baseCameraRotation);

        Debug.Log("헬기 탈취 비행 완료");

        // 엔딩별 도전과제 처리
        switch (endingType)
        {
            case EEndingType.StunAndEscape:
                Debug.Log("Game Over - 헬기 탈취 엔딩");
                // 헬기 탈취 업적 달성
                AchievementManager.UnlockAchievement(GameAchievementID.HELICOPTER_HIJACKED);
                break;
            case EEndingType.RevengeAtHQ:
                Debug.Log("Game Over - 악몽의 귀환");
                break;
        }

        // 전달받은 엔딩 타입으로 게임 종료
        GameManager.instance.GameClear(endingType);
    }
    #endregion

    #region 구조 요원 제거 컷씬
    /// <summary>
    /// 구조 요원 제거 및 후속 엔딩 선택지 표시
    /// </summary>
    public IEnumerator PlayKillRescuerSequence()
    {
        Debug.Log("구조 요원 제거 컷씬 시작");

        // 1. 오른쪽으로 고개를 돌려 구조 요원 바라보기
        Quaternion startRotation = cameraController.transform.rotation;

        Quaternion rescuerLookRotation =
            startRotation * Quaternion.Euler(0f, 35f, 0f);

        yield return StartCoroutine(
            RotatePlayerTo(rescuerLookRotation, 0.8f)
        );

        yield return new WaitForSeconds(0.3f);

        // 2. 괴물화 연출
        PlayerAbility playerAbility = PlayerManager.Instance.playerAbility;
        if (playerAbility != null)
        {
            Vector3 playerPosition = player.position;
            playerPosition.y -= 0.5f;
            player.position = playerPosition;
            playerAbility.TransformToMonster(true);
        }

        // 카메라 컨트롤러 비활성화
        cameraController.enabled = false;

        Transform cam = cameraController.transform;

        cam.position = cam.position
            - cam.forward * 0.4f
            + Vector3.up * 0.15f;

        yield return new WaitForSeconds(0.3f);

        // 3. 구조 요원 공격 연출
        monsterAnimator.SetTrigger("Attack");
        if (playerAudioSource != null && killAttackSound != null)
            playerAudioSource.PlayOneShot(killAttackSound); // 공격 소리 재생
        rescuerAnimator.SetBool("IsSlumpForward", true); //  구조 요원 기절

        yield return new WaitForSeconds(2.5f);

        yield return StartCoroutine(Fade(1f));

        // 카메라 컨트롤러 재활성화
        cameraController.enabled = true;

        // 4. 구조 요원 제거
        if (rescuer != null)
            rescuer.gameObject.SetActive(false);

        yield return new WaitForSeconds(1f);

        // 5. 플레이어를 조종석으로 이동
        Vector3 targetPosition = rescuer.position;
        player.position = targetPosition;
        player.rotation = Quaternion.Euler(0f, rescuer.eulerAngles.y, 0f);
        cameraController.SetCutSceneRotation(rescuer.rotation);

        yield return new WaitForSeconds(0.5f);

        // 6. 페이드 인
        yield return StartCoroutine(Fade(0f));

        yield return new WaitForSeconds(1f);

        // 7. 후속 선택지 표시
        ShowMutationEndingChoices();
    }
    #endregion

    #region 헬기에서 괴물화 후 선택지 표시
    /// <summary>
    /// 구조 요원 제거 이후 선택지 표시
    /// </summary>
    private void ShowMutationEndingChoices()
    {
        Debug.Log("괴물화 엔딩 선택지 표시");

        if (mutationChoicesUI != null)
            mutationChoicesUI.SetActive(true);

        GameManager.instance.SetCursorVisible(true);
    }
    #endregion

    #region 헬기 추락 및 심해로 사라지는 엔딩 컷씬
    /// <summary>
    /// 헬기 추락 및 심해로 사라지는 엔딩
    /// </summary>
    public IEnumerator PlayKillAndVanishEnding()
    {
        Debug.Log("헬기 추락 및 심해로 사라지는 엔딩 시작");

        GameManager.instance.SetCursorVisible(false);

        yield return StartCoroutine(Fade(1f));

        // 수중으로 플레이어 이동 및 잔해 활성화
        EnterUnderwaterAftermath();

        // 페이드 인
        yield return StartCoroutine(Fade(0f));

        yield return new WaitForSeconds(4f);

        // 고개를 아래로 돌리고 심해로 하강
        yield return StartCoroutine(VanishIntoDeepSea());

        // 구조 요원을 처리하고 헬기 추락 업적 달성
        AchievementManager.UnlockAchievement(GameAchievementID.VANISHED_WITHOUT_TRACE);

        GameManager.instance.GameClear(EEndingType.KillAndVanish);
    }

    /// <summary>
    /// 헬기 추락 이후 수중 시점으로 전환
    /// </summary>
    private void EnterUnderwaterAftermath()
    {
        // 수중 환경으로 복구
        DeepSeaAreaController.Instance.ApplyZoneEnvironment(SeaZone.DeepSea);

        Debug.Log(DeepSeaAreaController.Instance.CurrentZone);

        // 카메라 배경을 Solid Color로 변경
        playerCamera.clearFlags = CameraClearFlags.SolidColor;

        // 기존 심해 배경 색상 적용
        playerCamera.backgroundColor = new Color32(81, 86, 109, 255);

        // 환경 조명 갱신
        DynamicGI.UpdateEnvironment();

        RenderSettings.fog = true;
        Camera.main.GetComponent<UnderwaterCameraController>().cameraLight.enabled = true;

        // 플레이어를 헬기의 자식에서 분리
        player.SetParent(null, true);

        // 수중 시작 위치로 이동
        player.position = underwaterStartPoint.position;
        float yaw = underwaterStartPoint.eulerAngles.y;
        player.rotation = Quaternion.Euler(25f, yaw, 0f);
        cameraController.SetCutSceneRotation(Quaternion.Euler(-70f, yaw, 0f));

        // 헬기 오브젝트 비활성화
        helicopter.SetActive(false);

        // 헬기 잔해 활성화
        if (helicopterWreckage != null)
            helicopterWreckage.SetActive(true);

        // 구조 요원 옷 활성화
        if (rescuerClothes != null)
            rescuerClothes.SetActive(true);
    }

    /// <summary>
    /// 시선을 아래로 돌리고 심해로 사라지는 연출
    /// </summary>
    private IEnumerator VanishIntoDeepSea()
    {
        Debug.Log("심해로 사라지는 연출 시작");

        Quaternion startRotation = cameraController.transform.rotation;

        // 아래쪽을 바라보는 회전값
        Quaternion targetRotation = Quaternion.Euler(70f, startRotation.eulerAngles.y, 0f);

        float lookDownDuration = 4f;
        float elapsed = 0f;

        // 고개를 천천히 아래로 돌리기
        while (elapsed < lookDownDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / lookDownDuration)
            );

            cameraController.SetCutSceneRotation(
                Quaternion.Slerp(startRotation, targetRotation, t)
            );

            yield return null;
        }

        cameraController.SetCutSceneRotation(targetRotation);

        yield return new WaitForSeconds(0.5f);

        // 심해 하강 목표 위치
        Vector3 startPosition = player.position;

        Vector3 targetPosition =
            startPosition + Vector3.down * 25f;

        elapsed = 0f;

        float diveDuration = 3f;
        float fadeDuration = 1f;
        float fadeStartTime = diveDuration - fadeDuration;

        fadeCanvasGroup.gameObject.SetActive(true);
        fadeCanvasGroup.alpha = 0f;

        // 심해로 하강
        while (elapsed < diveDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / diveDuration);

            // 처음에는 천천히, 이후 점점 빠르게 하강
            float smoothT = t * t;

            player.position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothT
            );

            // 수영에 따른 미세한 카메라 흔들림
            float pitchShake =
                Mathf.Sin(elapsed * 3f) * 0.5f;

            float rollShake =
                Mathf.Sin(elapsed * 2f) * 0.8f;

            cameraController.SetCutSceneRotation(
                targetRotation *
                Quaternion.Euler(
                    pitchShake,
                    0f,
                    rollShake
                )
            );

            // 마지막 2초 동안 페이드 아웃
            if (elapsed >= fadeStartTime)
            {
                fadeCanvasGroup.alpha = Mathf.Clamp01(
                    (elapsed - fadeStartTime) / fadeDuration
                );
            }

            yield return null;
        }

        player.position = targetPosition;
        fadeCanvasGroup.alpha = 1f;

        yield return new WaitForSeconds(1f);

        Debug.Log("심해로 사라지는 연출 완료");
    }
    #endregion

    #region 악몽의 귀환 엔딩 컷씬
    /// <summary>
    /// 복수를 위해 헬기를 조종하여 본부로 향하는 엔딩
    /// </summary>
    public IEnumerator PlayRevengeAtHQEnding()
    {
        Debug.Log("악몽의 귀환 엔딩 시작");

        GameManager.instance.SetCursorVisible(false);

        // 인간으로 다시 변신
        PlayerAbility playerAbility = PlayerManager.Instance.playerAbility;
        if (playerAbility != null)
        {
            Vector3 playerPosition = player.position;
            playerPosition.y += 0.5f;
            player.position = playerPosition;
            playerAbility.TransformOff();
        }

        yield return StartCoroutine(HelicopterEscapeFlight(EEndingType.RevengeAtHQ));
    }
    #endregion
}
