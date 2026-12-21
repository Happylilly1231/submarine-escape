using System;

[Serializable]
public class HelicopterSaveData
{
    public bool hasContactedHQ;      // 본부 통신 여부
    public float hqContactTime = -1f; // 본부 통신 성공 시간
}