using UnityEngine;
using DG.Tweening;

public class SubmarineBeaconLight : MonoBehaviour
{
    [Header("경광등 참조")]
    [SerializeField] private Light beaconLight;
    [SerializeField] private Renderer glowRenderer;
    [SerializeField] private Camera mainCamera;

    [Header("발광 설정")]
    [SerializeField] private float minIntensity = 0f;
    [SerializeField] private float maxIntensity = 3f;
    [SerializeField] private float glowStrength = 1f;

    [Header("점멸 설정")]
    [SerializeField] private float blinkInterval = 2.5f;
    [SerializeField] private float fadeInDuration = 0.12f;
    [SerializeField] private float fadeOutDuration = 0.35f;

    private MaterialPropertyBlock _propertyBlock;
    private Sequence _blinkSequence;

    private static readonly int PulseID = Shader.PropertyToID("_Pulse");

    private static readonly int GainID = Shader.PropertyToID("_Gain");

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (mainCamera == null)
            mainCamera = Camera.main;

        SetBrightness(0f);
    }

    private void Start()
    {
        StartBlink();
    }

    private void LateUpdate()
    {
        // 카메라가 이동하더라도 항상 카메라를 향하도록 설정
        if (mainCamera != null)
        {
            glowRenderer.transform.rotation = mainCamera.transform.rotation;
        }
    }

    /// <summary>
    /// 경광등 점멸 시작
    /// </summary>
    public void StartBlink()
    {
        _blinkSequence?.Kill();

        glowRenderer.enabled = true;
        beaconLight.enabled = true;

        SetBrightness(0f);

        _blinkSequence = DOTween.Sequence();
        _blinkSequence.SetUpdate(true);

        // 빠르게 밝아짐
        _blinkSequence.Append(
            DOVirtual.Float(
                0f,
                1f,
                fadeInDuration,
                SetBrightness
            ).SetEase(Ease.OutQuad)
        );

        // 서서히 어두워짐
        _blinkSequence.Append(
            DOVirtual.Float(
                1f,
                0f,
                fadeOutDuration,
                SetBrightness
            ).SetEase(Ease.OutSine)
        );

        // 다음 점멸까지 대기
        float waitTime = Mathf.Max(
            0f,
            blinkInterval - fadeInDuration - fadeOutDuration
        );

        _blinkSequence.AppendInterval(waitTime);

        // 무한 반복
        _blinkSequence.SetLoops(-1, LoopType.Restart);
    }

    /// <summary>
    /// 실제 조명과 발광 셰이더 밝기 조절
    /// </summary>
    private void SetBrightness(float value)
    {
        beaconLight.intensity = Mathf.Lerp(
            minIntensity,
            maxIntensity,
            value
        );

        glowRenderer.GetPropertyBlock(_propertyBlock);

        _propertyBlock.SetFloat(PulseID, value);
        _propertyBlock.SetFloat(GainID, glowStrength);

        glowRenderer.SetPropertyBlock(_propertyBlock);
    }

    /// <summary>
    /// 경광등 완전히 끄기
    /// </summary>
    public void StopBlink()
    {
        _blinkSequence?.Kill();

        beaconLight.intensity = 0f;
        beaconLight.enabled = false;
        glowRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        _blinkSequence?.Kill();
    }
}