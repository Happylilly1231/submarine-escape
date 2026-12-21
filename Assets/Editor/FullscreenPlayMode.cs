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
    private const string PopupWindowTitle = "FullscreenPopup_Internal";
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
        AssemblyReloadEvents.beforeAssemblyReload += CloseFullscreen;
        EditorApplication.quitting += CloseFullscreen;

        // 혹시라도 비정상 종료 등으로 남은 전용 팝업이 있다면 컴파일 직후 정리
        EditorApplication.delayCall += CloseOrphanPopups;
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
        if (FindPopupWindow() != null)
            CloseFullscreen();
        else
            OpenFullscreen();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            // 플레이 시작 시 자동 전체화면은 옵션이 켜져 있을 때만 실행
            if (IsAutoEnabled)
            {
                EditorApplication.delayCall += OpenFullscreen;
            }
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            // 플레이 종료 시에는 자동/수동 여부와 관계없이 열려 있는 전체화면을 무조건 닫음
            EditorApplication.delayCall += CloseFullscreen;
        }
    }

    private static void OpenFullscreen()
    {
        if (FindPopupWindow() != null || GameViewType == null) return;

        int sizeIndex = -1;
        EditorWindow originalView = FindOriginalGameView();
        if (originalView != null)
        {
            sizeIndex = GetSelectedSizeIndex(originalView);
        }

        _fullscreenPopup = (EditorWindow)ScriptableObject.CreateInstance(GameViewType);
        _fullscreenPopup.titleContent = new GUIContent(PopupWindowTitle); // 전용 식별자 부여

        if (sizeIndex >= 0)
        {
            SetSelectedSizeIndex(_fullscreenPopup, sizeIndex);
        }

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
        EditorWindow popup = FindPopupWindow();
        if (popup == null) return;

        int currentSizeIndex = GetSelectedSizeIndex(popup);
        popup.Close();
        _fullscreenPopup = null;

        EditorWindow originalView = FindOriginalGameView();
        if (originalView != null)
        {
            if (currentSizeIndex >= 0)
            {
                SetSelectedSizeIndex(originalView, currentSizeIndex);
            }
            originalView.Focus();
            originalView.Repaint();
        }
    }

    private static void CloseOrphanPopups()
    {
        if (GameViewType == null) return;
        foreach (UnityEngine.Object obj in Resources.FindObjectsOfTypeAll(GameViewType))
        {
            if (obj is EditorWindow win && win.titleContent.text == PopupWindowTitle)
            {
                win.Close();
            }
        }
        _fullscreenPopup = null;
    }

    private static EditorWindow FindPopupWindow()
    {
        if (_fullscreenPopup != null) return _fullscreenPopup;
        if (GameViewType == null) return null;

        foreach (UnityEngine.Object obj in Resources.FindObjectsOfTypeAll(GameViewType))
        {
            if (obj is EditorWindow win && win.titleContent.text == PopupWindowTitle)
            {
                _fullscreenPopup = win;
                return win;
            }
        }
        return null;
    }

    private static EditorWindow FindOriginalGameView()
    {
        if (GameViewType == null) return null;
        foreach (UnityEngine.Object obj in Resources.FindObjectsOfTypeAll(GameViewType))
        {
            if (obj is EditorWindow win && win.titleContent.text != PopupWindowTitle)
            {
                return win;
            }
        }
        return null;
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
