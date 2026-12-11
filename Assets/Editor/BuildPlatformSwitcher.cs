#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class BuildPlatformSwitcher
{
    private const string STEAM_SYMBOL = "PLATFORM_STEAM";
    private const string STOVE_SYMBOL = "PLATFORM_STOVE";

    [MenuItem("Build/Steam용 빌드 설정")]
    public static void SetSteam()
    {
        UpdateSymbols(STEAM_SYMBOL);
        Debug.Log("빌드 타겟이 [STEAM]으로 전환되었습니다.");
    }

    [MenuItem("Build/Stove용 빌드 설정")]
    public static void SetStove()
    {
        UpdateSymbols(STOVE_SYMBOL);
        Debug.Log("빌드 타겟이 [STOVE]로 전환되었습니다.");
    }

    [MenuItem("Build/일반 테스트용 빌드 설정")]
    public static void SetNone()
    {
        UpdateSymbols(null);
        Debug.Log("빌드 타겟이 [일반 테스트 모드]로 전환되었습니다.");
    }

    private static void UpdateSymbols(string targetPlatformSymbol)
    {
        // 현재 설정된 모든 심볼을 리스트로 가져오기
        string currentSymbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
        List<string> symbolList = currentSymbols.Split(';')
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();

        // 기존 플랫폼 심볼만 제거 (UNITY_POST_PROCESSING_STACK_V2, DOTWEEN 등은 그대로 유지)
        symbolList.Remove(STEAM_SYMBOL);
        symbolList.Remove(STOVE_SYMBOL);

        // 선택한 플랫폼 심볼 추가
        if (!string.IsNullOrEmpty(targetPlatformSymbol) && !symbolList.Contains(targetPlatformSymbol))
        {
            symbolList.Add(targetPlatformSymbol);
        }

        // 세미콜론(;)으로 다시 합쳐서 적용
        string newSymbols = string.Join(";", symbolList);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Standalone, newSymbols);
    }
}
#endif