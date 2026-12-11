using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class NoHelicopterEndingCutscene : MonoBehaviour
{
    public static NoHelicopterEndingCutscene Instance { get; private set; }

    [Header("Camera")]
    [SerializeField] private DeepSeaCameraController cameraController;

    [Header("Player")]
    [SerializeField] private DeepSeaPlayerMove playerMove;
    [SerializeField] private Transform monsterHandsTransform; // 괴물 양손 트랜스폼

    [Header("Look Around")]
    [SerializeField] private float lookUpAngle = 10f; // 위를 바라보는 각도
    [SerializeField] private float lookAroundAngle = 45f; // 좌우 탐색 각도

    [Header("Hypothermia Ending")]
    [SerializeField] private Image breathFogImg; // 입김 이미지
    [SerializeField] private float hypothermiaDuration = 5f; // 저체온증 연출 시간
    [SerializeField] private float sinkingDuration = 4f; // 침몰 시간
    [SerializeField] private float sinkingDepth = 4f; // 침몰 깊이
    [SerializeField] private float maxColdShake = 2.5f; // 최대 카메라 떨림


    [Header("Fade")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private Image mutationVignetteImg;

    [Header("UI")]
    [SerializeField] private GameObject statUI;
    [SerializeField] private GameObject abilityUI;

    private Sequence _breathFogSequence;
    private Coroutine _breathFogCoroutine;
    private bool _isCutscenePlaying;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void StartCutScene()
    {
        if (_isCutscenePlaying) return;
        _isCutscenePlaying = true;

        Debug.Log("헬기 미도착 엔딩 컷씬");

        DeepSeaInventoryManager.Instance.UnselectSlot(); // 슬롯 장착 해제

        InputManager.instance.DisableAllInputs(); // 모든 인풋 비활성화

        // HUD 비활성화
        DeepSeaUIManager.Instance?.gameObject.SetActive(false);

        if (GameManager.instance.IsAbilityActive)
        {
            statUI.SetActive(false);
            abilityUI.SetActive(false);
        }

        playerMove.PrepareCutscene(); // 플레이어 컷씬 모드 활성화

        // 카메라 입력 막기
        cameraController.SetInputEnabled(false);
        cameraController.IsInCutScene = true;

        // 공통 컷씬 시작
        StartCoroutine(StartSequence());
    }

    /// <summary>
    /// 헬기 미도착 컷씬 시퀀스
    /// <para> 1. 주위를 둘러보며 헬기 탐색 </para>
    /// <para> 2. 플레이 모드에 따른 엔딩 분기 </para>
    /// <para> 3. 화면 페이드 아웃 </para>
    /// </summary>
    private IEnumerator StartSequence()
    {
        // 좌우 둘러보기
        yield return StartCoroutine(LookAroundForHelicopter());

        EEndingType endingType;

        // 능력 사용 플레이
        if (GameManager.instance.IsAbilityActive)
        {
            yield return StartCoroutine(MutatePlayer());

            endingType = EEndingType.DeepSeaMutation;
        }
        // 일반 플레이
        else
        {
            yield return StartCoroutine(HypothermiaSequence());

            endingType = EEndingType.NoRescue;
        }

        // 화면 암전
        yield return StartCoroutine(Fade(1f));

        Debug.Log($"헬기 미도착 엔딩 완료 : {endingType}");

        GameManager.instance.GameOver(endingType);
    }

    /// <summary>
    /// 플레이어와 카메라를 특정 방향으로 회전시키고 완료될 때까지 대기
    /// </summary>
    private IEnumerator RotateCameraTo(Quaternion targetRotation, float duration)
    {
        if (cameraController == null) yield break;

        Quaternion startRotation = cameraController.transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

            Quaternion currentRot = Quaternion.Slerp(startRotation, targetRotation, t);
            cameraController.SetCutSceneRotation(currentRot);

            yield return null;
        }

        cameraController.SetCutSceneRotation(targetRotation);
    }

    /// <summary>
    /// 하늘을 올려다보며 좌우로 헬기를 찾는 연출
    /// </summary>
    private IEnumerator LookAroundForHelicopter()
    {
        Debug.Log("주변 둘러보기 시작");

        // 플레이어의 현재 수평 방향 가져오기
        float playerYaw = playerMove.transform.eulerAngles.y;

        // 정면: 수평에서 약간 위를 바라보도록 설정
        Quaternion frontRotation = Quaternion.Euler(
            -lookUpAngle,
            playerYaw,
            0f
        );

        // 오른쪽 방향
        Quaternion rightRotation = Quaternion.Euler(
            -lookUpAngle,
            playerYaw + lookAroundAngle,
            0f
        );

        // 왼쪽 방향
        Quaternion leftRotation = Quaternion.Euler(
            -lookUpAngle,
            playerYaw - lookAroundAngle,
            0f
        );

        // 1. 기존 시선에서 정면으로 이동
        yield return StartCoroutine(RotateCameraTo(frontRotation, 0.7f));

        yield return new WaitForSeconds(0.2f);

        // 2. 오른쪽 둘러보기
        yield return StartCoroutine(RotateCameraTo(rightRotation, 2f));
        yield return new WaitForSeconds(0.4f);

        // 3. 왼쪽 둘러보기
        yield return StartCoroutine(RotateCameraTo(leftRotation, 3f));
        yield return new WaitForSeconds(0.4f);

        // 4. 정면으로 복귀
        yield return StartCoroutine(RotateCameraTo(frontRotation, 1.5f));
        yield return new WaitForSeconds(0.4f);

        Debug.Log("주변 둘러보기 완료");
    }

    /// <summary>
    /// 능력 플레이 헬기 미도착 시 완전 괴물화 엔딩
    /// </summary>
    private IEnumerator MutatePlayer()
    {
        Debug.Log("괴물화 변이 시작");

        if (monsterHandsTransform != null)
        {
            monsterHandsTransform.gameObject.SetActive(true);
            monsterHandsTransform.DOLocalMoveY(-1.286f, 3f).SetEase(Ease.InSine);
        }

        Quaternion baseRotation = cameraController.transform.rotation;
        Quaternion dropRotation = baseRotation * Quaternion.Euler(35f, 0f, 12f);

        mutationVignetteImg.gameObject.SetActive(true);

        float mutationDuration = 2.5f;
        float elapsedTime = 0f;

        while (elapsedTime < mutationDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / mutationDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Quaternion currentBaseRot = Quaternion.Slerp(baseRotation, dropRotation, smoothT);

            float shakeAmount = Mathf.Lerp(0.5f, 4.0f, t);
            float shakeSpeed = 22f;

            float pitchShake = Mathf.Sin(elapsedTime * shakeSpeed) * shakeAmount;
            float yawShake = Mathf.Cos(elapsedTime * shakeSpeed * 0.85f) * shakeAmount * 0.7f;
            float rollShake = Mathf.Sin(elapsedTime * shakeSpeed * 1.1f) * shakeAmount * 0.5f;

            Quaternion shakeRotation = currentBaseRot * Quaternion.Euler(pitchShake, yawShake, rollShake);
            cameraController.SetCutSceneRotation(shakeRotation);

            // 괴물화 화면 오버레이가 연결되어 있다면 알파값 증가
            if (mutationVignetteImg != null)
            {
                Color c = mutationVignetteImg.color;
                c.a = Mathf.Lerp(0f, 0.8f, t);
                mutationVignetteImg.color = c;
            }

            yield return null;
        }

        Debug.Log("괴물화 변이 완료");
    }

    /// <summary>
    /// 일반 플레이 헬기 미도착 시 저체온증 엔딩
    /// </summary>
    private IEnumerator HypothermiaSequence()
    {
        Debug.Log("저체온증 엔딩 시작");

        // 1. 추위 및 의식 저하 연출
        yield return StartCoroutine(HypothermiaEffect());

        // 2. 바닷속으로 가라앉는 연출
        yield return StartCoroutine(SinkIntoDeepSea());

        Debug.Log("저체온증 엔딩 완료");
    }

    /// <summary>
    /// 저체온증으로 인한 신체 떨림 및 의식 저하
    /// </summary>
    private IEnumerator HypothermiaEffect()
    {
        Debug.Log("저체온증 진행");

        // 입김 반복 효과 시작
        if (breathFogImg != null)
        {
            _breathFogCoroutine = StartCoroutine(EndingBreathFogLoop());
        }

        Quaternion baseRotation = cameraController.transform.rotation;

        // 의식을 잃으면서 고개가 아래쪽, 옆쪽으로 기울어짐
        Quaternion targetRotation =
            baseRotation * Quaternion.Euler(15f, 0f, 15f);

        float elapsedTime = 0f;

        while (elapsedTime < hypothermiaDuration)
        {
            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsedTime / hypothermiaDuration
            );

            // 후반부부터 고개가 서서히 기울어짐
            float rotationT = Mathf.InverseLerp(0.3f, 1f, t);
            rotationT = Mathf.SmoothStep(0f, 1f, rotationT);

            Quaternion currentRotation = Quaternion.Slerp(
                baseRotation,
                targetRotation,
                rotationT
            );

            float shakeAmount;

            // 초반에는 추위로 인해 떨림 증가
            if (t < 0.4f)
            {
                shakeAmount = Mathf.Lerp(
                    0.3f,
                    maxColdShake,
                    t / 0.4f
                );
            }
            // 후반에는 의식을 잃으면서 떨림 감소
            else
            {
                shakeAmount = Mathf.Lerp(
                    maxColdShake,
                    0f,
                    (t - 0.4f) / 0.6f
                );
            }

            float shakeSpeed = 18f;

            // 불규칙한 신체 떨림
            float pitchShake =
                (Mathf.PerlinNoise(elapsedTime * shakeSpeed, 0f)
                - 0.5f) * 2f * shakeAmount;

            float yawShake =
                (Mathf.PerlinNoise(0f, elapsedTime * shakeSpeed)
                - 0.5f) * 2f * shakeAmount * 0.5f;

            float rollShake =
                (Mathf.PerlinNoise(elapsedTime * shakeSpeed, 10f)
                - 0.5f) * 2f * shakeAmount * 0.7f;

            Quaternion shakeRotation =
                currentRotation *
                Quaternion.Euler(pitchShake, yawShake, rollShake);

            cameraController.SetCutSceneRotation(shakeRotation);

            yield return null;
        }

        cameraController.SetCutSceneRotation(targetRotation);

        // 의식을 잃으면 입김 연출 종료
        StopEndingBreathFog();

        Debug.Log("플레이어 의식 저하 완료");
    }

    /// <summary>
    /// 의식을 잃은 플레이어가 수면 아래로 가라앉는 연출
    /// </summary>
    private IEnumerator SinkIntoDeepSea()
    {
        Debug.Log("플레이어 침몰 시작");

        Vector3 targetPosition =
            playerMove.transform.position + Vector3.down * sinkingDepth;

        Quaternion startRotation =
            cameraController.transform.rotation;

        // 가라앉으면서 수면을 바라보도록 회전
        Quaternion targetRotation =
            startRotation * Quaternion.Euler(-40f, 0f, 10f);

        bool isMoveComplete = false;

        playerMove.MoveToLocationForCutscene(
            targetPosition,
            sinkingDuration,
            () => isMoveComplete = true
        );

        float elapsedTime = 0f;

        // Fade Canvas 활성화
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.gameObject.SetActive(true);
            fadeCanvasGroup.alpha = 0f;
        }

        while (elapsedTime < sinkingDuration)
        {
            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsedTime / sinkingDuration
            );

            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            // 카메라가 서서히 위쪽을 바라봄
            Quaternion currentRotation = Quaternion.Slerp(
                startRotation,
                targetRotation,
                smoothT
            );

            cameraController.SetCutSceneRotation(currentRotation);

            // 침몰 후반부부터 화면 암전
            if (fadeCanvasGroup != null)
            {
                float fadeT = Mathf.InverseLerp(0.5f, 1f, t);

                fadeCanvasGroup.alpha = Mathf.Lerp(
                    0f,
                    0.9f,
                    fadeT
                );
            }

            yield return null;
        }

        // 이동 완료 대기
        float waitTime = 0f;

        while (!isMoveComplete && waitTime < 0.5f)
        {
            waitTime += Time.deltaTime;
            yield return null;
        }

        cameraController.SetCutSceneRotation(targetRotation);

        Debug.Log("플레이어 침몰 완료");
    }

    /// <summary>
    /// 화면 페이드
    /// </summary>
    private IEnumerator Fade(float targetAlpha)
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
    }

    /// <summary>
    /// 저체온증 엔딩 입김 반복 연출
    /// </summary>
    private IEnumerator EndingBreathFogLoop()
    {
        while (true)
        {
            PlayEndingBreathFog();

            yield return _breathFogSequence.WaitForCompletion();

            yield return new WaitForSeconds(
                Random.Range(0.2f, 0.5f)
            );
        }
    }

    /// <summary>
    /// 엔딩 입김 생성
    /// </summary>
    private void PlayEndingBreathFog()
    {
        _breathFogSequence?.Kill();
        breathFogImg.DOKill();

        RectTransform rect = breathFogImg.rectTransform;

        breathFogImg.gameObject.SetActive(true);

        Color color = breathFogImg.color;
        color.a = 0f;
        breathFogImg.color = color;

        // 랜덤 투명도 및 크기
        float alpha = Random.Range(0.45f, 0.75f);
        float scale = Random.Range(0.8f, 1.2f);

        // 중앙 하단에서 랜덤 생성
        Vector2 startPosition = new Vector2(
            Random.Range(-150f, 150f),
            Random.Range(-150f, -50f)
        );

        rect.anchoredPosition = startPosition;
        rect.localScale = Vector3.one * scale;

        float duration = Random.Range(1.4f, 1.8f);

        _breathFogSequence = DOTween.Sequence();

        // 입김 생성
        _breathFogSequence.Append(
            breathFogImg.DOFade(alpha, duration * 0.3f)
                .SetEase(Ease.OutSine)
        );

        // 입김 소멸
        _breathFogSequence.Append(
            breathFogImg.DOFade(0f, duration * 0.7f)
                .SetEase(Ease.InOutSine)
        );

        // 입김 확산
        _breathFogSequence.Insert(
            0f,
            rect.DOScale(scale * 1.4f, duration)
                .SetEase(Ease.OutSine)
        );

        // 입김 상승
        _breathFogSequence.Insert(
            0f,
            rect.DOAnchorPos(
                startPosition + new Vector2(
                    Random.Range(-30f, 30f),
                    70f
                ),
                duration
            ).SetEase(Ease.OutSine)
        );
    }

    /// <summary>
    /// 엔딩 입김 효과 종료
    /// </summary>
    private void StopEndingBreathFog()
    {
        if (_breathFogCoroutine != null)
        {
            StopCoroutine(_breathFogCoroutine);
            _breathFogCoroutine = null;
        }

        _breathFogSequence?.Kill();
        _breathFogSequence = null;

        if (breathFogImg != null)
        {
            breathFogImg.DOKill();
            breathFogImg.DOFade(0f, 0.7f);
        }
    }

    private void OnDestroy()
    {
        _breathFogSequence?.Kill();

        if (breathFogImg != null)
            breathFogImg.DOKill();

        if (Instance == this)
            Instance = null;
    }
}
