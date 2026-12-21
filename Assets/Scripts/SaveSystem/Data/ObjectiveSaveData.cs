using System;
using System.Collections.Generic;

[Serializable]
public class ObjectiveSaveData
{
    // 메인 목표 진행 상태
    public List<ObjectiveProgress> mainObjectives = new List<ObjectiveProgress>();

    // 서브 목표 진행 상태
    public List<ObjectiveProgress> subObjectives = new List<ObjectiveProgress>();
}