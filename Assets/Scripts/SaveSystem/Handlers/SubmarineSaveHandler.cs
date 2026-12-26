using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SubmarineSaveHandler : MonoBehaviour, ISaveSceneHandler
{
    [Header("Puzzle References")]
    [SerializeField] private KeyPadController crewKeyPadController;
    [SerializeField] private PowerSwitch powerSwitch;
    [SerializeField] private TelegraphKey telegraphKey;
    [SerializeField] private RadarControlPanel radarControlPanel;
    [SerializeField] private TorpedoAutoLoadSwitch torpedoAutoLoadSwitch;
    [SerializeField] private TorpedoLoadPanel torpedoLoadPanel;

    [Header("Objective References")]
    [SerializeField] private ObjectiveManager objectiveManager;

    [Header("Lab Equipment References")]
    [SerializeField] private TestTube[] testTubes = new TestTube[6];

    [SerializeField] private PetriDish[] petriDishes = new PetriDish[3];

    [Header("Furniture References")]
    [SerializeField] private Cabinet[] lockableCabinets;
    [SerializeField] private EscapeRoomDoorLock escapeRoomDoorLock;

    private SubmarineInGameManager _inGameManager;

    public string SceneName => "SubmarineScene";

    #region 잠수함 레퍼런스
    private GameObject Player => _inGameManager.player;
    private PlayerStat PlayerStat => _inGameManager.PlayerStat;
    private PlayerMutation PlayerMutation => _inGameManager.PlayerMutation;
    private InventoryManager InventoryManager => _inGameManager.InventoryManager;
    private InventorySlot[] InventorySlots => InventoryManager.InventorySlots;
    private Transform InsideMonster => _inGameManager.innerMonsterTransform;
    private InnerMonsterController InnerMonster => InsideMonster != null ? InsideMonster.GetComponent<InnerMonsterController>() : null;
    private RadarController Radar => _inGameManager.RadarController;
    private BackroomManager Backroom => BackroomManager.Instance;
    private InnerMonsterSpinalCord SpinalCord => Backroom.InnerMonsterSpinalCord;
    private DeepSeaMonsterController DeepSeaMonster => _inGameManager.DeepSeaMonsterController;
    private Door[] Doors => _inGameManager.Doors;
    #endregion

    #region 초기화
    private IEnumerator Start()
    {
        // SubmarineInGameManager 초기화 대기
        yield return null;

        _inGameManager = SubmarineInGameManager.instance;

        if (_inGameManager == null)
        {
            Debug.LogError("[SubmarineSaveHandler] 인게임 매니저가 없습니다.");

            yield break;
        }

        // Handler 등록 및 예약된 데이터 복원
        SavePointManager.Instance?.RegisterSceneHandler(this);
    }

    private void OnDestroy()
    {
        SavePointManager.Instance?.UnregisterSceneHandler(this);
    }
    #endregion

    #region 저장 및 복원
    public void SaveState(SavePointData data)
    {
        ValidateReferences();

        data.sceneName = SceneName;

        // 플레이어 상태 저장
        SavePlayer(data.playerData);
        SaveInventory(data.playerData);

        // 괴물 상태 저장
        SaveMonster(data.monsterData);

        // 헬리콥터 구조 관련 상태 저장
        SaveHelicopter(data.helicopterData);

        // 목표 및 플레이어 노트 저장
        SaveObjectives(data.objectiveData);
        SavePlayerNote(data);

        // 퍼즐 상태 저장
        SavePuzzle(data.puzzleData);

        // 월드 환경 저장
        SaveDoors(data.worldData);
        SaveFurniture(data.worldData);
        SaveWorldItems(data.worldData);

        // 실험 기구 내부 재료 저장
        SaveLabEquipment(data.worldData);

        Debug.Log("[SubmarineSaveHandler] 게임 상태 저장 데이터 수집 완료");
    }

    public void RestoreState(SavePointData data)
    {
        ValidateReferences();

        // 1. 월드 환경 복원
        RestorePuzzle(data.puzzleData);
        RestoreDoors(data.worldData);
        RestoreFurniture(data.worldData);
        RestoreWorldItems(data.worldData);

        // 2. 실험 기구 내부 재료 복원
        RestoreLabEquipment(data.worldData);

        // 3. 플레이어 상태 복원
        RestorePlayer(data.playerData);
        RestoreInventory(data.playerData);

        // 4. 기타 게임 상태 복원
        RestoreHelicopter(data.helicopterData);
        RestoreObjectives(data.objectiveData);
        RestorePlayerNote(data);

        // 5. 몬스터 위치 및 상태 복원
        RestoreMonster(data.monsterData);

        // 6. 모든 복원 완료 후 몬스터 폭주 시작
        RestoreMonsterRage(data.monsterData);

        // 7. 괴물에게 꽂혀 있는 생체 데이터 추출기 복원
        if (data.puzzleData.isBioDataExtractorAttached || data.savePointType == ESavePointType.BackroomEscape)
        {
            SpinalCord.RestoreExtractedBioData(data.puzzleData, data.savePointType == ESavePointType.BackroomEscape);
        }
    }

    private void ValidateReferences()
    {
        if (_inGameManager == null ||
            Player == null ||
            PlayerStat == null ||
            PlayerMutation == null ||
            InventoryManager == null ||
            InventorySlots == null ||
            objectiveManager == null)
        {
            throw new InvalidOperationException("[SubmarineSaveHandler] 필수 참조가 초기화되지 않았습니다.");
        }
    }
    #endregion

    #region 플레이어
    /// <summary>
    /// 플레이어 상태 저장
    /// </summary>
    private void SavePlayer(PlayerSaveData data)
    {
        data.playerPosition = new SerializableVector3(Player.transform.position);

        data.playerRotation = new SerializableVector3(Player.transform.eulerAngles);

        data.playerStats = new PlayerStatsData
        {
            hp = PlayerStat.Hp,
            stamina = PlayerStat.Stamina
        };

        data.mutationStage = PlayerMutation.CurrentStage;
        data.isCureInjected = PlayerMutation.IsCured;
    }

    /// <summary>
    /// 플레이어 상태 복원
    /// </summary>
    private void RestorePlayer(PlayerSaveData data)
    {
        CharacterController controller = Player.GetComponent<CharacterController>();

        bool wasEnabled = controller != null && controller.enabled;

        // 위치 복원 중 CharacterController 충돌 방지
        if (wasEnabled)
            controller.enabled = false;

        // 플레이어 위치 및 회전 복원
        try
        {
            Player.transform.position = data.playerPosition.ToVector3();

            Player.transform.eulerAngles = data.playerRotation.ToVector3();
        }
        finally
        {
            if (wasEnabled)
                controller.enabled = true;
        }

        // 플레이어 스탯 복원
        PlayerStat.ApplyLoadedStats(
            data.playerStats.hp,
            data.playerStats.stamina
        );

        // 괴물화 단계 및 가시 상태 복원
        PlayerMutation.RestoreMutationState(
            data.mutationStage, data.isCureInjected);
    }
    #endregion

    #region 인벤토리
    /// <summary>
    /// 인벤토리 상태 저장
    /// </summary>
    private void SaveInventory(PlayerSaveData data)
    {
        data.playerInventory.Clear();

        InventorySlot[] slots = InventoryManager.InventorySlots;

        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlot slot = slots[i];

            if (slot == null || slot.Item == null)
                continue;

            PlayerInventorySlot savedSlot = new PlayerInventorySlot
            {
                slotIndex = i,
                itemName = slot.Item.ItemName,
                itemcnt = slot.ItemCount,
                itemInstanceNum = slot.ItemInstanceNum,
                itemUniqueID = slot.ItemUniqueID
            };

            // 개별 상태를 보유한 아이템 저장
            if (slot.ItemInstanceNum > 0)
            {
                IItemStateData stateData = StatableItemManager.Instance.FindItemState(slot.ItemInstanceNum);

                // 생체 데이터 추출기 잔여량 저장
                if (stateData is BioDataExtractorData extractorData)
                {
                    savedSlot.bloodSegments = extractorData.currentBloodSegments;

                    Debug.Log(
                        $"[SubmarineSaveHandler] 생체 데이터 추출기 저장\n" +
                        $"InstanceNum: {slot.ItemInstanceNum}\n" +
                        $"생체 데이터: {savedSlot.bloodSegments}/3"
                    );
                }
            }

            data.playerInventory.Add(savedSlot);
        }

        Debug.Log($"[SubmarineSaveHandler] 인벤토리 저장 완료 " + $"({data.playerInventory.Count}개 슬롯)");
    }

    /// <summary>
    /// 인벤토리 상태 복원
    /// </summary>
    private void RestoreInventory(PlayerSaveData data)
    {
        // Item ScriptableObject 검색용 딕셔너리
        Dictionary<string, Item> itemDictionary = GetItemDictionary();

        InventorySlot[] slots = InventoryManager.InventorySlots;

        HashSet<int> usedSlotIndices = new HashSet<int>();

        // 인벤토리를 초기화하기 전에 저장 데이터 검증
        foreach (PlayerInventorySlot savedSlot in data.playerInventory)
        {
            int index = savedSlot.slotIndex;

            if (index < 0 || index >= slots.Length ||
                slots[index] == null)
            {
                throw new InvalidOperationException($"잘못된 인벤토리 슬롯: {index}");
            }

            if (!usedSlotIndices.Add(index))
            {
                throw new InvalidOperationException($"중복된 인벤토리 슬롯: {index}");
            }

            if (savedSlot.itemcnt <= 0)
            {
                throw new InvalidOperationException($"잘못된 아이템 개수: {savedSlot.itemName}");
            }

            if (string.IsNullOrEmpty(savedSlot.itemName) ||
                !itemDictionary.ContainsKey(savedSlot.itemName))
            {
                throw new InvalidOperationException($"아이템을 찾을 수 없습니다: {savedSlot.itemName}");
            }
        }

        // 기존 인벤토리 초기화
        InventoryManager.ClearInventory();

        // 저장된 슬롯 데이터 복원
        foreach (PlayerInventorySlot savedSlot in data.playerInventory)
        {
            Item item = itemDictionary[savedSlot.itemName];

            // 생체 데이터 추출기 상태 복원
            if (item.ItemPrefab != null && item.ItemPrefab.TryGetComponent<BioDataExtractor>(out _))
            {
                if (savedSlot.itemInstanceNum <= 0)
                {
                    throw new InvalidOperationException($"생체 데이터 추출기의 인스턴스 번호가 올바르지 않습니다. " + $"Slot: {savedSlot.slotIndex}");
                }

                BioDataExtractorData extractorData = new BioDataExtractorData
                {
                    currentBloodSegments = Mathf.Clamp(savedSlot.bloodSegments, 0, 3)
                };

                // 아이템 개별 상태 딕셔너리 복원
                StatableItemManager.Instance.UpdateSavedItemState(savedSlot.itemInstanceNum, extractorData);

                Debug.Log(
                    $"[SubmarineSaveHandler] 생체 데이터 추출기 복원\n" +
                    $"InstanceNum: {savedSlot.itemInstanceNum}\n" +
                    $"생체 데이터: {extractorData.currentBloodSegments}/3"
                );
            }

            // 인벤토리 슬롯 복원
            InventoryManager.RestoreInventorySlot(
                savedSlot.slotIndex,
                item,
                savedSlot.itemcnt,
                savedSlot.itemInstanceNum,
                savedSlot.itemUniqueID
            );
        }

        // 인벤토리 상호작용 UI 갱신
        InventoryManager.UpdateActionText();

        Debug.Log($"[SubmarineSaveHandler] 인벤토리 복원 완료 " + $"({data.playerInventory.Count}개 슬롯)");
    }

    /// <summary>
    /// 아이템 이름을 기준으로 Item 데이터 검색
    /// </summary>
    private Dictionary<string, Item> GetItemDictionary()
    {
        Dictionary<string, Item> itemDictionary = new Dictionary<string, Item>();

        Item[] allItems = Resources.LoadAll<Item>("Items");

        foreach (Item item in allItems)
        {
            if (item == null || string.IsNullOrEmpty(item.ItemName))
                continue;

            if (itemDictionary.ContainsKey(item.ItemName))
            {
                throw new InvalidOperationException($"중복된 아이템 이름: {item.ItemName}");
            }

            itemDictionary.Add(item.ItemName, item);
        }

        return itemDictionary;
    }
    #endregion

    #region 내부 및 심해 괴물
    /// <summary>
    /// 괴물 상태 저장
    /// </summary>
    private void SaveMonster(MonsterSaveData data)
    {
        if (InsideMonster != null)
        {
            data.insideMonsterPosition = new SerializableVector3(InsideMonster.position);

            data.insideMonsterRotation = new SerializableVector3(InsideMonster.eulerAngles);
        }

        data.isInsideMonsterBerserk = _inGameManager.IsAlerting; // 내부 괴물 폭주 상태 저장
        data.currentAlertArea = _inGameManager.CurrentAlertArea; // 경보 구역 저장
        data.currentDestroyEquipmentIndex = _inGameManager.CurrentDestroyEquipmentIndex; // 현재 파괴할 장치 인덱스 저장

        data.deepSeaMonsterTimerData = Radar.SaveMonsterTimerData();// 심해 괴물 타이머 저장
        data.torpedoHitCount = DeepSeaMonster.TorpedoHitCount;// 심해 괴물 어뢰 명중 횟수 저장
    }

    /// <summary>
    /// 내부 및 심해 괴물 상태 복원
    /// </summary>
    private void RestoreMonster(MonsterSaveData data)
    {
        // 내부 괴물 위치 및 회전 복원
        if (InnerMonster != null)
        {
            Vector3 savedPosition = data.insideMonsterPosition.ToVector3();

            Vector3 savedRotation = data.insideMonsterRotation.ToVector3();

            if (InnerMonster.Nav.isOnNavMesh)
            {
                InnerMonster.Nav.ResetPath();
            }

            if (!InnerMonster.Nav.Warp(savedPosition))
            {
                throw new InvalidOperationException(
                    $"내부 괴물 위치 복원 실패: {savedPosition}"
                );
            }

            InnerMonster.transform.eulerAngles = savedRotation;
        }

        // 심해 괴물 어뢰 명중 횟수 복원
        DeepSeaMonster.SetTorpedoHitCountAndApplyEffect(data.torpedoHitCount);

        // 심해 괴물 타이머 복원
        Radar.RestoreMonsterTimerData(data.deepSeaMonsterTimerData);
    }

    /// <summary>
    /// 모든 게임 상태 복원 완료 후 내부 괴물 폭주 시작
    /// </summary>
    private void RestoreMonsterRage(MonsterSaveData data)
    {
        _inGameManager.RestoreAlertState(
            data.isInsideMonsterBerserk,
            data.currentAlertArea,
            data.currentDestroyEquipmentIndex
        );
    }
    #endregion

    #region 헬리콥터
    private void SaveHelicopter(HelicopterSaveData data)
    {
        DeepSeaBridge bridge = DeepSeaBridge.Instance;

        if (bridge == null)
        {
            throw new InvalidOperationException("DeepSeaBridge가 존재하지 않습니다.");
        }

        data.hasContactedHQ = bridge.HasContactedHQ;
    }

    private void RestoreHelicopter(HelicopterSaveData data)
    {
        DeepSeaBridge.Instance.RestoreHQContactState(
            data.hasContactedHQ
        );
    }
    #endregion

    #region 목표
    private void SaveObjectives(ObjectiveSaveData data)
    {
        data.mainObjectives.Clear();
        data.subObjectives.Clear();

        foreach (var objective in objectiveManager.mainObjectives)
        {
            data.mainObjectives.Add(CloneObjective(objective));
        }

        foreach (var objective in objectiveManager.subObjectives)
        {
            data.subObjectives.Add(CloneObjective(objective));
        }
    }

    private void RestoreObjectives(ObjectiveSaveData data)
    {
        List<ObjectiveProgress> mainObjectives =
            new List<ObjectiveProgress>();

        List<ObjectiveProgress> subObjectives =
            new List<ObjectiveProgress>();

        foreach (var objective in data.mainObjectives)
        {
            mainObjectives.Add(CloneObjective(objective));
        }

        foreach (var objective in data.subObjectives)
        {
            subObjectives.Add(CloneObjective(objective));
        }

        objectiveManager.LoadObjectiveData(
            mainObjectives,
            subObjectives
        );
    }

    /// <summary>
    /// 목표 데이터 복사
    /// </summary>
    private ObjectiveProgress CloneObjective(ObjectiveProgress source)
    {
        return new ObjectiveProgress
        {
            objectiveName = source.objectiveName,
            localizationKey = source.localizationKey,
            isUnlocked = source.isUnlocked,
            isCompleted = source.isCompleted
        };
    }
    #endregion

    #region 플레이어 노트
    private void SavePlayerNote(SavePointData data)
    {
        if (PlayerNoteManager.instance == null)
            return;

        var currentData = PlayerNoteManager.instance.GetCurrentPlayerNoteData();

        if (currentData != null)
        {
            data.playerNoteData = currentData.Clone();
        }
    }

    private void RestorePlayerNote(SavePointData data)
    {
        if (PlayerNoteManager.instance == null || data.playerNoteData == null)
            return;

        PlayerNoteManager.instance.LoadPlayerNoteData(
            data.playerNoteData.Clone()
        );
    }
    #endregion

    #region 월드 아이템
    private void SaveWorldItems(WorldSaveData data)
    {
        data.worldItems.Clear();

        ItemPickUp[] items = _inGameManager.GetWorldItems();

        HashSet<string> usedIDs = new HashSet<string>();

        foreach (ItemPickUp item in items)
        {
            if (item == null || item.Item == null)
                continue;

            if (item.gameObject.scene != gameObject.scene)
                continue;

            if (!item.gameObject.activeInHierarchy)
                continue;

            // 괴물에게 꽂혀 있는 생체 데이터 추출기는 별도로 복원하므로 제외
            if (SpinalCord.IsBioDataExtractorAttached && item.gameObject == SpinalCord.ExtractedBioDataItem)
                continue;

            if (string.IsNullOrEmpty(item.uniqueID))
            {
                throw new InvalidOperationException($"고유 ID가 없는 아이템: {item.name}");
            }

            if (!usedIDs.Add(item.uniqueID))
            {
                throw new InvalidOperationException($"중복된 아이템 ID: {item.uniqueID}");
            }

            WorldItemSaveData savedItem = new WorldItemSaveData
            {
                itemName = item.Item.ItemName,
                uniqueID = item.uniqueID,

                isDropped = item.isDropped,
                isActive = item.gameObject.activeSelf,

                position = new SerializableVector3(item.transform.position),
                rotation = new SerializableVector3(item.transform.eulerAngles),
                scale = new SerializableVector3(item.transform.localScale)
            };

            // 생체 데이터 추출기 상태 저장
            if (item.TryGetComponent(out BioDataExtractor extractor))
            {
                savedItem.itemInstanceNum = extractor.ItemInstanceNum;
                savedItem.currentBloodSegments = extractor.CurrentBloodSegments;

                Debug.Log(
                    $"[SubmarineSaveHandler] 월드 생체 데이터 추출기 저장\n" +
                    $"UniqueID: {savedItem.uniqueID}\n" +
                    $"InstanceNum: {savedItem.itemInstanceNum}\n" +
                    $"생체 데이터: {savedItem.currentBloodSegments}/3"
                );
            }

            data.worldItems.Add(savedItem);
        }
    }

    /// <summary>
    /// 잠수함 내부 월드 아이템 상태 복원
    /// <para> - 기존 아이템의 위치 및 활성화 상태 복원 </para>
    /// <para> - 획득하거나 소비한 아이템 비활성화 </para>
    /// <para> - 런타임에 생성된 아이템 복원 </para>
    /// </summary>
    private void RestoreWorldItems(WorldSaveData data)
    {
        Dictionary<string, Item> itemDictionary = GetItemDictionary();

        // 비활성화된 아이템까지 포함하여 검색
        ItemPickUp[] items = _inGameManager.GetWorldItems();

        Dictionary<string, ItemPickUp> worldItemDictionary = new Dictionary<string, ItemPickUp>();

        // 현재 씬에 존재하는 아이템을 ID 기준으로 등록
        foreach (ItemPickUp item in items)
        {
            if (item == null || item.Item == null)
                continue;

            if (item.gameObject.scene != gameObject.scene)
                continue;

            if (string.IsNullOrWhiteSpace(item.uniqueID))
            {
                // 비활성화된 퍼즐용 오브젝트 등은 제외
                if (!item.gameObject.activeInHierarchy)
                    continue;

                throw new InvalidOperationException($"고유 ID가 없는 아이템: {item.name}");
            }

            if (worldItemDictionary.ContainsKey(item.uniqueID))
            {
                throw new InvalidOperationException($"중복된 월드 아이템 ID: {item.uniqueID}");
            }

            worldItemDictionary.Add(item.uniqueID, item);
        }

        // 저장된 아이템 ID 목록
        HashSet<string> savedIDs = new HashSet<string>();

        // 복원 전 저장 데이터 검증
        foreach (WorldItemSaveData savedItem in data.worldItems)
        {
            if (savedItem == null || string.IsNullOrWhiteSpace(savedItem.uniqueID))
            {
                throw new InvalidOperationException("잘못된 월드 아이템 저장 데이터입니다.");
            }

            if (!savedIDs.Add(savedItem.uniqueID))
            {
                throw new InvalidOperationException($"중복된 아이템 저장 데이터: {savedItem.uniqueID}");
            }

            if (string.IsNullOrEmpty(savedItem.itemName) ||
                !itemDictionary.ContainsKey(savedItem.itemName))
            {
                throw new InvalidOperationException($"아이템 데이터를 찾을 수 없습니다: {savedItem.itemName}");
            }

            if (worldItemDictionary.TryGetValue(
                savedItem.uniqueID, out ItemPickUp existingItem))
            {
                if (existingItem.Item.ItemName != savedItem.itemName)
                {
                    throw new InvalidOperationException($"아이템 종류 불일치: {savedItem.uniqueID}");
                }
            }
            else if (itemDictionary[savedItem.itemName].ItemPrefab == null)
            {
                throw new InvalidOperationException($"아이템 프리팹이 없습니다: {savedItem.itemName}");
            }
        }

        int restoredCount = 0;
        int spawnedCount = 0;
        int removedCount = 0;

        // 저장된 월드 아이템 복원
        foreach (WorldItemSaveData savedItem in data.worldItems)
        {
            ItemPickUp targetItem;

            // 기존 씬에 존재하는 아이템인지 확인
            if (worldItemDictionary.TryGetValue(
                savedItem.uniqueID, out ItemPickUp existingItem))
            {
                targetItem = existingItem;

                restoredCount++;
            }
            else
            {
                // 런타임에 생성되었거나 드롭된 아이템 생성
                Item itemData = itemDictionary[savedItem.itemName];

                targetItem = SpawnSavedWorldItem(itemData, savedItem);

                spawnedCount++;
            }

            // 아이템 상태 복원
            ApplyWorldItemState(targetItem, savedItem);
        }

        // 저장 목록에 없는 아이템 비활성화
        foreach (var pair in worldItemDictionary)
        {
            if (savedIDs.Contains(pair.Key))
                continue;

            pair.Value.gameObject.SetActive(false);

            removedCount++;
        }

        Debug.Log(
            $"[SubmarineSaveHandler] 월드 아이템 복원 완료\n" +
            $"기존 아이템 복원: {restoredCount}개\n" +
            $"새로 생성된 아이템: {spawnedCount}개\n" +
            $"비활성화된 아이템: {removedCount}개"
        );
    }

    /// <summary>
    /// 저장 데이터를 기반으로 월드 아이템 생성
    /// </summary>
    private ItemPickUp SpawnSavedWorldItem(Item itemData, WorldItemSaveData savedItem)
    {
        GameObject spawnedObject = Instantiate(
            itemData.ItemPrefab,
            savedItem.position.ToVector3(),
            Quaternion.Euler(savedItem.rotation.ToVector3())
        );

        if (!spawnedObject.TryGetComponent(out ItemPickUp itemPickUp))
        {
            Destroy(spawnedObject);

            throw new InvalidOperationException(
                $"ItemPickUp 컴포넌트가 없습니다: {savedItem.itemName}"
            );
        }

        // 새로운 ID를 생성하지 않고 기존 저장 ID 사용
        itemPickUp.uniqueID = savedItem.uniqueID;
        itemPickUp.isDropped = savedItem.isDropped;

        Debug.Log(
            $"[SubmarineSaveHandler] 월드 아이템 생성: " +
            $"{savedItem.itemName} / {savedItem.uniqueID}"
        );

        return itemPickUp;
    }

    /// <summary>
    /// 월드 아이템의 저장된 상태 적용
    /// </summary>
    private void ApplyWorldItemState(ItemPickUp item, WorldItemSaveData data)
    {
        // 아이템 정보 복원
        item.uniqueID = data.uniqueID;
        item.isDropped = data.isDropped;

        Transform itemTransform = item.transform;

        // 바닥에 버린 아이템은 기존 부모에서 분리
        if (data.isDropped)
        {
            itemTransform.SetParent(null, true);
        }

        // 위치 및 회전 복원
        itemTransform.SetPositionAndRotation(
            data.position.ToVector3(),
            Quaternion.Euler(data.rotation.ToVector3())
        );

        // 크기 복원
        itemTransform.localScale = data.scale.ToVector3();

        // 기존 물리 이동 초기화
        if (item.TryGetComponent(out Rigidbody rb))
        {
            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        // 생체 데이터 추출기 상태 복원
        if (item.TryGetComponent(out BioDataExtractor extractor))
        {
            // 아이템 인스턴스 번호 복원
            extractor.ItemInstanceNum = data.itemInstanceNum;

            // 생체 데이터 잔여량 복원
            BioDataExtractorData extractorData = new BioDataExtractorData
            {
                currentBloodSegments = Mathf.Clamp(data.currentBloodSegments, 0, 3)
            };

            extractor.SetStateData(extractorData);

            Debug.Log(
                $"[SubmarineSaveHandler] 월드 생체 데이터 추출기 복원\n" +
                $"UniqueID: {data.uniqueID}\n" +
                $"InstanceNum: {extractor.ItemInstanceNum}\n" +
                $"생체 데이터: {extractor.CurrentBloodSegments}/3"
            );
        }

        // 활성화 상태 복원
        item.gameObject.SetActive(data.isActive);
    }

    #endregion

    #region 문
    /// <summary>
    /// 잠수함 내부의 모든 문 상태 저장
    /// </summary>
    private void SaveDoors(WorldSaveData data)
    {
        data.doorStates.Clear();

        HashSet<string> usedIDs = new HashSet<string>();

        foreach (Door door in Doors)
        {
            if (door == null)
                continue;

            // 고유 ID 검사
            if (string.IsNullOrWhiteSpace(door.UniqueID))
            {
                throw new InvalidOperationException(
                    $"고유 ID가 없는 문: {door.name}"
                );
            }

            // 중복 ID 검사
            if (!usedIDs.Add(door.UniqueID))
            {
                throw new InvalidOperationException(
                    $"중복된 문 ID: {door.UniqueID}"
                );
            }

            // 문 상태 저장
            data.doorStates.Add(door.GetSaveData());
        }

        Debug.Log(
            $"[SubmarineSaveHandler] 문 상태 저장 완료 " +
            $"({data.doorStates.Count}개)"
        );
    }

    /// <summary>
    /// 잠수함 내부의 모든 문 상태 복원
    /// </summary>
    private void RestoreDoors(WorldSaveData data)
    {
        // 고유 ID를 기준으로 문 검색용 딕셔너리 생성
        Dictionary<string, Door> doorDictionary = new Dictionary<string, Door>();

        foreach (Door door in Doors)
        {
            if (door == null)
                continue;

            if (string.IsNullOrWhiteSpace(door.UniqueID))
            {
                throw new InvalidOperationException(
                    $"고유 ID가 없는 문: {door.name}"
                );
            }

            if (doorDictionary.ContainsKey(door.UniqueID))
            {
                throw new InvalidOperationException(
                    $"중복된 문 ID: {door.UniqueID}"
                );
            }

            doorDictionary.Add(door.UniqueID, door);
        }

        // 저장 데이터 검증
        HashSet<string> savedIDs = new HashSet<string>();

        foreach (DoorSaveData savedDoor in data.doorStates)
        {
            if (savedDoor == null ||
                string.IsNullOrWhiteSpace(savedDoor.uniqueID))
            {
                throw new InvalidOperationException(
                    "잘못된 문 저장 데이터입니다."
                );
            }

            if (!savedIDs.Add(savedDoor.uniqueID))
            {
                throw new InvalidOperationException(
                    $"중복된 문 저장 데이터: {savedDoor.uniqueID}"
                );
            }

            if (!doorDictionary.ContainsKey(savedDoor.uniqueID))
            {
                throw new InvalidOperationException(
                    $"복원할 문을 찾을 수 없습니다: {savedDoor.uniqueID}"
                );
            }
        }

        // 모든 검증이 완료된 후 문 상태 복원
        foreach (DoorSaveData savedDoor in data.doorStates)
        {
            Door door = doorDictionary[savedDoor.uniqueID];

            door.RestoreSaveData(savedDoor);
        }

        // 탈출실 자물쇠 상태 복원
        escapeRoomDoorLock.RestoreLockState();

        Debug.Log(
            $"[SubmarineSaveHandler] 문 상태 복원 완료 " +
            $"({data.doorStates.Count}개)"
        );
    }
    #endregion

    #region 퍼즐
    /// <summary>
    /// 잠수함 퍼즐 진행 상태 저장
    /// </summary>
    private void SavePuzzle(PuzzleSaveData data)
    {
        // 선원실 탈출
        data.isCrewRoomEscaped = crewKeyPadController.IsUnlocked;

        // 전력
        data.isPowerRestored = powerSwitch.IsPowerRestored;
        data.isPowerOn = powerSwitch.IsPowerOn;

        // 어뢰 발사 횟수
        data.torpedoLaunchCount = Radar.CurrentTorpedoIndex;

        // 심해 괴물 어뢰 명중 여부
        data.isTorpedoFireSuccess = _inGameManager.IsFireSuccess;

        // 레이더 고장 여부
        data.isRadarBroken = radarControlPanel.IsBroken;

        // 본부 잠수함 어뢰 명중 여부
        data.isHQSubmarineHit = Radar.IsHQSubmarineHit;

        // 본부 통신 상태
        data.isSOSSuccessed = telegraphKey.IsSuccessed;

        data.hasSentSOS = telegraphKey.HasSentSOS;

        // 본부 잠수함 이탈 여부
        data.isSubmarineLeft = telegraphKey.IsSubmarineLeft;

        // 레이더 고장 여부
        data.isRadarBroken = radarControlPanel.IsBroken;

        // 어뢰 수동 탑재 모드 여부
        data.isTorpedoManualMode = !torpedoAutoLoadSwitch.IsSwitchOn;

        // 현재 어뢰 상태
        data.currentTorpedoState = Radar.CurrentTorpedoState;

        // 어뢰 장전 퍼즐 상태
        torpedoLoadPanel.SaveLoadState(data);

        // 백룸 탈출 상태
        data.isBackroomEscaped = Backroom.IsBackroomEscaped;

        // 괴물 생체 데이터 추출 여부
        data.isMutationDataExtracted = SpinalCord.IsMutationDataExtracted;

        // 생체 데이터 추출기가 괴물에게 꽂혀 있는지 여부
        data.isBioDataExtractorAttached = SpinalCord.IsBioDataExtractorAttached;

        // 생체 데이터 추출기 개별 정보
        data.bioDataExtractorInstanceNum = SpinalCord.ExtractorInstanceNum;
        data.bioDataExtractorUniqueID = SpinalCord.ExtractorUniqueID;
    }

    private void RestorePuzzle(PuzzleSaveData data)
    {
        // 선원실 키패드 퍼즐 복원
        if (data.isCrewRoomEscaped)
        {
            crewKeyPadController.ForceOpen();
        }

        // 전력 복구 및 전원 상태
        powerSwitch.RestorePowerState(data.isPowerRestored, data.isPowerOn);

        // 레이더 패널 전력 상태 복원
        radarControlPanel.RestorePowerState(data.isPowerOn);

        // 레이더 고장 상태 복원
        radarControlPanel.RestoreBrokenState(data.isRadarBroken);

        // 어뢰 발사 횟수 복원
        Radar.RestoreTorpedoLaunchCount(data.torpedoLaunchCount);

        // 어뢰 자동 탑재 스위치 상태 복원
        torpedoAutoLoadSwitch.RestoreSwitchState(data.isTorpedoManualMode);

        // 어뢰 장전 퍼즐 상태 복원
        torpedoLoadPanel.RestoreLoadState(data);

        // 레이더 어뢰 상태 복원
        if (data.torpedoLaunchCount < 3)
        {
            Radar.SetCurrentTorpedoState(data.currentTorpedoState);
        }

        // 심해 괴물 어뢰 명중 여부 복원
        _inGameManager.IsFireSuccess = data.isTorpedoFireSuccess;

        // 본부 통신 상태 복원
        telegraphKey.RestoreCommunicationState(
            data.isSOSSuccessed,
            data.hasSentSOS,
            data.isSubmarineLeft
        );

        // 본부 잠수함 상태 복원
        Radar.RestoreHQSubmarineState(data.isSubmarineLeft, data.isHQSubmarineHit);

        // 백룸 탈출 상태 복원
        Backroom.RestoreBackroomState(data.isBackroomEscaped);

        Debug.Log("[SubmarineSaveHandler] 퍼즐 상태 복원 완료");
    }
    #endregion

    #region 실험실
    /// <summary>
    /// 실험실 기구 내부 재료 저장
    /// </summary>
    private void SaveLabEquipment(WorldSaveData data)
    {
        // 시험관 저장
        data.testTubeStates = new LabEquipmentSaveData[testTubes.Length];

        for (int i = 0; i < testTubes.Length; i++)
        {
            if (testTubes[i] == null)
            {
                throw new InvalidOperationException($"시험관 참조 누락: {i}");
            }

            data.testTubeStates[i] = testTubes[i].GetSaveData();
        }

        // 페트리 접시 저장
        data.petriDishStates = new LabEquipmentSaveData[petriDishes.Length];

        for (int i = 0; i < petriDishes.Length; i++)
        {
            if (petriDishes[i] == null)
            {
                throw new InvalidOperationException($"페트리 접시 참조 누락: {i}");
            }

            data.petriDishStates[i] = petriDishes[i].GetSaveData();
        }

        Debug.Log(
            $"[SubmarineSaveHandler] 실험 기구 저장 완료\n" +
            $"시험관: {testTubes.Length}개\n" +
            $"페트리 접시: {petriDishes.Length}개"
        );
    }

    /// <summary>
    /// 실험실 기구 내부 재료 복원
    /// </summary>
    private void RestoreLabEquipment(WorldSaveData data)
    {
        // Resources/Items에 존재하는 아이템 검색
        Dictionary<string, Item> itemDictionary = GetItemDictionary();

        // 시험관 복원
        if (data.testTubeStates != null)
        {
            int count = Mathf.Min(
                testTubes.Length,
                data.testTubeStates.Length
            );

            for (int i = 0; i < count; i++)
            {
                if (testTubes[i] == null)
                {
                    throw new InvalidOperationException($"시험관 참조 누락: {i}");
                }

                testTubes[i].RestoreSaveData(data.testTubeStates[i], itemDictionary);
            }
        }

        // 페트리 접시 복원
        if (data.petriDishStates != null)
        {
            int count = Mathf.Min(
                petriDishes.Length,
                data.petriDishStates.Length
            );

            for (int i = 0; i < count; i++)
            {
                if (petriDishes[i] == null)
                {
                    throw new InvalidOperationException($"페트리 접시 참조 누락: {i}");
                }

                petriDishes[i].RestoreSaveData(
                    data.petriDishStates[i],
                    itemDictionary
                );
            }
        }

        // 실험 기구 슬롯 UI 갱신
        SampleSlotUIManager.Instance?.UpdateSampleUI();

        Debug.Log("[SubmarineSaveHandler] 실험 기구 재료 복원 완료");
    }
    #endregion

    #region 가구
    /// <summary>
    /// 캐비넷 잠금 상태 저장
    /// </summary>
    private void SaveFurniture(WorldSaveData data)
    {
        data.cabinetLockStates = new CabinetLockType[lockableCabinets.Length];

        for (int i = 0; i < lockableCabinets.Length; i++)
        {
            data.cabinetLockStates[i] = lockableCabinets[i].LockType;
        }
    }

    /// <summary>
    /// 캐비넷 잠금 상태 복원
    /// </summary>
    private void RestoreFurniture(WorldSaveData data)
    {
        if (data.cabinetLockStates == null)
            return;

        int count = Mathf.Min(lockableCabinets.Length, data.cabinetLockStates.Length);

        for (int i = 0; i < count; i++)
        {
            lockableCabinets[i].RestoreLockState(data.cabinetLockStates[i]);
        }
    }

    #endregion
}