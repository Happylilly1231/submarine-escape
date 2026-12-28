using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 경보 구역
/// </summary>
public enum AlertArea
{
    None,
    Galley, // 1
    Storage01, // 2
    EngineRoom, // 3
    ControlRoom, // 4
    TorpedoRoom, // 5
    EscapeRoom,
    MachinerySpace
}

[Serializable]
public class AlertAreaInfo
{
    public AlertArea alertArea; // 경보 구역
    public GameObject[] destroyEquipments; // 파괴 장치 배열
    public List<Transform> destroyPosTransforms = new List<Transform>(); // 파괴 위치 배열 (탈출실, 기계실 - 파괴할 장치는 없지만, 임의로 탈출실 안, 기계실 안을 파괴 위치로 설정)
    public List<Transform> sequenceCameraPosList = new List<Transform>();
}

/// <summary>
/// 잠수함 씬의 인게임 매니저
/// <para>- 경보 발생/해제</para>
/// <para>- 파괴될 장비 배열 저장</para>
/// <para>- 잠수함 씬에서 공통적으로 접근하는 변수들(플레이어, 괴물 등)을 모아두고 관리한다.</para>
/// <para>- UI에 포커스 여부 설정 함수</para>
/// </summary>
public class SubmarineInGameManager : MonoBehaviour
{
    // 경보
    private bool _isAlerting = false; // 경보 발생 중 여부
    public bool IsAlerting => _isAlerting;
    public bool CanAlert { get; set; } = true;

    // 문
    private Door[] _doors;
    public Door[] Doors { get => _doors; set => _doors = value; }

    // 플레이어
    public GameObject player;
    public PlayerInput playerInput;
    public PlayerInteractor playerInteractor { get; private set; }
    public PlayerCameraController playerCameraController { get; private set; }
    public PlayerMove playerMove { get; private set; }
    public PlayerStat PlayerStat { get; private set; }
    public PlayerMutation PlayerMutation { get; private set; }
    public Renderer playerHeadRenderer;

    // 내부 괴물
    public Transform innerMonsterTransform;
    private LayerMask monsterLayer;
    public LayerMask MonsterLayer => monsterLayer;

    // 심해 괴물
    [SerializeField] private DeepSeaMonsterController deepSeaMonsterController;
    public DeepSeaMonsterController DeepSeaMonsterController => deepSeaMonsterController;

    // 어뢰 발사 성공 여부(현재는 1, 2, 3차 다 가능)
    private bool _isFireSuccess = false;
    public bool IsFireSuccess { get => _isFireSuccess; set => _isFireSuccess = value; }

    // 이벤트
    public event Action OnAlertStarted; // 경보 발생 시작 이벤트
    public event Action OnAlertEnded; // 경보 발생 종료 이벤트
    public event Action OnMachinerySpaceAlertStarted; // 기계실 경보 발생 시작 이벤트
    public event Action OnNonMachinerySpaceAlertStarted; // 기계실 경보 제외 경보 발생 시작 이벤트

    // 탈출 성공 플래그
    public bool IsEscaped { get; private set; } = false;

    // 사운드
    [Header("Sound")]
    [SerializeField] private AudioClip alertSound;
    public AudioClip explosionSound;
    private AudioSource _audioSource;

    // 인벤토리 & 아이템 관련
    [Header("Inventory & Item")]
    [SerializeField] private InventoryManager inventoryManager;
    public InventoryManager InventoryManager => inventoryManager;
    [SerializeField] private ItemEquipController itemEquipController;
    public ItemEquipController ItemEquipController => itemEquipController;

    [Header("Radar")]
    [SerializeField] private RadarController radarController;

    public RadarController RadarController => radarController;

    // UI
    [SerializeField] private GameObject statUI;
    [SerializeField] private GameObject inventoryUI;
    [SerializeField] private GameObject interactorUI;
    public GameObject InteractorUI => interactorUI;
    // public bool isInGameMenuActive = false; // 플레이어가 인게임 메뉴를 보고 있는 상태

