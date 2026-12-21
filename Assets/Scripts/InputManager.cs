using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : MonoBehaviour
{
    private Dictionary<string, bool> individualActionStates = new Dictionary<string, bool>();
    private bool isSnapshotActive = false;
    private bool isInternalChange = false; // InputManager 내부 제어 시 무한 루프 방지 플래그

    public bool HasSnapshot => isSnapshotActive;

    // 싱글톤 변수
    public static InputManager instance;

    /// <summary>
    /// 싱글톤 구현 (실행 순서 빠르게 설정 안했으므로 Start부터 찾아야 함)
    /// </summary>
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        InputSystem.onActionChange += OnActionChange;
    }

    private void OnDisable()
    {
        InputSystem.onActionChange -= OnActionChange;
    }

    private void OnActionChange(object obj, InputActionChange change)
    {
        if (isInternalChange || !isSnapshotActive) return;

        if (change == InputActionChange.ActionEnabled || change == InputActionChange.ActionDisabled)
        {
            if (obj is InputAction action && action.actionMap != null)
            {
                if (PlayerManager.Instance == null || action.actionMap.asset != PlayerManager.Instance.playerInput.actions)
                    return;

                // 메뉴 상태(InGameMenu, ESCMenu 등)에서 UI 제어용으로 직접 켜는 토글 액션만 스냅샷 오염에서 제외
                if (action.name == "ToggleInGameMenu" ||
                    action.name == "ToggleMenu" ||
                    action.name == "DeepSea_ToggleMenu" ||
                    action.name == "ToggleDebug")
                {
                    return;
                }

                string actionKey = $"{action.actionMap.name}/{action.name}";
                bool newState = (change == InputActionChange.ActionEnabled);

                // 어떤 액션맵이든 스냅샷에 최신 상태 반영
                individualActionStates[actionKey] = newState;

                // 메뉴 포커스 중 실수로 켜진 액션은 실제로는 다시 꺼둠
                if (newState)
                {
                    isInternalChange = true;
                    action.Disable();
                    isInternalChange = false;
                }
            }
        }
        else if (change == InputActionChange.ActionMapEnabled || change == InputActionChange.ActionMapDisabled)
        {
            if (obj is InputActionMap map)
            {
                if (PlayerManager.Instance == null || map.asset != PlayerManager.Instance.playerInput.actions)
                    return;

                bool newState = (change == InputActionChange.ActionMapEnabled);
                foreach (var action in map.actions)
                {
                    if (action.name == "ToggleInGameMenu" ||
                        action.name == "ToggleMenu" ||
                        action.name == "DeepSea_ToggleMenu" ||
                        action.name == "ToggleDebug")
                    {
                        continue;
                    }

                    string actionKey = $"{map.name}/{action.name}";
                    individualActionStates[actionKey] = newState;
                }

                if (newState)
                {
                    isInternalChange = true;
                    map.Disable();
                    isInternalChange = false;
                }
            }
        }
    }

    /// <summary>
    /// 모든 입력 비활성화 (기존 로직 100% 유지)
    /// </summary>
    public void DisableAllInputs()
    {
        isInternalChange = true;
        PlayerManager.Instance.playerInput.currentActionMap?.Disable();
        PlayerManager.Instance.playerInput.actions.FindActionMap("Permanent")?.Disable();
        isInternalChange = false;
    }

    public void SaveAndDisableAllInputs()
    {
        isInternalChange = true;

        if (!isSnapshotActive)
        {
            individualActionStates.Clear();

            foreach (var map in PlayerManager.Instance.playerInput.actions.actionMaps)
            {
                foreach (var action in map.actions)
                {
                    string actionKey = $"{map.name}/{action.name}";
                    individualActionStates[actionKey] = action.enabled;
                }
                map.Disable();
            }

            isSnapshotActive = true;
        }
        else
        {
            foreach (var map in PlayerManager.Instance.playerInput.actions.actionMaps)
            {
                map.Disable();
            }
        }

        isInternalChange = false;
    }

    /// <summary>
    /// 메인 액션맵을 전환한 뒤, 저장된 개별 액션 스냅샷(중간 변경사항 포함)을 정밀 복구합니다.
    /// </summary>
    public void RestoreInputsFromSnapshot(string targetActionMapName = null)
    {
        if (!isSnapshotActive) return;

        isInternalChange = true;

        // 1. 먼저 모든 맵 비활성화
        foreach (var map in PlayerManager.Instance.playerInput.actions.actionMaps)
        {
            map.Disable();
        }

        // 2. 타겟 메인 액션맵 지정이 있다면 currentActionMap 동기화
        if (!string.IsNullOrEmpty(targetActionMapName))
        {
            PlayerManager.Instance.playerInput.SwitchCurrentActionMap(targetActionMapName);
            PlayerManager.Instance.playerInput.actions.FindActionMap(targetActionMapName)?.Disable();
        }

        // 3. 스냅샷에 기록된 개별 액션만 정확히 다시 활성화
        foreach (var map in PlayerManager.Instance.playerInput.actions.actionMaps)
        {
            foreach (var action in map.actions)
            {
                string actionKey = $"{map.name}/{action.name}";
                if (individualActionStates.TryGetValue(actionKey, out bool wasActionEnabled) && wasActionEnabled)
                {
                    action.Enable();
                }
            }
        }

        isInternalChange = false;
        ClearSnapshot();
    }

    public void ClearSnapshot()
    {
        isSnapshotActive = false;
        individualActionStates.Clear();
    }

    /// <summary>
    /// 액션 맵 전환 (Permenant 액션 맵도 추가적으로 활성화)
    /// </summary>
    public void SwitchActionMapWithPermanent(string actionMapName)
    {
        ClearSnapshot();
        isInternalChange = true;
        PlayerManager.Instance.playerInput.SwitchCurrentActionMap(actionMapName);
        PlayerManager.Instance.playerInput.actions.FindActionMap("Permanent")?.Enable();
        isInternalChange = false;
    }
}
