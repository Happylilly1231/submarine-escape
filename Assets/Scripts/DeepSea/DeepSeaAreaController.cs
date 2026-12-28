using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public enum SeaZone { DeepSea, ShallowSea, Surface }

public class DeepSeaAreaController : MonoBehaviour
{
    [Header("=== References ===")]
    [Header("Environment")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Material surfaceSkybox;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private AudioReverbFilter audioReverbFilter;
    [SerializeField] private AudioLowPassFilter lowPassFilter;
    [SerializeField] private UnderwaterPlayerMove underwaterPlayerMove;
    [SerializeField] private DeepSeaPlayerMove deepSeaPlayerMove;
    [SerializeField] private UnderwaterCameraController underwaterCameraController;
    [SerializeField] private DeepSeaCameraController deepSeaCameraController;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioSource waveAudioSource;
    [SerializeField] private AudioLowPassFilter waveAudiolowPassFilter;
    [SerializeField] private DeepSeaMonsterController monsterController;

    [Header("=== 1. Boundary Settings (XZ Circle) ===")]
    [SerializeField] private Vector3 mapCenter = Vector3.zero; // 원형 맵의 중심점
    [SerializeField] private float maxRadius = 250f;            // 플레이 가능 최대 반경

    [Header("=== 2. Depth Y Level Settings ===")]
    [SerializeField] private float shallowSeaY = 500f; // 이 Y값 이상이면 얕은 바다 Volume 적용
    [SerializeField] private float surfaceY = 650f;    // 수면 Y값 (더 이상 위로 못 올라감)
    [SerializeField] private float bottomY = -50f;    // 이 아래로 못 내려감
    public float MaxDepthY { get; private set; } = 700f;

    [Header("=== 3. Post Process Volumes ===")]
    [SerializeField] private Volume deepSeaVolume;    // 심해 볼륨 (흑백/어두움)
    [SerializeField] private Volume shallowSeaVolume; // 얕은 바다 볼륨 (푸른빛)
    [SerializeField] private Volume surfaceVolume;    // 수면 밖/공기 볼륨

    [Header("=== 4. Audio Reverb Presets ===")]
    // 심해: Underwater/Cave 느낌 (울림 심함)
    [SerializeField] private AudioReverbPreset deepSeaReverb = AudioReverbPreset.Underwater;
    // 얕은 바다: 적당한 울림
    [SerializeField] private AudioReverbPreset shallowSeaReverb = AudioReverbPreset.Room;
    // 수면 밖: 울림 없음
    [SerializeField] private AudioReverbPreset surfaceReverb = AudioReverbPreset.Off;

    [Header("=== Particle Systems ===")]
    [SerializeField] private ParticleSystem floatingParticles; // 메인 카메라 하위 부유물 파티클

    [Header("=== References ===")]
    [SerializeField] private DeepSeaPlayerMove playerMove;
    private HelicopterController _helicopterController;

    public float SurfaceY => surfaceY;
    public float BottomY => bottomY;

    private SeaZone _currentZone = SeaZone.DeepSea;
    public SeaZone CurrentZone => _currentZone;

    private bool _hasTriggeredNoHelicopterEnding;

    public event Action<SeaZone> OnCurrentSeaZoneChanged;

    private bool _isRestoringSurface;
    private bool _hasSavedDeepSeaEscape;

    public static DeepSeaAreaController Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;

            _helicopterController = FindAnyObjectByType<HelicopterController>();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
        }

        if (audioReverbFilter == null && Camera.main != null)
        {
            audioReverbFilter = Camera.main.GetComponent<AudioReverbFilter>();
            if (audioReverbFilter == null)
            {
                audioReverbFilter = Camera.main.gameObject.AddComponent<AudioReverbFilter>();
            }
        }

        // 심해 탈출 로드 시 SaveHandler에서 수면 환경 적용
        if (SavePointManager.Instance != null && SavePointManager.Instance.IsDeepSeaEscapeLoad)
        {
            audioSource.Stop(); // 심해 환경음 재생 방지
            return;
        }

