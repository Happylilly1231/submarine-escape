using System;
using System.Collections.Generic;

[Serializable]
public class SavePointDataCollection
{
    public const int CurrentVersion = 0;

    // 세이브 데이터 구조 버전
    public int saveVersion;

    // 전체 세이브 포인트 목록
    public List<SavePointData> savePointList = new List<SavePointData>();
}
