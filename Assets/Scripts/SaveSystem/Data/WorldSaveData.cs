using System;
using System.Collections.Generic;

[Serializable]
public class WorldSaveData
{
    // 문 상태
    public List<DoorSaveData> doorStates = new List<DoorSaveData>();

    // 캐비넷 잠금 상태
    public CabinetLockType[] cabinetLockStates;

    // 월드 아이템 상태
    public List<WorldItemSaveData> worldItems = new List<WorldItemSaveData>();

    // 실험실 시험관
    public LabEquipmentSaveData[] testTubeStates;

    // 실험실 페트리 접시
    public LabEquipmentSaveData[] petriDishStates;
}

/// <summary>
/// 문 상태 데이터
/// </summary>
[Serializable]
public class DoorSaveData
{
    public string uniqueID;  // 문 고유 ID

    public bool isDestroyed;
    public bool isOpened;
    public bool isLocked;
    public bool isAdditionalLocked;
    public bool isRepairNeed;

    public SerializableVector3 localRotation;
}

/// <summary>
/// 씬에 존재하는 아이템 데이터
/// </summary>
[Serializable]
public class WorldItemSaveData
{
    public string itemName;
    public string uniqueID;

    public bool isDropped;
    public bool isActive = true;

    public SerializableVector3 position;
    public SerializableVector3 rotation;
    public SerializableVector3 scale;

    public int itemInstanceNum; // 개별 아이템 상태
    public int currentBloodSegments; // 생체 데이터 추출기 잔여량
}