    // 경보
    [SerializeField] private List<AlertAreaInfo> alertAreaInfoList = new List<AlertAreaInfo>();
    public Dictionary<AlertArea, AlertAreaInfo> AlertAreaInfoDict { get; private set; } = new Dictionary<AlertArea, AlertAreaInfo>();
    public AlertArea CurrentAlertArea { get; private set; } = AlertArea.None; // 현재 경보 발생 구역
    public int CurrentDestroyEquipmentIndex { get; private set; } = -1; // 현재 경보 발생 구역에서 괴물이 파괴할 장치 인덱스 (-1: 없음)
    public GameObject CurrentDestroyEquipmentObj { get; private set; } = null; // 현재 경보 발생 구역에서 괴물이 파괴할 장치 오브젝트
    public Transform CurrentDestroyPos { get; private set; } = null;
    public Transform CurrentSequenceCameraPos { get; private set; } = null;
    public MachinerySpaceDoorRepairController machinerySpaceDoorRepairController;


    // 싱글톤 변수
    public static SubmarineInGameManager instance;

    /// <summary>
    /// 싱글톤 구현
    /// </summary>
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;

            _audioSource = GetComponent<AudioSource>();

            foreach (var info in alertAreaInfoList)
            {
                if (info.alertArea == AlertArea.None) continue;

                for (int i = 0; i < info.destroyEquipments.Length; i++)
                {
                    info.destroyPosTransforms.Add(info.destroyEquipments[i].transform.GetChild(0));
                }

                if (!AlertAreaInfoDict.ContainsKey(info.alertArea))
                {
                    AlertAreaInfoDict.Add(info.alertArea, info);
                }
                else
                {
                    Debug.LogWarning($"[AlertManager] 중복된 구역 설정이 있습니다: {info.alertArea}");
                }
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        // 문 가져오기(후에 doorManager를 추가해 옮길 수 있음)
        _doors = FindObjectsByType<Door>(
            FindObjectsInactive.Include, // 활성화 및 비활성화된 오브젝트 모두 탐색
            FindObjectsSortMode.None // 활성화된 오브젝트만 탐색
        );

        // 내부 괴물 레이어 가져오기
        monsterLayer = LayerMask.GetMask("Monster");

        // 플레이어 관련 필요한 것 가져오기
        playerInput = player.GetComponent<PlayerInput>(); // 플레이어 입력 컴포넌트 가져오기
        playerInteractor = player.GetComponent<PlayerInteractor>(); // 플레이어 인터랙터 컴포넌트 가져오기
        playerCameraController = Camera.main.GetComponent<PlayerCameraController>(); // 플레이어 카메라 컨트롤러 컴포넌트 가져오기
        playerMove = player.GetComponent<PlayerMove>(); // 플레이어 이동 컴포넌트 가져오기
        PlayerStat = player.GetComponent<PlayerStat>(); // 플레이어 스탯 컴포넌트 가져오기
        PlayerMutation = player.GetComponent<PlayerMutation>(); // 플레이어 괴물화 컴포넌트 가져오기

        // InitGame();
    }

    private void OnDisable()
    {
        // AudioManager.Instance.StopBGM();
    }

    // Ctrl + F1 디버깅 탭 토글(ESC로 메뉴를 연 상태에서만 사용 가능)
    public void OnToggleDebug(InputAction.CallbackContext context)
    {
#if DEVELOPMENT_BUILD || UNITY_EDITOR // 개발 빌드거나 에디터 상태일 때만 -> 디버깅 사용 가능
        if (context.performed)
        {
            if (!MenuUIController.instance.MenuUI.activeSelf) return; // 메뉴가 열려있지 않을 때는 디버깅 UI 활성화/비활성화 불가능

            MenuUIController.instance.ToggleDebuggingUI(); // 디버깅 UI 활성화/비활성화
        }
#endif
    }

    public void SetEscaped()
    {
        IsEscaped = true;
    }

    // /// <summary>
    // /// 메뉴 켜기/끄기 & 정지 여부 함께 설정
    // /// </summary>
    // public void ToggleMenuAndSetPause()
    // {
    //     GameManager.instance.ToggleMenu(); // 메뉴 켜기/끄기

    //     if (GameManager.instance.MenuUI.activeSelf) // 메뉴를 켰을 때
    //     {
    //         playerInteractor.SetActiveInteractorUI(false); // 상호작용 UI 끄기
    //         Pause(); // 정지
    //     }
    //     else // 메뉴를 껐을 때
    //     {
    //         playerInteractor.SetActiveInteractorUI(true); // 상호작용 UI 켜기
    //         Resume(); // 정지 해제(플레이)
    //     }
    // }

    /// <summary>
    /// 게임 초기 설정
    /// </summary>
    public void InitGame()
    {
        // 게임 시작 시 None 상태의 UI, 커서, 인풋 설정을 실행 - 타이틀 씬에서 커서 안 보이게 설정
        FocusManager.Instance.ResetFocusState(GameFocusState.None);
    }

