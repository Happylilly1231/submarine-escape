using System;

[Serializable]
public class PuzzleSaveData
{
    // 선원실 탈출
    public bool isCrewRoomEscaped;

    // 전력 복구
    public bool isPowerRestored;
    public bool isPowerOn;

    // 어뢰관 장전
    public bool isTorpedoLoaded;

    // 레이더 고장 여부
    public bool isRadarBroken;

    // 어뢰 발사
    public int torpedoLaunchCount;
    public bool isTorpedoFireSuccess;
    public bool isHQSubmarineHit;

    // 본부 통신
    public bool isSOSSuccessed;
    public bool hasCompletedFirstResponse;
    public bool isSubmarineLeft;

    // 백룸 탈출
    public bool isBackroomEscaped;
    public bool isMutationDataExtracted;

    // 생체 데이터 추출기
    public int bioDataExtractorInstanceNum;
    public string bioDataExtractorUniqueID;

    // 잠수함 탈출
    public bool isSubmarineEscaped;
}