        // 일반 플레이 및 잠수함 탈출 세이브 포인트 로드 시 심해 환경음 재생
        audioSource.Play();

        // 게임 시작 시 현재 위치 기반으로 즉시 환경 설정 적용
        UpdateZoneState(true);
    }

    private void Update()
    {
        if (waveAudioSource.isPlaying)
        {
            float heightAboveSea = Mathf.Max(0f, playerTransform.position.y - surfaceY);
            float t = Mathf.InverseLerp(0f, 20f, heightAboveSea); // 0(수면) ~ 1(최대 고도)
            waveAudioSource.volume = Mathf.Lerp(1f, 0f, t);
            waveAudiolowPassFilter.cutoffFrequency = Mathf.Lerp(22000f, 800f, t);
        }
    }

    private void LateUpdate()
    {
        if (playerTransform == null) return;

        // 심해 탈출 로드 시 SaveHandler에서 수면 환경 적용
        if (SavePointManager.Instance != null &&
            SavePointManager.Instance.IsDeepSeaEscapeLoad)
        {
            return;
        }

        ClampPlayerPosition();
        CheckDepthAndSwitchEnvironment();
    }

    private void OnDisable()
    {
        audioSource.Stop();
        waveAudioSource.Stop();
    }

    // 초기화 및 실시간 영역 체크용 메소드
    private void UpdateZoneState(bool forceUpdate = false)
    {
        if (playerTransform == null) return;

        float playerY = playerTransform.position.y;
        SeaZone newZone;

        if (playerY >= surfaceY)
        {
            newZone = SeaZone.Surface;
        }
        else if (playerY >= shallowSeaY)
        {
            newZone = SeaZone.ShallowSea;
        }
        else
        {
            newZone = SeaZone.DeepSea;
        }

        if (forceUpdate || newZone != _currentZone)
        {
            _currentZone = newZone;
            OnCurrentSeaZoneChanged?.Invoke(_currentZone);
            ApplyZoneEnvironment(_currentZone);
        }
    }

    // 1. 원형 경계 제한 및 수면 위 상승 제한
    private void ClampPlayerPosition()
    {
        if (playerMove.IsCutsceneMoving) return; // 연출 이동 중에는 위치 제한 적용하지 않음
        Vector3 pos = playerTransform.position;

        // XZ 원형 범위 제한
        Vector2 currentXZ = new Vector2(pos.x - mapCenter.x, pos.z - mapCenter.z);
        if (currentXZ.sqrMagnitude > maxRadius * maxRadius)
        {
            currentXZ = currentXZ.normalized * maxRadius;
            pos.x = mapCenter.x + currentXZ.x;
            pos.z = mapCenter.z + currentXZ.y;
        }

        // Y축 수면 및 바닥 제한 (-50 ~ 650 범위 고정)
        pos.y = Mathf.Clamp(pos.y, bottomY, surfaceY);

        playerTransform.position = pos;
    }

    // 2. 프레임별 수심 체크
    private void CheckDepthAndSwitchEnvironment()
    {
        UpdateZoneState(false);
    }

    public void ApplyZoneEnvironment(SeaZone zone)
    {
        // Volume Weight 조절 (1: 활성, 0: 비활성)
        if (deepSeaVolume != null) deepSeaVolume.weight = (zone == SeaZone.DeepSea) ? 1f : 0f;
        if (shallowSeaVolume != null) shallowSeaVolume.weight = (zone == SeaZone.ShallowSea) ? 1f : 0f;
        if (surfaceVolume != null) surfaceVolume.weight = (zone == SeaZone.Surface) ? 1f : 0f;

        // 사운드 리버브 설정
        if (audioReverbFilter != null)
        {
            switch (zone)
            {
                case SeaZone.DeepSea:
                    audioReverbFilter.reverbPreset = deepSeaReverb;
                    break;
                case SeaZone.ShallowSea:
                    audioReverbFilter.reverbPreset = shallowSeaReverb;
                    break;
                case SeaZone.Surface:
                    audioReverbFilter.reverbPreset = surfaceReverb;
                    break;
            }
        }

        // ApplyZoneEnvironment 내부
        if (lowPassFilter != null)
        {
            switch (zone)
            {
                case SeaZone.DeepSea:
                    lowPassFilter.enabled = true;
                    lowPassFilter.cutoffFrequency = 1000f; // 먹먹함 강함
                    break;
                case SeaZone.ShallowSea:
                    lowPassFilter.enabled = true;
                    lowPassFilter.cutoffFrequency = 3500f; // 약간 먹먹함
                    break;
                case SeaZone.Surface:
                    lowPassFilter.enabled = false; // 선명한 원음
                    break;
            }
        }

        // 수면 도달 시
        if (zone == SeaZone.Surface)
        {
            // 파도 소리 재생
            waveAudioSource.Play();

            // 카메라 배경을 Skybox로 변경
            playerCamera.clearFlags = CameraClearFlags.Skybox;

            // 수면 전용 Skybox 적용
            RenderSettings.skybox = surfaceSkybox;

            // 환경 조명 갱신
            DynamicGI.UpdateEnvironment();

            // 기존 심해 조작으로 전환
            SwitchToDeepSeaController();

            if (floatingParticles != null)
                floatingParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 부유물 파티클 중지
            RenderSettings.fog = false; // 안개 제거
            Camera.main.GetComponent<UnderwaterCameraController>().cameraLight.enabled = false; // 조명 끄기

            // 세이브 로드 시 환경 및 조작 전환까지만 실행
            if (_isRestoringSurface)
                return;

            // 심해 탈출 세이브 포인트 저장 조건 확인
            TrySaveDeepSeaEscape();

            //심해 탈출 업적 달성
            AchievementManager.UnlockAchievement(GameAchievementID.DEEPSEA_ESCAPE);

            if (PlayerManager.Instance.CheckMonsterTransformation())
            {
                PlayerManager.Instance.playerAbility.monsterVolumeColorAdjustments.postExposure.value = 0f;
                PlayerManager.Instance.playerAbility.RemoveTransformLock(); // 변신 금지 상태 해제
            }

            // 헬기 구조 가능 여부 확인
            bool isHelicopterAvailable = _helicopterController != null && _helicopterController.CanRescue();

            if (isHelicopterAvailable) // 헬기 구조 가능 시 심해 탈출 세이브 포인트 저장
            {
                TrySaveDeepSeaEscape();
            }
            else if (!_hasTriggeredNoHelicopterEnding) // 헬기 미도착 시
            {
                _hasTriggeredNoHelicopterEnding = true;

                // 헬기 상태 고정
                _helicopterController?.LockedHelicopterState();

                // 헬기 미도착 엔딩 실행
                StartCoroutine(TriggerNoHelicopterEndingAfterDelay());
            }
        }
    }

    /// <summary>
    /// 파도 소리 정지
    /// </summary>
    public void StopWaveAudioPlaying()
    {
        if (waveAudioSource.isPlaying)
            waveAudioSource.Stop();
    }

    /// <summary>
    /// 개선된 심해 조작에서 기존 심해 조작으로 전환
    /// </summary>
    private void SwitchToDeepSeaController()
    {
        if (underwaterPlayerMove == null ||
            underwaterCameraController == null ||
            deepSeaPlayerMove == null ||
            deepSeaCameraController == null)
        {
            Debug.LogError("컨트롤러 참조 누락");
            return;
        }

        // 개선된 조작 비활성화
        underwaterPlayerMove.enabled = false;
        underwaterCameraController.enabled = false;

        // PlayerManager 참조 변경
        PlayerManager.Instance.playerMoveBase = deepSeaPlayerMove;
        PlayerManager.Instance.playerCameraControllerBase = deepSeaCameraController;

        // 기존 조작 활성화
        deepSeaPlayerMove.enabled = true;
        deepSeaCameraController.enabled = true;

        Debug.Log("개선된 조작 비활성화 -> 예전 조작 활성화");

        Debug.Log($"DeepSeaPlayerMove: {deepSeaPlayerMove.isActiveAndEnabled}");
        Debug.Log($"DeepSeaCameraController: {deepSeaCameraController.isActiveAndEnabled}");
    }

    /// <summary>
    /// 수면(650) 도착 후 지정된 시간 대기 후 헬기 미도착 컷씬 시작
    /// </summary>
    private IEnumerator TriggerNoHelicopterEndingAfterDelay()
    {
        yield return new WaitForSeconds(1f);

        if (NoHelicopterEndingCutscene.Instance != null)
        {
            NoHelicopterEndingCutscene.Instance.StartCutScene();
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 에디터 씬 뷰에서 원형 영역 및 Y 높이 시각화
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(mapCenter, maxRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(mapCenter + new Vector3(-maxRadius, shallowSeaY, 0), mapCenter + new Vector3(maxRadius, shallowSeaY, 0));

        Gizmos.color = Color.red;
        Gizmos.DrawLine(mapCenter + new Vector3(-maxRadius, surfaceY, 0), mapCenter + new Vector3(maxRadius, surfaceY, 0));

        // 바닥선 (검은색/파란색)
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(mapCenter + new Vector3(-maxRadius, bottomY, 0), mapCenter + new Vector3(maxRadius, bottomY, 0));
    }

    /// <summary>
    /// 수면 도달 및 헬기 구조 가능 시 심해 탈출 세이브 포인트 저장
    /// </summary>
    public void TrySaveDeepSeaEscape()
    {
        SavePointManager manager = SavePointManager.Instance;

        Debug.Log(
            $"[심해 탈출] 저장 조건 확인\n" +
            $"현재 구역: {_currentZone}\n" +
            $"능력 플레이: {GameManager.instance.IsAbilityActive}\n" +
            $"로드 대기 중: {manager.HasPendingLoad}\n" +
            $"수면 복원 중: {_isRestoringSurface}\n" +
            $"기존 저장 여부: {_hasSavedDeepSeaEscape}" +
            $"헬기 미도착 엔딩 발생 여부: {_hasTriggeredNoHelicopterEnding}\n" +
            $"헬기 구조 가능 여부: {_helicopterController?.CanRescue()}"
        );

        if (manager == null ||
            manager.HasPendingLoad ||
            _isRestoringSurface ||
            _hasSavedDeepSeaEscape ||
            _hasTriggeredNoHelicopterEnding ||
            GameManager.instance.IsAbilityActive)
        {
            return;
        }

        // 수면 도달 여부
        if (_currentZone != SeaZone.Surface)
            return;
        Debug.Log("[심해 탈출] UpdateSavePoint 호출 직전");

        manager.UpdateSavePoint(ESavePointType.DeepSeaEscape, GameTime.Instance.TimeSinceStart);

        Debug.Log("[심해 탈출] 세이브 포인트 저장");
    }

    /// <summary>
    /// 심해 탈출 세이브 포인트 로드 시
    /// 플레이어 스폰 및 수면 환경 복원
    /// </summary>
    public void RestoreSurfaceEnvironment(Transform spawnPoint)
    {
        if (spawnPoint == null || playerTransform == null)
        {
            throw new InvalidOperationException("플레이어 또는 수면 스폰 위치가 없습니다.");
        }

        _isRestoringSurface = true;

        try
        {
            _hasSavedDeepSeaEscape = true;
            _hasTriggeredNoHelicopterEnding = false;

            // 지정한 스폰 위치 사용
            Vector3 spawnPosition = spawnPoint.position;

            // 수면 높이에 맞게 보정
            spawnPosition.y = surfaceY;

            Quaternion spawnRotation = spawnPoint.rotation;

            Rigidbody rb = playerTransform.GetComponent<Rigidbody>();

            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                rb.position = spawnPosition;
                rb.rotation = spawnRotation;
            }

            // 플레이어 위치 및 회전 적용
            playerTransform.SetPositionAndRotation(spawnPosition, spawnRotation
            );

            Physics.SyncTransforms();

            // 현재 위치를 기준으로 수면 환경 강제 적용
            UpdateZoneState(true);

            Debug.Log("[DeepSeaAreaController] 수면 환경 복원 완료");
        }
        finally
        {
            _isRestoringSurface = false;
        }
    }
}