    // public void IntroPause()
    // {
    //     // 인트로 중에는 시간 정지는 아니고 플레이어의 상호작용만 막는 상태
    //     Debug.Log("인트로 시퀀스 시작");
    //     // InputManager.instance.DisableAllInputs(); // 모든 입력 비활성화
    //     // _isPausing = false;
    //     // playerInput.currentActionMap.Disable(); // 플레이어 상호작용 아예 막기
    //     // GameManager.instance.SetCursorVisible(false); // 커서 보이지 않게 하기
    //     // AudioListener.pause = false; // 오디오 듣기 정지 해제
    // }

    public AlertAreaInfo GetAlertAreaInfo(AlertArea alertArea)
    {
        if (AlertAreaInfoDict.TryGetValue(alertArea, out AlertAreaInfo info))
        {
            return info;
        }

        Debug.LogError($"[AlertManager] {alertArea} 구역 정보를 찾을 수 없습니다!");
        return null;
    }

    /// <summary>
    /// 세이브 데이터에 따른 경보 및 내부 괴물 폭주 복원
    /// <para> - 일반 경보 발생에 따른 부가 효과는 실행하지 않음 </para>
    /// <para> - 경보 위치 및 파괴 대상 설정 후 폭주 시작 </para>
    /// </summary>
    public void RestoreAlertState(bool isAlerting, AlertArea alertArea, int destroyEquipmentIndex)
    {
        // 경보가 발생하지 않은 상태
        if (!isAlerting)
        {
            AlertOff();
            return;
        }

        if (alertArea == AlertArea.None)
        {
            Debug.LogError("[SubmarineInGameManager] 복원할 경보 구역이 없습니다.");
            return;
        }

        // 경보 상태 복원
        _isAlerting = true;

        // 경보 위치 및 파괴 대상 복원
        ChangeCurrentAlertPos(alertArea, destroyEquipmentIndex);

        // 경보 사운드 재생
        AudioManager.Instance.PlaySoundSafe(_audioSource, alertSound);

        // 내부 괴물 폭주 시작
        if (alertArea == AlertArea.MachinerySpace)
        {
            OnMachinerySpaceAlertStarted?.Invoke();
        }
        else
        {
            OnNonMachinerySpaceAlertStarted?.Invoke();
        }

        Debug.Log(
            $"[SubmarineInGameManager] 경보 상태 복원 완료 " +
            $"({alertArea}, 장치 번호: {destroyEquipmentIndex})"
        );
    }

    /// <summary>
    /// 경보 발생
    /// </summary>
    /// <param name="alertArea">구역</param>
    /// <param name="destroyEquimentIndex">파괴될 장치 인덱스(따로 없으면 -1)</param>
    public void AlertOn(AlertArea alertArea, int destroyEquimentIndex = -1)
    {
        if (!CanAlert) return; // 경보가 울릴 수 없는 상태(경보 관리 시스템 패널 파괴)면 경보 울리지 않음

        // 탈출실 경보가 발생 중이라면 -> 다른 경보는 전부 무효 처리 (어차피 괴물이 탈출실 안으로 들어갈 때 게임 오버됨)
        if (CurrentAlertArea == AlertArea.EscapeRoom)
            return;

        // 경보 발생 중이었을 때 (탈출실 제외)
        if (_isAlerting)
        {
            // 경보 발생 끝 이벤트 알림
            OnAlertEnded?.Invoke();
        }

        _isAlerting = true; // 경보 발생 중으로 설정

        // 다른 경보 발생 중에 기계실 경보가 울리는 게 아니라면 -> 현재 경보 발생 위치 변경 (기계실로 바꿔주는 건 괴물 쪽에서 처리)
        if (!(alertArea == AlertArea.MachinerySpace && CurrentAlertArea != AlertArea.None))
            ChangeCurrentAlertPos(alertArea, destroyEquimentIndex);

        AudioManager.Instance.PlaySoundSafe(_audioSource, alertSound); // 경보 소리 재생

        // 경보 발생 시작 이벤트 알림
        OnAlertStarted?.Invoke();

        // 기계실 경보 발생해야 하는 경우 -> 괴물에 이벤트 알려주고 바로 종료 (아직 기계실 경보로 바꾸지 않음)
        if (alertArea == AlertArea.MachinerySpace)
        {
            OnMachinerySpaceAlertStarted?.Invoke();
        }
        else
        {
            OnNonMachinerySpaceAlertStarted?.Invoke();
        }

        // 플레이어가 능력 활성화된 게임 중일 때
        if (GameManager.instance.IsAbilityActive)
        {
            PlayerManager.Instance.playerAbility.TransformToMonster(); // 괴물로 강제 변신
            PlayerManager.Instance.playerStat.DecreaseSanityRapidly(); // 정신력 매우 빠르게 0으로 감소해서 게임 오버
        }

        Debug.Log("경보 발생!");
    }

