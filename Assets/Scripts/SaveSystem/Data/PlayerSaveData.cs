using System;
using System.Collections.Generic;

[Serializable]
public class PlayerSaveData
{
    // 플레이어 Transform
    public SerializableVector3 playerPosition;
    public SerializableVector3 playerRotation;

    // 플레이어 스탯
    public PlayerStatsData playerStats = new PlayerStatsData();

    // 인벤토리
    public List<PlayerInventorySlot> playerInventory = new List<PlayerInventorySlot>();

    // 괴물화 상태
    public int mutationStage;
    public bool isCureInjected;
}

/// <summary>
/// 플레이어 스탯 데이터
/// </summary>
[Serializable]
public class PlayerStatsData
{
    public float hp;
    public float stamina;
}

/// <summary>
/// 플레이어 인벤토리 슬롯 데이터
/// </summary>
[Serializable]
public class PlayerInventorySlot
{
    public int slotIndex;       // 인벤토리 슬롯 번호
    public string itemName;     // 아이템 이름
    public int itemcnt;         // 아이템 개수
    public int itemInstanceNum; // 아이템 인스턴스 번호
    public string itemUniqueID;  // 월드 아이템 고유 ID
    public int bloodSegments; // 생체 데이터 추출기 잔여랑 (0~3)
}