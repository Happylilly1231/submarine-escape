/// <summary>
/// 씬별 저장 및 복원 공통 인터페이스
/// </summary>
public interface ISaveSceneHandler
{
    string SceneName { get; }

    // 현재 씬의 상태를 세이브 데이터에 기록
    void SaveState(SavePointData data);

    // 세이브 데이터를 현재 씬에 적용
    void RestoreState(SavePointData data);
}