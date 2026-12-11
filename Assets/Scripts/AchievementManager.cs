using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum GameAchievementID
{
    ESCAPE_CREW_ROOM,
    TORPEDO_HIT_MONSTER,
    TORPEDO_HIT_HQ,
    BACKROOM_ESCAPE,
    CURE_INJECTED,
    HQ_CONTACTED,
    SUBMARINE_ESCAPE,
    DEEPSEA_ESCAPE,
    MUTATION_ABILITY,
    INSIDE_MONSTER_KILLED,
    DEEPSEA_MONSTER_KILLED,
    SACRIFICED,
    GAS_BOMB_DETONATED,
    HELICOPTER_HIJACKED,
    VANISHED_WITHOUT_TRACE
}

/// <summary>
/// 도전과제 달성 통합 매니저 (씬에 없어도 됨. 함수 static으로 구현됨)
/// </summary>
public class AchievementManager
{
    /// <summary>
    /// 도전과제 달성
    /// </summary>
    public static void UnlockAchievement(GameAchievementID id)
    {
#if PLATFORM_STEAM
        if (SteamManager.Instance != null)
        {
            // 스팀은 앞에 ACH_ 만 붙여서 전달
            string steamApiName = "ACH_" + id.ToString();
            SteamManager.Instance.UnlockAchievement(steamApiName);
        }
        else
        {
            Debug.Log($"현재 씬에 스팀 매니저 인스턴스가 없어 {id} 도전 과제를 달성할 수 없습니다.");
        }
#elif PLATFORM_STOVE
        if (StovePCSDK3Manager.Instance != null)
        {
            string stoveStatId = id.ToString();
            StovePCSDK3Manager.Instance.UnlockAchievement(stoveStatId);
        }
        else
        {
            Debug.Log($"현재 씬에 스토브 매니저 인스턴스가 없어 {id} 도전 과제를 달성할 수 없습니다.");
        }
#else
        Debug.Log($"[Editor/Test] 도전과제 달성: {id}");
#endif
    }
}
