using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;

public class DeepSeaInventoryManager : MonoBehaviour
{
    public static DeepSeaInventoryManager Instance { get; private set; }

    [SerializeField] private UnderwaterPlayerStat underwaterPlayerStat; // 플레이어 스탯 레퍼런스
    [SerializeField] private GameObject divingHelmet; // 잠수복 헬멧 오브젝트
    [SerializeField] private Material divingSuitMaterial; // 잠수복 머터리얼
    [SerializeField] private Rig playerHandRig; // 플레이어 손 Rig
    [SerializeField] private Transform playerHandTarget; // 플레이어 손 Target (들고 있는 아이템 위치)

    [SerializeField] private EndingChoices endingChoices; // EndingChoices 스크립트
    [SerializeField] private MutationEndingChoices mutationEndingChoices; // MutationEndingChoices 스크립트

    [Header("=== Item References ===")]
    public Item energyGunItem; // 에너지 건 아이템
    public Item oxygenCapsuleItem; // 산소 캡슐 아이템
    public Item thermalProtectorItem; // 열 보호 장치 아이템
    public Item helicopterLocatorItem; // 헬리콥터 좌표 입력 손목시계 아이템

    [Header("=== Player Item States ===")]
    public bool IsDivingsuitEquipped = false; // 잠수복 착용 여부
    public bool HasOxygenCapsule = false; // 산소 캡슐 장착 여부
    public bool HasThermalProtector = false; // 열 보호 장치 장착 여부
    public bool IsThermalProtectorActive = false; // 열 보호 장치 활성화 여부
    // 잠수복 미착용 상태에서 두 아이템을 모두 보유한 경우 아이템 선택이 필요한 상태
    public bool RequiresItemSelection =>
        !IsDivingsuitEquipped &&
        HasOxygenCapsule &&
        HasThermalProtector;

    public List<Item> playerInventory = new List<Item>(); // 플레이어 인벤토리
    private int currentSlotIndex = -1; // 현재 선택된 슬롯 인덱스
    public int CurrentSlotIndex => currentSlotIndex;

    private ItemEquipController _itemEquipController; // 아이템 장착 컨트롤러

    private bool _isInventoryAvailable = true; // 인벤토리 활성화 여부 (비활성화 시 E로 아이템 사용 불가)
    private DirectInteractor _directInteractor;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;

            // 능력 플레이일 때
            // playerItemStates 데이터 false로 초기화
            // 인벤토리 비활성화
            if (GameManager.instance.IsAbilityActive)
            {
                IsDivingsuitEquipped = false;
                HasOxygenCapsule = false;
                HasThermalProtector = false;

                playerInventory.Clear();
                currentSlotIndex = -1;
                _isInventoryAvailable = false;

                Debug.Log("능력 플레이일 경우 잠수함 아이템 데이터 필요없음");

                return;
            }

            // 일반 플레이일 때만 잠수함 아이템 데이터 적용
            PlayerItemStates playerItemStates = DeepSeaBridge.Instance?.PlayerItemStates;

            ApplyData(playerItemStates);

            _itemEquipController = GetComponent<ItemEquipController>();

            // 초기 인벤토리 상태 설정
            InitializeInventory();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        _directInteractor = FindAnyObjectByType<DirectInteractor>();

        // 능력 사용 게임일 때 -> 잠수복 헬멧 오브젝트 비활성화
        if (GameManager.instance.IsAbilityActive)
        {
            divingHelmet.SetActive(false); // 잠수복 헬멧 오브젝트 비활성화
            return;
        }

        if (underwaterPlayerStat == null)
        {
            underwaterPlayerStat = FindObjectOfType<UnderwaterPlayerStat>();
        }

