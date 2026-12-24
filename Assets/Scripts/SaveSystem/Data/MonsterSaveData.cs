using System;

[Serializable]
public class MonsterSaveData
{
    // 내부 괴물 Transform
    public SerializableVector3 insideMonsterPosition;
    public SerializableVector3 insideMonsterRotation;

    // 내부 괴물 폭주 여부
    public bool isInsideMonsterBerserk;

    // 경보 및 폭주 목적지
    public AlertArea currentAlertArea = AlertArea.None;
    public int currentDestroyEquipmentIndex = -1;

    // 심해 괴물 어뢰 명중 횟수
    public int torpedoHitCount;

    // 잠수함 레이더의 심해 괴물 타이머
    public DeepSeaMonsterTimerData deepSeaMonsterTimerData = new DeepSeaMonsterTimerData();
}

/// <summary>
/// 레이더에서 사용하는 데이터
/// </summary>
[Serializable]
public class DeepSeaMonsterTimerData
{
    public bool isUpdateStart; // 레이더 업데이트 시작 여부
    public bool isCurrentActive = true; // 접근 중인지 후퇴 중인지

    public int currentMonsterPeriodIndex; // 현재 접근 주기
    public float currentMonsterAppearTime; // 현재 심해 괴물 등장 시간
    public float monsterStartAngle = 50f; // 레이더상 등장 위치

    public float bonusMonsterTime; // 통신으로 누적된 가속 시간
    public float currentSpeedMultiplier = 1f; // 현재 접근 속도 배율

    public int lastShakeMinute = -1; // 마지막 충격 연출 시간
    public float monsterReappearTime = -1f; // 심해 괴물 재등장 예정 인게임 시간
}