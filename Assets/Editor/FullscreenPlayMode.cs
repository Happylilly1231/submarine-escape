#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class FullscreenPlayMode
{
    private const string EnabledPrefKey = "FullscreenPlayMode_AutoEnabled";
    private const string AutoToggleMenuPath = "Window/Auto Fullscreen on Play";
    private const string ManualToggleMenuPath = "Window/Toggle Fullscreen Game View %&A";
    private const float ToolbarOffset = 22f;

    private static readonly Type GameViewType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
    private static EditorWindow _fullscreenPopup;

    public static bool IsAutoEnabled
    {
        get => EditorPrefs.GetBool(EnabledPrefKey, false);
        set => EditorPrefs.SetBool(EnabledPrefKey, value);
    }

    static FullscreenPlayMode()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem(AutoToggleMenuPath)]
    private static void ToggleAutoFullscreen()
    {
        IsAutoEnabled = !IsAutoEnabled;
        Menu.SetChecked(AutoToggleMenuPath, IsAutoEnabled);
    }

    [MenuItem(AutoToggleMenuPath, true)]
    private static bool ValidateToggleAutoFullscreen()
    {
        Menu.SetChecked(AutoToggleMenuPath, IsAutoEnabled);
        return true;
    }

    [MenuItem(ManualToggleMenuPath)]
    public static void ToggleFullscreen()
    {
        if (_fullscreenPopup != null)
            CloseFullscreen();
        else
            OpenFullscreen();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (!IsAutoEnabled) return;

        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            EditorApplication.delayCall += OpenFullscreen;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.delayCall += CloseFullscreen;
        }
    }

    private static void OpenFullscreen()
    {
        if (_fullscreenPopup != null || GameViewType == null) return;

        // 기존 GameView의 해상도(Aspect/Size) 설정만 복사
        int sizeIndex = -1;
        UnityEngine.Object[] existingViews = Resources.FindObjectsOfTypeAll(GameViewType);
        if (existingViews.Length > 0 && existingViews[0] is EditorWindow originalView)
        {
            sizeIndex = GetSelectedSizeIndex(originalView);
        }

        _fullscreenPopup = (EditorWindow)ScriptableObject.CreateInstance(GameViewType);
        if (sizeIndex >= 0)
        {
            SetSelectedSizeIndex(_fullscreenPopup, sizeIndex);
        }

        // 상단 툴바 숨김 처리
        PropertyInfo showToolbarProp = GameViewType.GetProperty("showToolbar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        bool toolbarHidden = false;
        if (showToolbarProp != null && showToolbarProp.CanWrite)
        {
            showToolbarProp.SetValue(_fullscreenPopup, false);
            toolbarHidden = true;
        }

        _fullscreenPopup.ShowPopup();

        float offset = toolbarHidden ? 0f : ToolbarOffset;
        _fullscreenPopup.position = new Rect(0, -offset, Screen.currentResolution.width, Screen.currentResolution.height + offset);
        _fullscreenPopup.Focus();
    }

    private static void CloseFullscreen()
    {
        if (_fullscreenPopup == null) return;

        // 전체 화면 중 해상도 설정을 바꿨다면 원래 GameView에도 반영
        int currentSizeIndex = GetSelectedSizeIndex(_fullscreenPopup);
        _fullscreenPopup.Close();
        _fullscreenPopup = null;

        UnityEngine.Object[] existingViews = Resources.FindObjectsOfTypeAll(GameViewType);
        if (existingViews.Length > 0 && existingViews[0] is EditorWindow originalView)
        {
            if (currentSizeIndex >= 0)
            {
                SetSelectedSizeIndex(originalView, currentSizeIndex);
            }
            originalView.Focus();
            originalView.Repaint();
        }
    }

    private static int GetSelectedSizeIndex(EditorWindow view)
    {
        PropertyInfo prop = GameViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return prop != null && prop.CanRead ? (int)prop.GetValue(view) : -1;
    }

    private static void SetSelectedSizeIndex(EditorWindow view, int index)
    {
        PropertyInfo prop = GameViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(view, index);
        }
    }
}
#endif
