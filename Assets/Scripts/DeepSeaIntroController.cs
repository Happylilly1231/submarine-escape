using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class DeepSeaIntroController : MonoBehaviour
{
    [Header("카메라")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Transform cameraStartPoint;
    [SerializeField] private Transform cameraEndPoint;
    [SerializeField] private Transform lookStartPoint;
    [SerializeField] private Transform lookEndPoint;

    [Header("카메라 설정")]
    [SerializeField] private float cameraFOV = 42.4f;
    [SerializeField] private float cameraMoveDuration = 6.5f;

    [Header("수중 카메라 부유 효과")]
    [SerializeField] private float floatingHeight = 0.15f;
    [SerializeField] private float floatingSpeed = 1.2f;
    [SerializeField] private float floatingRotation = 0.2f;

    [Header("페이드 설정")]
    [SerializeField] private Image fadeImage;
    [SerializeField] private float initialBlackDuration = 2.5f;
    [SerializeField] private float fadeInDuration = 2.2f;
    [SerializeField] private float fadeOutDuration = 0f;
    [SerializeField] private float silenceDuration = 1f;

    [Header("사운드")]
    [SerializeField] private AudioSource ambienceAudioSource;
    [SerializeField] private AudioSource sonarAudioSource;
    [SerializeField] private AudioSource monsterAudioSource;
    [SerializeField] private AudioSource emergencyAlarmAudioSource;

    private Sequence _introSequence;

    private void Awake()
    {
        // 완전한 암전 상태로 시작
        fadeImage.color = Color.black;

        // 카메라 초기 설정
        mainCamera.fieldOfView = cameraFOV;
        UpdateCamera(0f);
    }

    private void OnDestroy()
    {
        _introSequence?.Kill();
    }

    private void Start()
    {
        PlayIntroSequence();
    }

    private void PlayIntroSequence()
    {
        // 심해 환경음 재생
        ambienceAudioSource.Play();

        // 소나 탐지음 재생
        sonarAudioSource.Play();

        _introSequence = DOTween.Sequence();
        _introSequence.SetUpdate(true);

        // 1. 완전한 암전 상태 유지
        _introSequence.AppendInterval(initialBlackDuration);

        // 2. 페이드인
        _introSequence.Append(fadeImage.DOFade(0f, fadeInDuration).SetEase(Ease.InOutSine));

        // 3. 페이드인과 동시에 카메라 이동
        _introSequence.Join(DOVirtual.Float(0f, 1f, cameraMoveDuration, UpdateCamera).SetEase(Ease.Linear));

        // 4. 카메라 정지 및 소나 중단
        _introSequence.AppendCallback(() =>
        {
            sonarAudioSource.Stop();
        });

        // 5. 심해 환경음만 들리는 구간
        _introSequence.AppendInterval(0.3f);

        // 6. 괴물 울음소리 재생
        _introSequence.AppendCallback(() =>
        {
            monsterAudioSource.Play();
        });

        // 7. 괴물 소리 유지
        _introSequence.AppendInterval(3.5f);

        // 8. 급격한 암전
        _introSequence.Append(
            fadeImage.DOFade(1f, fadeOutDuration).SetEase(Ease.InQuad)
        );

        // 9. 모든 사운드 중단
        _introSequence.AppendCallback(() =>
        {
            StopAllSounds();
        });

        _introSequence.AppendInterval(0.3f);

        // 10. 비상 경보음 재생
        _introSequence.AppendCallback(() =>
        {
            emergencyAlarmAudioSource.Play();
        });

        _introSequence.AppendInterval(4.5f);

        // 11. 비상 경보음 중단
        _introSequence.AppendCallback(() =>
        {
            emergencyAlarmAudioSource.Stop();
        });

        _introSequence.OnComplete(() =>
        {
            Debug.Log("심해 인트로 컷씬 종료");

            GameManager.instance.EndPrologue();
        });
    }

    /// <summary>
    /// 카메라 위치 및 바라보는 방향 갱신
    /// </summary>
    private void UpdateCamera(float progress)
    {
        float t = CalculateCameraProgress(progress);

        // 카메라 위치 이동
        Vector3 cameraPosition = Vector3.Lerp(cameraStartPoint.position, cameraEndPoint.position, t);

        // 카메라가 바라보는 위치 이동
        Vector3 lookPosition = Vector3.Lerp(lookStartPoint.position, lookEndPoint.position, t);

        float elapsedTime = progress * cameraMoveDuration;

        // 시작과 종료 지점에서 부유 효과가 자연스럽게 사라지도록 설정
        float weight = Mathf.Pow(Mathf.Sin(progress * Mathf.PI), 2f);

        // 미세한 상하 부유
        float floatingY = Mathf.Sin(elapsedTime * floatingSpeed) * floatingHeight * weight;

        cameraPosition.y += floatingY;

        // 카메라 위치 적용
        mainCamera.transform.position = cameraPosition;

        // 바라보는 방향 설정
        mainCamera.transform.LookAt(lookPosition, Vector3.up);

        // 미세한 좌우 기울기
        float roll = Mathf.Sin(elapsedTime * floatingSpeed * 0.7f) * floatingRotation * weight;

        mainCamera.transform.Rotate(0f, 0f, roll, Space.Self);
    }

    /// <summary>
    /// 기존 인트로 시안에 사용한 카메라 감속 계산식
    /// </summary>
    private float CalculateCameraProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);

        const float decelerationStart = 0.85f;
        const float decelerationDuration = 0.15f;

        if (progress < decelerationStart)
        {
            return progress / 0.925f;
        }

        float remaining = (1f - progress) / decelerationDuration;

        return (decelerationStart + decelerationDuration * (1f - remaining * remaining) * 0.5f) / 0.925f;
    }

    private void StopAllSounds()
    {
        ambienceAudioSource.Stop();
        sonarAudioSource.Stop();
        monsterAudioSource.Stop();
    }

    // Scene 뷰에서 카메라 이동 경로 확인
    private void OnDrawGizmos()
    {
        if (cameraStartPoint == null || cameraEndPoint == null ||
            lookStartPoint == null || lookEndPoint == null)
            return;

        // 카메라 이동 경로
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(cameraStartPoint.position, cameraEndPoint.position);

        // 시선 이동 경로
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(lookStartPoint.position, lookEndPoint.position);

        // 시작 시선
        Gizmos.color = Color.green;
        Gizmos.DrawLine(cameraStartPoint.position, lookStartPoint.position);

        // 종료 시선
        Gizmos.color = Color.red;
        Gizmos.DrawLine(cameraEndPoint.position, lookEndPoint.position);
    }
}