        ApplyDivingSuitState();
    }

    /// <summary>
    /// 잠수복 착용 여부에 따른 플레이어 상태 적용
    /// </summary>
    private void ApplyDivingSuitState()
    {
        // 잠수복 헬멧 활성화 여부
        divingHelmet.SetActive(IsDivingsuitEquipped);

        if (IsDivingsuitEquipped) // 잠수복 착용
        {
            underwaterPlayerStat.SurvivalTime = 300f; // 생존 시간 300초로 설정
            underwaterPlayerStat.OxygenCostPerSec = 0.1f; // 기본 초당 산소 소모량 설정

            // 잠수복 색상 노란색으로 변경
            if (ColorUtility.TryParseHtmlString("#FFE800", out Color suitColor))
            {
                divingSuitMaterial.SetColor("_BaseColor", suitColor);
            }
        }
        else // 잠수복 미착용
        {
            underwaterPlayerStat.SurvivalTime = 90f; // 생존 시간 90초로 설정
            underwaterPlayerStat.OxygenCostPerSec = 1.7f; // 1분에 100% 소모되도록 초당 산소 소모량 설정

            // 잠수복 색상 기본색으로 변경
            divingSuitMaterial.SetColor("_BaseColor", Color.white);
        }

        Debug.Log(
            $"[DeepSeaInventoryManager] 잠수복 상태 적용\n" +
            $"잠수복 착용 여부: {IsDivingsuitEquipped}\n" +
            $"헬멧 활성화 여부: {divingHelmet.activeSelf}\n" +
            $"헬멧 실제 활성화 여부: {divingHelmet.activeInHierarchy}"
        );
    }

    /// <summary>
    /// 잠수함씬에서 심해씬으로 전환될 때 정보 전달
    /// </summary>
    /// <param name="data"></param>
    private void ApplyData(PlayerItemStates data)
    {
        if (data == null)
        {
            Debug.LogWarning(
                "[DeepSeaInventoryManager] 전달받은 아이템 데이터가 없습니다."
            );

            data = new PlayerItemStates();
        }

        IsDivingsuitEquipped = data.IsDivingsuitEquipped;
        HasOxygenCapsule = data.HasOxygenCapsule;
        HasThermalProtector = data.HasThermalProtector;

        Debug.Log(
            $"[DeepSeaInventoryManager] 아이템 데이터 적용\n" +
            $"잠수복: {IsDivingsuitEquipped}\n" +
            $"산소 캡슐: {HasOxygenCapsule}\n" +
            $"열 보호 장치: {HasThermalProtector}"
        );
    }

    /// <summary>
    /// 잠수복 착용 및 아이템 보유 여부에 따른 인벤토리 초기화
    /// </summary>
    private void InitializeInventory()
    {
        playerInventory.Clear();
        currentSlotIndex = -1;

        if (IsDivingsuitEquipped)
        {
            // 잠수복 착용 시 에너지 건 기본 지급
            playerInventory.Add(energyGunItem);

            // 잠수함에서 획득한 아이템 추가
            if (HasOxygenCapsule)
                playerInventory.Add(oxygenCapsuleItem);

            if (HasThermalProtector)
                playerInventory.Add(thermalProtectorItem);

            // 남은 슬롯은 빈 슬롯으로 채우기
            while (playerInventory.Count < 3)
                playerInventory.Add(null);
        }
        else
        {
            // 1번 슬롯은 비워둠
            playerInventory.Add(null);

            // 두 아이템 모두 보유한 경우
            // 선택 UI에서 장착을 확정할 때까지 인벤토리를 비워둠
            if (RequiresItemSelection)
                return;

            // 하나만 보유한 경우 2번 슬롯에 자동 장착
            if (HasOxygenCapsule)
                playerInventory.Add(oxygenCapsuleItem);
            else if (HasThermalProtector)
                playerInventory.Add(thermalProtectorItem);
            else
                playerInventory.Add(null);
        }
    }

    /// <summary>
    /// 잠수복 미착용 시 선택한 아이템을 인벤토리에 장착
    /// </summary>
    public bool EquipSelectedItem(Item selectedItem)
    {
        if (!RequiresItemSelection || selectedItem == null)
            return false;

        // 선택 가능한 아이템인지 확인
        if (selectedItem != oxygenCapsuleItem &&
            selectedItem != thermalProtectorItem)
            return false;

        // 기존 인벤토리 초기화
        UnselectSlot();
        playerInventory.Clear();

        // 1번 슬롯은 비워두고 2번 슬롯에 장착
        playerInventory.Add(null);
        playerInventory.Add(selectedItem);

        // 실제 장착 상태 갱신
        HasOxygenCapsule = selectedItem == oxygenCapsuleItem;
        HasThermalProtector = selectedItem == thermalProtectorItem;

        return true;
    }

    public void SetInventoryUnavailable()
    {
        UnselectSlot();
        _isInventoryAvailable = false;
    }

    /// <summary>
    /// 플레이어가 아이템 슬롯 키를 눌렀을 때 호출되는 메서드
    /// <para> - slotIdx에 해당하는 슬롯만 글로우 효과 적용 </para>
    /// <para> - slotIdx에 해당하는 슬롯의 아이템을 장착 </para>
    /// <para> - 이미 선택된 슬롯을 다시 누르면 장착 해제 </para>
    /// </summary>
    /// <param name="context"></param>
    public void OnSlotKeyPress(InputAction.CallbackContext context)
    {
        if (!context.performed) return;

        // 헬기에서 괴물화 이후 엔딩 선택지 입력 처리
        if (mutationEndingChoices != null && mutationEndingChoices.gameObject.activeInHierarchy)
        {
            mutationEndingChoices.HandleSlotKeyPress(context);
            return;
        }

        // 헬기에서 기존 엔딩 선택지 입력 처리
        if (endingChoices != null && endingChoices.gameObject.activeInHierarchy)
        {
            endingChoices.HandleSlotKeyPress(context); // EndingChoices 스크립트에서 슬롯 키 입력 처리
            return;
        }

        // 능력 플레이일 경우 아이템 슬롯 입력 차단
        if (GameManager.instance.IsAbilityActive) return;

        // 일반 아이템 슬롯 입력 처리
        int slotIdx = context.control.name[0] - '1';

        // 키 입력 시에만 토글 처리
        if (currentSlotIndex == slotIdx)
            UnselectSlot();
        else
            SelectSlot(slotIdx);

        // if (DeepSeaUIManager.Instance != null)
        // {
        //     if (currentSlotIndex == slotIdx)
        //     {
        //         // 이미 선택된 슬롯을 다시 누르면 장착 해제
        //         _itemEquipController.UnequipItem();
        //         DeepSeaUIManager.Instance.SetSlotGlow(-1); // 모든 슬롯 글로우 해제
        //         currentSlotIndex = -1; // 현재 선택된 슬롯 인덱스를 -1로 설정
        //     }
        //     else
        //     {
        //         if (playerInventory.Count > slotIdx) _itemEquipController.EquipItem(playerInventory[slotIdx]);
        //         DeepSeaUIManager.Instance.SetSlotGlow(slotIdx);
        //         currentSlotIndex = slotIdx;
        //     }
        // }
    }

    /// <summary>
    /// 특정 슬롯의 아이템 장착 (외부 호출용)
    /// </summary>
    public void SelectSlot(int slotIdx)
    {
        if (GameManager.instance.IsAbilityActive) return;
        if (!_isInventoryAvailable) return;
        if (slotIdx < 0 || slotIdx >= playerInventory.Count) return;
        if (currentSlotIndex == slotIdx) return; // 이미 들고 있으면 중복 실행 방지

        // 잠수복 미착용 시 2번 슬롯만 선택 가능
        if (!IsDivingsuitEquipped && slotIdx != 1) return;

        DeepSeaUIManager.Instance?.SetSlotGlow(slotIdx);
        currentSlotIndex = slotIdx;

        // 빈 슬롯 선택 시
        if (playerInventory[slotIdx] == null)
        {
            _itemEquipController.UnequipItem();

            // 손 원래대로
            DOTween.To(() => playerHandRig.weight, x => playerHandRig.weight = x, 0f, 1f);
            return;
        }

        _itemEquipController.EquipItem(playerInventory[slotIdx]); // 아이템 장착

        playerHandTarget.transform.position = _itemEquipController.HeldItemObject.transform.position;

        DOTween.To(() => playerHandRig.weight, x => playerHandRig.weight = x, 1f, 1f); // 손으로 잡기
    }

    public void UpdatePlayerHandTarget(bool IsLookingBack = false)
    {
        if (_itemEquipController.HeldItemObject != null)
        {
            if (IsLookingBack)
                playerHandTarget.transform.position = underwaterPlayerStat.transform.position;
            else
                playerHandTarget.transform.position = _itemEquipController.HeldItemObject.transform.position;
        }
    }

    /// <summary>
    /// 현재 장착 중인 아이템 해제 (외부 호출용)
    /// </summary>
    public void UnselectSlot()
    {
        if (currentSlotIndex == -1) return; // 이미 빈손이면 중복 실행 방지

        _itemEquipController.UnequipItem();
        DeepSeaUIManager.Instance?.SetSlotGlow(-1);
        currentSlotIndex = -1;

        DOTween.To(() => playerHandRig.weight, x => playerHandRig.weight = x, 0f, 1f); // 손 원래대로
    }

    /// <summary>
    /// 플레이어가 아이템 사용 키를 눌렀을 때 호출되는 메서드
    /// <para> - 현재 선택된 슬롯의 아이템을 사용 </para>
    /// </summary>
    /// <param name="context"></param>
    public void OnUseItem(InputAction.CallbackContext context)
    {
        if (!context.performed || GameManager.instance.IsAbilityActive) return;
        if (!_isInventoryAvailable || _directInteractor.CurrentFurniture is HelicopterRope) return; // 현재 인벤토리 사용 불가능하거나 헬리콥터가 감지된 상태면 -> 아이템 사용 불가 (상호작용 키와 아이템 사용 키가 동일한 E키기 때문에 헬리콥터 사다리 상호작용할 때 아이템 사용되는 버그 해결)
        if (currentSlotIndex < 0 || currentSlotIndex >= playerInventory.Count) return;

        GameObject heldItemObject = _itemEquipController.HeldItemObject;
        Item heldItemData = _itemEquipController.HeldItemData;

        Debug.Log($"Using item: {heldItemObject?.name ?? "No item equipped"}");

        if (heldItemObject != null && heldItemObject.TryGetComponent<DeepSeaItem>(out DeepSeaItem deepSeaItem))
        {
            if (deepSeaItem.Use(heldItemData))
            {
                // 에너지 건은 아래 로직 실행 X
                if (heldItemData.ItemName == "Energy Gun")
                    return;

                // 아이템 사용 후 인벤토리에서 제거
                playerInventory[currentSlotIndex] = null;
                _itemEquipController.UnequipItem();
                DOTween.To(() => playerHandRig.weight, x => playerHandRig.weight = x, 0f, 1f); // 손 원래대로

                // UI 업데이트
                if (DeepSeaUIManager.Instance != null)
                {
                    // 인벤토리 슬롯 업데이트
                    DeepSeaUIManager.Instance.EmptySlot(currentSlotIndex);
                    DeepSeaUIManager.Instance.SetSlotGlow(-1); // 모든 슬롯 글로우 해제
                    currentSlotIndex = -1; // 현재 선택된 슬롯 인덱스를 -1

                    // 산소, 체온 게이지 업데이트
                    StartCoroutine(DeepSeaUIManager.Instance.GlowGaugeImg(heldItemData));
                }
            }
        }
    }

    public void SetPlayerHandRigWeight(float weight)
    {
        playerHandRig.weight = weight;
    }

    #region Save & Load

    /// <summary>
    /// 세이브 포인트의 심해 아이템 상태 복원
    /// </summary>
    public void RestoreInventory(PlayerItemStates data)
    {
        if (data == null)
        {
            Debug.LogError("[DeepSeaInventoryManager] 복원할 아이템 데이터 없음");
            return;
        }

        // 저장된 아이템 보유 상태 적용
        ApplyData(data);

        // 잠수복, 헬멧, 생존 시간 및 산소 소모량 복원
        ApplyDivingSuitState();

        // 인벤토리 재구성
        InitializeInventory();

        // 인벤토리 UI 갱신
        if (DeepSeaUIManager.Instance != null)
            DeepSeaUIManager.Instance.SetItemSlotUI();
    }

    #endregion
}
