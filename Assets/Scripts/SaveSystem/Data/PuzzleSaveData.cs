using System;

[Serializable]
public class PuzzleSaveData
{
    // 선원실 탈출
    public bool isCrewRoomEscaped;

    // 전력 복구
    public bool isPowerRestored;
    public bool isPowerOn;

    // 레이더 고장 여부
    public bool isRadarBroken;

    // 어뢰 발사
    public int torpedoLaunchCount;
    public bool isTorpedoFireSuccess;
    public bool isHQSubmarineHit;

    // 어뢰관 장전
    public bool isTorpedoManualMode; // 어뢰 수동 탑재 모드 여부
    public bool isTorpedoLoadCompleted; // 어뢰 장전 퍼즐 완료 여부
    public TorpedoState currentTorpedoState; // 현재 어뢰 상태 (정상, 비정상, 미장전)
    public int loadedTorpedoTubeNum; // 장전된 어뢰 발사관 번호
    public SerializableVector3 loadedTorpedoPosition; // 장전된 어뢰의 로컬 위치 및 회전
    public SerializableVector3 loadedTorpedoRotation;
    public bool isTorpedoScrewTightened; // 2번 어뢰 발사관 나사 조임 여부


    // 본부 통신
    public bool isSOSSuccessed;
    public bool hasSentSOS;
    public bool isSubmarineLeft;

    // 백룸 탈출
    public bool isBackroomEscaped;
    public bool isMutationDataExtracted;

    // 생체 데이터 추출기
    public int bioDataExtractorInstanceNum;
    public string bioDataExtractorUniqueID;
    public bool isBioDataExtractorAttached; // 생체 데이터 추출기가 괴물에게 꽂혀 있는지 여부

    // 잠수함 탈출
    public bool isSubmarineEscaped;
}