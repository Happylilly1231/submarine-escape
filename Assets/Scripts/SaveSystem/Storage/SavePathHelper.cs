using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SavePathHelper
{
    /// <summary>
    /// 현재 플랫폼의 유저 아이디를 가져왔는지 여부 반환
    /// </summary>
    /// <returns></returns>
    public static bool HasValidPlatformUserId()
    {
#if PLATFORM_STEAM
        return SteamManager.Instance != null && !string.IsNullOrEmpty(SteamManager.Instance.UserSteamId);
#elif PLATFORM_STOVE
        return StovePCSDK3Manager.Instance != null && !string.IsNullOrEmpty(StovePCSDK3Manager.Instance.UserStoveId);
#else
        return true; // 에디터 및 테스트 빌드(Test 폴더)
#endif
    }

    /// <summary>
    /// 세이브 폴더 경로 얻기 (스팀, 스토브, 테스트 분리)
    /// </summary>
    /// <returns></returns>
    public static string GetSaveFolderPath()
    {
        string platformFolder = "Test";
        string userId = string.Empty;

#if PLATFORM_STEAM
        platformFolder = "Steam";
        if (SteamManager.Instance != null)
        {
            userId = SteamManager.Instance.UserSteamId;
        }
#elif PLATFORM_STOVE
        platformFolder = "Stove";
        if (StovePCSDK3Manager.Instance != null)
        {
            userId = StovePCSDK3Manager.Instance.UserStoveId;
        }
#endif

        // userId를 얻었을 때만 플랫폼 폴더 안에 해당 아이디로 폴더 경로 지정 / 얻지 못하거나 테스트용일 때는 그냥 플랫폼 폴더를 경로로 지정
        string path = string.IsNullOrEmpty(userId)
            ? Path.Combine(Application.persistentDataPath, "Saves", platformFolder)
            : Path.Combine(Application.persistentDataPath, "Saves", platformFolder, userId);

        // 플랫폼 빌드인데 아직 유저 ID를 받아오기 전이라면 폴더를 미리 생성하지 않음
        if (HasValidPlatformUserId() && !Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }

        return path;
    }
}