    /// <summary>
    /// 현재 경보 발생 위치 변경
    /// </summary>
    /// <param name="alertArea"></param>
    /// <param name="destroyEquimentIndex"></param>
    public void ChangeCurrentAlertPos(AlertArea alertArea, int destroyEquimentIndex = -1)
    {
        CurrentAlertArea = alertArea;
        CurrentDestroyEquipmentIndex = destroyEquimentIndex;

        AlertAreaInfo alertAreaInfo = GetAlertAreaInfo(alertArea);
        if (destroyEquimentIndex == -1)
        {
            CurrentDestroyEquipmentObj = null;
            CurrentDestroyPos = alertAreaInfo.destroyPosTransforms[0];
            if (alertAreaInfo.sequenceCameraPosList.Count > 0)
                CurrentSequenceCameraPos = alertAreaInfo.sequenceCameraPosList[0];
        }
        else
        {
            CurrentDestroyEquipmentObj = alertAreaInfo.destroyEquipments[destroyEquimentIndex];
            CurrentDestroyPos = alertAreaInfo.destroyPosTransforms[destroyEquimentIndex];
            if (alertAreaInfo.sequenceCameraPosList.Count > 0)
                CurrentSequenceCameraPos = alertAreaInfo.sequenceCameraPosList[destroyEquimentIndex];
        }
    }

    /// <summary>
    /// 경보 해제
    /// </summary>
    public void AlertOff()
    {
        _isAlerting = false; // 경보 발생 중 아님으로 설정

        CurrentAlertArea = AlertArea.None;
        CurrentDestroyEquipmentIndex = -1;
        CurrentDestroyEquipmentObj = null;
        CurrentDestroyPos = null;
        CurrentSequenceCameraPos = null;

        _audioSource.Stop();
        Debug.Log("경보 해제");

        // 경보 발생 끝 이벤트 알림
        OnAlertEnded?.Invoke();

        // // 임시 - 경보 버튼 하얀색으로 변경(후에 지워야 함)
        // ColorBlock colorBlock = alertButton.colors;
        // colorBlock.normalColor = Color.white;
        // alertButton.colors = colorBlock;
    }

    /// <summary>
    /// 인게임 UI(인벤토리, 스탯, 상호작용) 활성화 여부 설정
    /// </summary>
    /// <param name="isActive">활성화 여부</param>
    public void SetActiveInGameUI(bool isActive)
    {
        Debug.Log("인게임 UI 활성화 여부: " + isActive);
        // 활성화 여부 설정
        inventoryUI.SetActive(isActive); // 인벤토리 UI 
        statUI.SetActive(isActive); // 스탯 UI
        interactorUI.SetActive(isActive); // 상호작용 UI
        if (GameManager.instance.IsAbilityActive)
        {
            PlayerManager.Instance.playerAbility.abilityUI.SetShowAbilityUI(isActive);
        }
    }

    /// <summary>
    /// 현재 잠수함 씬에 존재하는 아이템 가져오기
    /// <para> - 플레이어가 장착한 아이템 제외 </para>
    /// <para> - 비활성화된 월드 아이템 포함 </para>
    /// </summary>
    public ItemPickUp[] GetWorldItems()
    {
        ItemPickUp[] allItems = FindObjectsByType<ItemPickUp>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        List<ItemPickUp> worldItems = new List<ItemPickUp>();

        foreach (ItemPickUp item in allItems)
        {
            if (item == null || item.Item == null)
                continue;

            // 현재 씬에 존재하는 아이템만 포함
            if (item.gameObject.scene != gameObject.scene)
                continue;

            // 플레이어가 장착한 아이템 제외
            if (ItemEquipController != null &&
                ItemEquipController.IsEquippedItem(item.transform))
            {
                continue;
            }

            worldItems.Add(item);
        }

        return worldItems.ToArray();
    }
}
