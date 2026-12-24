using System;

[Serializable]
public class LabEquipmentSaveData
{
    // 슬롯별 샘플 데이터
    public string[] sampleNames = new string[6];

    // 시험관 내부 괴물의 피
    public bool hasMonsterBlood;

    // 조합 결과물 여부
    public bool isResult;

    // 치료제 분석 결과
    public bool isSuccess;
    public bool isH1;
    public bool isH2S1;

    // 페트리 접시 괴물의 피 상태
    public bool isMonsterBloodDropped;
    public bool isMonsterBloodMixed;
}