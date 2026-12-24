using System;

[Serializable]
public class SavePointData
{
    // 세이브 포인트 기본 정보
    public ESavePointType savePointType;
    public bool isUnlocked;
    public string saveDate;
    public float playTime;
    public string sceneName;

    // 세이브 포인트 저장 순서
    public int saveOrder;

    // 플레이어
    public PlayerSaveData playerData = new PlayerSaveData();

    // 괴물
    public MonsterSaveData monsterData = new MonsterSaveData();

    // 헬리콥터
    public HelicopterSaveData helicopterData = new HelicopterSaveData();

    // 퍼즐
    public PuzzleSaveData puzzleData = new PuzzleSaveData();

    // 월드 환경
    public WorldSaveData worldData = new WorldSaveData();

    // 목표
    public ObjectiveSaveData objectiveData = new ObjectiveSaveData();

    // 플레이어 노트
    public PlayerNoteData playerNoteData;

    // 심해
    public DeepSeaSaveData deepSeaData = new DeepSeaSaveData();
}