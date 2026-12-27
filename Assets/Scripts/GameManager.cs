using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using DG.Tweening;

public enum Difficulty { Easy, Hard }

/// <summary>
/// 게임 전반의 플레이와 관련된 변수, 함수 관리
/// </summary>
public class GameManager : MonoBehaviour
{
    // 정지
    private bool _isPausing = false; // 정지 중 여부
    public bool IsPausing { get => _isPausing; set => _isPausing = value; }
    public event Action OnBeforePause; // 정지 직전 이벤트

    private bool _isClear = false; // 클리어 여부 변수
    public bool IsClear => _isClear;

    private float _mouseSensitivity; // 마우스 감도
    public float MouseSensitivity => _mouseSensitivity;
    private bool _haveToShowCursor = false;
    public bool HaveToShowCursor => _haveToShowCursor;

    // 현재 난이도
    public Difficulty CurrentDifficulty { get; private set; } = Difficulty.Easy;

    // 능력 (히든 엔딩 관련)
    public bool IsAbilityActive { get; private set; } = false; // 현재 능력 활성화 여부

    // 싱글톤 변수
    public static GameManager instance;

    /// <summary>
    /// 싱글톤 구현
    /// </summary>
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);

            // #if UNITY_EDITOR
            //             IsAbilityActive = true; // 테스트용
            // #endif
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 마우스 감도 설정
    /// </summary>
    public void SetMouseSensitivity(float value)
    {
        _mouseSensitivity = value;
    }

    /// <summary>
    /// 커서 보이거나 숨기기 (커서 보여야 하는 중에는 숨기지 않음)
    /// </summary>
    /// <param name="visible">보이기 여부</param>
    public void SetCursorVisible(bool visible)
    {
        if (visible)
        {
            Cursor.visible = true; // 마우스 커서 보이게 함
            Cursor.lockState = CursorLockMode.None; // 마우스 고정 해제
        }
        else
        {
            Cursor.visible = false; // 마우스 커서 숨김
            Cursor.lockState = CursorLockMode.Locked; // 마우스 고정
        }
    }

    /// <summary>
    /// 게임 정지
    /// </summary>
    public void Pause()
    {
        OnBeforePause?.Invoke();

        Debug.Log("정지");
        _isPausing = true; // 정지 중으로 설정

        Time.timeScale = 0f; // 시간 정지
        AudioListener.pause = true; // 오디오 듣기 정지

        FocusManager.Instance.PushFocusState(GameFocusState.ESCMenu); // 퍼즐 포커스 상태로 변경
    }

    /// <summary>
    /// 게임 정지 해제
    /// </summary>
    public void Resume()
    {
        Debug.Log("재시작");
        _isPausing = false; // 정지 중 아님으로 설정

        Time.timeScale = 1.0f; // 시간 정지 해제
        AudioListener.pause = false; // 오디오 듣기 정지 해제

        FocusManager.Instance.PopFocusState();
    }

    // public void ExitMenu()
    // {
    //     menuUI.SetActive(false);
    //     if (IsPausing) // 정지 중이면
    //     {
    //         Resume(); // 정지 해제(플레이)
    //     }
    //     else // 플레이 중이면
    //     {
    //         Pause(); // 정지
    //     }
    // }

    // 난이도 설정
    public void SetDifficulty(Difficulty difficulty)
    {
        CurrentDifficulty = difficulty;
    }

    /// <summary>
    /// 능력 사용 여부 설정
    /// </summary>
    /// <param name="difficulty"></param>
    public void SetAbilityActive(bool active)
    {
        Debug.Log("능력 사용 여부: " + active);
        IsAbilityActive = active && CheckAbililtyUnlocked();
    }

    /// <summary>
    /// 능력 잠금 해제 여부 검사 (일반 엔딩들 중 한개라도 클리어 시 능력 잠금 해제)
    /// </summary>
    public bool CheckAbililtyUnlocked()
    {
        EndingSaveManager saveManager = EndingSaveManager.Instance;

        return saveManager.GetEndingRecord(EEndingType.Silenced)?.isUnlocked == true
                || saveManager.GetEndingRecord(EEndingType.GasBombDetonation)?.isUnlocked == true
                || saveManager.GetEndingRecord(EEndingType.StunAndEscape)?.isUnlocked == true;
    }

    /// <summary>
    /// 게임 시작
    /// <para> - 일반 플레이: 심해 프롤로그 씬에서 시작 </para>
    /// <para> - 히든 플레이: 잠수함 씬에서 시작 </para>
    /// <para> - 세이브 포인트 플레이: 저장된 기점에 해당하는 씬에서 시작 </para>
    /// </summary>
    public void StartGame()
    {
        SavePointManager saveManager = SavePointManager.Instance;

        string targetScene;

        // 세이브 포인트를 통한 게임 시작
        if (saveManager != null && saveManager.HasPendingLoad)
        {
            // 세이브 포인트는 일반 플레이에서만 제공
            SetAbilityActive(false);

            // 세이브 포인트에 해당하는 시작 씬 결정
            targetScene = saveManager.GetPendingLoadSceneName();

            Debug.Log($"[GameManager] 세이브 포인트 플레이 시작: {targetScene}");
        }
        else
        {
            // 새 게임 시작
            saveManager.StartNewGameProgress();

            if (IsAbilityActive)
            {
                // 히든 플레이 시 심해 프롤로그 스킵
                targetScene = "SubmarineScene";

                Debug.Log("[GameManager] 히든 플레이 시작");
            }
            else
            {
                // 일반 플레이 시 심해 프롤로그 재생
                targetScene = "DeepSeaPrologueScene";

                Debug.Log("[GameManager] 일반 플레이 시작 - 심해 프롤로그");
            }
        }

        // 메뉴 및 디버깅 UI 비활성화
        if (MenuUIController.instance != null &&
            MenuUIController.instance.MenuUI.activeSelf)
        {
            MenuUIController.instance.ToggleMenu();
            MenuUIController.instance.SetActiveDebuggingUI(false);
        }

        // 게임 상태 초기화
        _isPausing = false;
        _isClear = false;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        // 대상 씬으로 이동
        SceneManager.LoadScene(targetScene);
    }

    /// <summary>
    /// 심해 프롤로그 종료 후 잠수함 씬으로 이동
    /// </summary>
    public void EndPrologue()
    {
        Debug.Log("[GameManager] 심해 프롤로그 종료 - 잠수함 씬으로 이동");

        Time.timeScale = 1f;
        AudioListener.pause = false;

        SceneManager.LoadScene("SubmarineScene");
    }

    /// <summary>
    /// 게임 클리어
    /// </summary>
    public void GameClear(EEndingType type)
    {
        // 진행 중인 모든 DOTween 즉시 종료
        DOTween.KillAll(false);

        Debug.Log($"게임 클리어!: {type}");
        EndingSaveManager.Instance.SaveEnding(type); // 엔딩 데이터 저장
        SetCursorVisible(true); // 커서 보이기
        Time.timeScale = 0f; // 시간 정지
        _isClear = true;
        ShowEnding(); // 엔딩 보여주기
    }

    /// <summary>
    /// 게임 오버
    /// </summary>
    public void GameOver(EEndingType type)
    {
        // 진행 중인 모든 DOTween 즉시 종료
        DOTween.KillAll(false);

        Debug.Log($"게임 오버!: {type}");
        EndingSaveManager.Instance.SaveEnding(type); // 엔딩 데이터 저장
        SetCursorVisible(true); // 커서 보이기
        Time.timeScale = 0f; // 시간 정지
        _isClear = false;
        ShowEnding(); // 엔딩 보여주기
    }

    /// <summary>
    /// 엔딩 보여주기
    /// </summary>
    private void ShowEnding()
    {
        // Cursor.visible = true; // 마우스 커서 보이게 함
        // Cursor.lockState = CursorLockMode.None; // 마우스 고정 해제
        Time.timeScale = 1.0f; // 시간 정지 해제

        if (MenuUIController.instance.MenuUI.activeSelf)
        {
            MenuUIController.instance.ToggleMenu();
            MenuUIController.instance.SetActiveDebuggingUI(false); // 디버깅 UI 비활성화
        }
        SceneManager.LoadScene("EndingScene"); // 엔딩 씬으로 이동
    }

    /// <summary>
    /// 타이틀 씬으로 돌아가기
    /// <para> - 세이브 포인트 로드 예약 초기화 </para>
    /// <para> - 현재 게임 진행 상태 초기화 </para>
    /// </summary>
    public void ReturnToTitle()
    {
        // 진행 중인 모든 DOTween 즉시 종료
        DOTween.KillAll(false);

        // 세이브 포인트 로드 상태 초기화
        SavePointManager.Instance?.CancelPendingLoad();

        // 메뉴 및 디버깅 UI 비활성화
        if (MenuUIController.instance != null &&
            MenuUIController.instance.MenuUI.activeSelf)
        {
            MenuUIController.instance.ToggleMenu();
            MenuUIController.instance.SetActiveDebuggingUI(false);
        }

        // 게임 상태 초기화
        _isPausing = false;
        _isClear = false;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        // 타이틀 씬으로 이동
        SceneManager.LoadScene("Title3DScene");
    }

    public void EndingGallery()
    {
        if (MenuUIController.instance.MenuUI.activeSelf)
        {
            MenuUIController.instance.ToggleMenu();
            MenuUIController.instance.SetActiveDebuggingUI(false); // 디버깅 UI 비활성화
        }
        SceneManager.LoadScene("EndingFrameScene");
    }

    /// <summary>
    /// 게임 종료
    /// </summary>
    public void QuitGame()
    {
#if UNITY_EDITOR // 에디터의 경우
        UnityEditor.EditorApplication.isPlaying = false; // 에디터 플레이 모드 종료
#else // 실제 플레이 경우
    Application.Quit(); // 실제 게임 종료
#endif
    }
}
