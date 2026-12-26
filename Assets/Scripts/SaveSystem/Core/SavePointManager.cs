using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

/// <summary>
/// 세이브 포인트 시스템을 총괄하는 싱글톤 매니저
/// <para> - 세이브 포인트 데이터 관리 </para>
/// <para> - 씬별 저장 및 복원 Handler 관리 </para>
/// <para> - 세이브 포인트 저장, 로드 및 초기화 </para>
/// <para> - 세이브 포인트에 따른 시작 씬 결정 </para>
/// </summary>
public class SavePointManager : MonoBehaviour
{
    public static SavePointManager Instance { get; private set; }

    private SavePointDataCollection dataCollection; // 전체 세이브 포인트 데이터
    private string loadedPath; // 현재 로드된 세이브 파일 경로

    private int _currentPlayingIdx = -1; // 현재 플레이 중인 세이브 포인트 인덱스
    public int CurrentPlayingIdx => _currentPlayingIdx;

    // 현재 플레이 중인 세이브 포인트의 실제 진행 순서
    private int _currentSaveOrder = 0;
    public int CurrentSaveOrder => _currentSaveOrder;

    public bool IsLoadGameMode { get; set; } // 세이브 포인트를 통해 게임을 시작했는지 여부

    private ISaveSceneHandler _currentSceneHandler; // 현재 씬의 저장 및 복원 Handler

    private SavePointData pendingData; // 복원 대기 중인 세이브 포인트 데이터
    private bool isRestoring; // 현재 세이브 데이터를 복원 중인지 여부

    public bool HasPendingLoad => pendingData != null; // 복원 대기 중인 데이터 존재 여부

    // 현재 복원 대기 중인 세이브 포인트 종류
    public ESavePointType? PendingSavePointType => pendingData?.savePointType;

    // 심해 탈출 세이브 포인트 로드 여부
    public bool IsDeepSeaEscapeLoad => PendingSavePointType == ESavePointType.DeepSeaEscape;

    [Header("Debug Settings")]
    [SerializeField] private bool showSaveDataLog = true;

    #region 초기화

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion

    #region 새 게임 시작 시
    /// <summary>
    /// 새 게임 시작 시 현재 진행 위치 초기화
    /// 기존 세이브 파일은 유지
    /// </summary>
    public void StartNewGameProgress()
    {
        CancelPendingLoad();

        _currentPlayingIdx = -1;
        _currentSaveOrder = 0;

        Debug.Log("[SavePointManager] 새 게임 진행 위치 초기화");
    }
    #endregion

    #region 세이브 포인트 데이터 초기화 및 로드

    /// <summary>
    /// 기본 세이브 포인트 데이터 생성
    /// <para> - 모든 세이브 포인트를 잠금 상태로 초기화 </para>
    /// <para> - 현재 세이브 데이터 버전 적용 </para>
    /// </summary>
    /// <returns>초기화된 세이브 포인트 데이터 컬렉션</returns>
    private static SavePointDataCollection CreateDefaultSavePointData()
    {
        var result = new SavePointDataCollection
        {
            saveVersion = SavePointDataCollection.CurrentVersion
        };

        // 정의된 모든 세이브 포인트의 기본 데이터 생성
        foreach (ESavePointType type in Enum.GetValues(typeof(ESavePointType)))
        {
            result.savePointList.Add(new SavePointData
            {
                savePointType = type
            });
        }

        return result;
    }

    /// <summary>
    /// 세이브 포인트 데이터가 정상적으로 로드되었는지 확인
    /// <para> - 플랫폼 사용자 ID 및 세이브 파일 경로 확인 </para>
    /// <para> - 이미 로드된 데이터가 있다면 재사용 </para>
    /// <para> - 세이브 파일이 없다면 기본 데이터 생성 </para>
    /// <para> - 누락된 세이브 포인트 데이터 보완 </para>
    /// </summary>
    /// <returns>데이터 로드 성공 여부</returns>
    private bool EnsureLoaded()
    {
        try
        {
            // 플랫폼 사용자 ID가 유효하지 않으면 로드 중단
            if (!SavePathHelper.HasValidPlatformUserId())
                return false;

            string path = SaveFileHandler.SaveFilePath;

            // 동일한 경로의 데이터가 이미 로드되어 있다면 재사용
            if (dataCollection != null && loadedPath == path)
                return true;

            // 기존 세이브 파일 로드 또는 기본 데이터 생성
            var loaded = SaveFileHandler.Load()
                ?? CreateDefaultSavePointData();

            // 세이브 포인트 종류별 데이터 검색용 딕셔너리
            var byType = new Dictionary<ESavePointType, SavePointData>();

            // 기존 세이브 데이터 유효성 검사
            foreach (var point in loaded.savePointList)
            {
                if (point == null ||
                    !Enum.IsDefined(typeof(ESavePointType), point.savePointType) ||
                    byType.ContainsKey(point.savePointType))
                {
                    throw new InvalidOperationException("잘못된 세이브 포인트 목록입니다.");
                }

                byType.Add(point.savePointType, point);
            }

            // 기본 데이터 구조를 기준으로 누락된 세이브 포인트 보완
            var normalized = CreateDefaultSavePointData();

            for (int i = 0; i < normalized.savePointList.Count; i++)
            {
                if (byType.TryGetValue(normalized.savePointList[i].savePointType, out var point))
                {
                    normalized.savePointList[i] = point;
                }
            }

            // 로드된 데이터 적용
            dataCollection = normalized;
            loadedPath = path;
            _currentPlayingIdx = -1;

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SavePointManager] 로드 실패: {e}");

            // 로드 실패 시 기존 파일을 기본 데이터로 덮어쓰지 않음
            return false;
        }
    }

    /// <summary>
    /// 전체 세이브 포인트 데이터 로드
    /// </summary>
    /// <returns>전체 세이브 포인트 목록, 로드 실패 시 빈 목록</returns>
    public List<SavePointData> LoadAllSavePoints()
    {
        return EnsureLoaded() ? dataCollection.savePointList : new List<SavePointData>();
    }

    #endregion

    #region 세이브 포인트 데이터 조회

    /// <summary>
    /// 전체 세이브 포인트 데이터 목록 반환
    /// </summary>
    /// <returns>전체 세이브 포인트 목록</returns>
    public List<SavePointData> GetSavePoints()
    {
        return LoadAllSavePoints();
    }

    /// <summary>
    /// 특정 세이브 포인트 데이터 반환
    /// </summary>
    /// <param name="type">조회할 세이브 포인트 종류</param>
    /// <returns>해당 세이브 포인트 데이터, 조회 실패 시 null</returns>
    public SavePointData GetSavePointData(ESavePointType type)
    {
        return EnsureLoaded() ? dataCollection.savePointList.Find(x => x.savePointType == type) : null;
    }

    /// <summary>
    /// 특정 세이브 포인트의 해금 여부 확인
    /// </summary>
    /// <param name="type">확인할 세이브 포인트 종류</param>
    /// <returns>세이브 포인트 해금 여부</returns>
    public bool IsSavePointUnlocked(ESavePointType type)
    {
        return GetSavePointData(type)?.isUnlocked == true;
    }

    /// <summary>
    /// 현재 플레이 중인 세이브 포인트 설정
    /// </summary>
    /// <param name="type">현재 플레이 중인 세이브 포인트 종류</param>
    public void SetCurrentPlayingPoint(ESavePointType type)
    {
        if (!EnsureLoaded())
            return;

        _currentPlayingIdx = dataCollection.savePointList.FindIndex(x => x.savePointType == type);

        if (_currentPlayingIdx < 0)
        {
            Debug.LogError($"[SavePointManager] 세이브 포인트를 찾을 수 없습니다: {type}");

            return;
        }

        SavePointData currentData = dataCollection.savePointList[_currentPlayingIdx];

        _currentSaveOrder = currentData.saveOrder;

        Debug.Log(
            $"[SavePointManager] 현재 플레이 위치 설정\n" +
            $"SavePoint: {type}\n" +
            $"Index: {_currentPlayingIdx}\n" +
            $"SaveOrder: {_currentSaveOrder}"
        );

    }

    /// <summary>
    /// 현재 플레이 중인 세이브 포인트 데이터 반환
    /// </summary>
    /// <returns>현재 세이브 포인트 데이터, 유효하지 않은 경우 null</returns>
    public SavePointData GetCurrentSavePointData()
    {
        if (!EnsureLoaded() ||
            _currentPlayingIdx < 0 ||
            _currentPlayingIdx >= dataCollection.savePointList.Count)
        {
            return null;
        }

        return dataCollection.savePointList[_currentPlayingIdx];
    }

    /// <summary>
    /// 현재 플레이 중인 세이브 포인트의 저장 순서 반환
    /// </summary>
    private int GetCurrentSaveOrder()
    {
        SavePointData currentData = GetCurrentSavePointData();

        if (currentData == null || !currentData.isUnlocked)
            return 0;

        return currentData.saveOrder;
    }

    #endregion

    #region 씬 Handler 관리

    /// <summary>
    /// 현재 씬의 저장 및 복원 Handler가 유효한지 확인
    /// <para> - Handler 존재 여부 확인 </para>
    /// <para> - Handler 활성화 여부 확인 </para>
    /// <para> - 현재 활성화된 씬과 Handler의 씬 일치 여부 확인 </para>
    /// </summary>
    /// <returns>현재 씬 Handler 사용 가능 여부</returns>
    private bool HasActiveHandler()
    {
        if (_currentSceneHandler == null)
            return false;

        if (_currentSceneHandler is MonoBehaviour behaviour &&
            (behaviour == null || !behaviour.isActiveAndEnabled))
        {
            return false;
        }

        return _currentSceneHandler.SceneName == SceneManager.GetActiveScene().name;
    }

    /// <summary>
    /// 현재 씬의 저장 및 복원 Handler 등록
    /// <para> - 씬 초기화 완료 후 해당 씬의 Handler에서 호출 </para>
    /// <para> - 복원 대기 중인 데이터가 있다면 세이브 포인트 복원 실행 </para>
    /// </summary>
    /// <param name="handler">등록할 씬 Handler</param>
    public void RegisterSceneHandler(ISaveSceneHandler handler)
    {
        if (handler == null)
            return;

        _currentSceneHandler = handler;

        // 복원 대기 중인 데이터와 현재 씬이 일치하면 복원 실행
        if (pendingData != null && HasActiveHandler() &&
            handler.SceneName == GetSavePointSceneName(pendingData.savePointType))
        {
            ApplyPendingLoad();
        }
    }

    /// <summary>
    /// 현재 씬의 저장 및 복원 Handler 등록 해제
    /// <para> - 씬 종료 또는 Handler 파괴 시 호출 </para>
    /// <para> - 현재 등록된 Handler와 동일한 경우에만 해제 </para>
    /// </summary>
    /// <param name="handler">등록 해제할 씬 Handler</param>
    public void UnregisterSceneHandler(ISaveSceneHandler handler)
    {
        if (ReferenceEquals(_currentSceneHandler, handler))
        {
            _currentSceneHandler = null;
        }
    }

    #endregion

    #region 세이브 포인트 저장

    /// <summary>
    /// 특정 세이브 포인트의 게임 상태 저장 및 갱신
    /// <para> - 능력 플레이 및 데이터 복원 중에는 저장하지 않음 </para>
    /// <para> - 현재 씬의 Handler를 통해 게임 상태 수집 </para>
    /// <para> - 현재 플레이 중인 세이브 포인트까지 유지 </para>
    /// <para> - 이후 진행 기록 초기화 </para>
    /// <para> - 실제 진행 순서에 따라 신규 세이브 포인트 저장 </para>
    /// <para> - 파일 저장 성공 이후 메모리 데이터 갱신 및 저장 알림 표시 </para>
    /// </summary>
    /// <param name="type">갱신할 세이브 포인트 종류</param>
    /// <param name="playTime">현재 인게임 경과 시간</param>
    public void UpdateSavePoint(ESavePointType type, float playTime)
    {
        Debug.Log(
        $"[SavePointManager] 저장 요청\n" +
        $"SavePoint: {type}\n" +
        $"IsRestoring: {isRestoring}\n" +
        $"HasPendingLoad: {HasPendingLoad}\n" +
        $"IsLoadGameMode: {IsLoadGameMode}\n" +
        $"StackTrace:\n{System.Environment.StackTrace}"
        );

        // 능력 플레이 및 데이터 복원 중에는 저장하지 않음
        if (GameManager.instance == null ||
            GameManager.instance.IsAbilityActive ||
            isRestoring ||
            HasPendingLoad)
        {
            return;
        }

        // 세이브 데이터 및 현재 씬 Handler 확인
        if (!EnsureLoaded() || !HasActiveHandler())
        {
            Debug.LogWarning("[SavePointManager] 저장 준비가 완료되지 않았습니다.");

            return;
        }

        // 세이브 포인트를 저장할 씬 결정
        // 잠수함 탈출은 잠수함 씬에서 저장하고 심해 씬에서 로드
        string saveSceneName = type == ESavePointType.SubmarineEscape ? "SubmarineScene" : GetSavePointSceneName(type);

        // 세이브 포인트와 현재 씬의 일치 여부 확인
        if (_currentSceneHandler.SceneName != saveSceneName)
        {
            Debug.LogWarning(
                $"[SavePointManager] 저장 대상 씬 불일치\n" +
                $"SavePoint: {type}\n" +
                $"CurrentScene: {_currentSceneHandler.SceneName}\n" +
                $"TargetScene: {saveSceneName}"
            );
            return;
        }

        // 갱신할 세이브 포인트 인덱스 검색
        int index = dataCollection.savePointList.FindIndex(x => x.savePointType == type);

        if (index < 0)
            return;

        try
        {
            // 현재 플레이 중인 세이브 포인트
            SavePointData currentData = GetCurrentSavePointData();

            // 동일한 세이브 포인트의 연속 저장 방지
            if (currentData != null && currentData.savePointType == type)
            {
                Debug.Log($"[SavePointManager] 현재 세이브 포인트 중복 저장 방지: {type}");

                return;
            }
            // 임시 데이터 컬렉션 생성
            SavePointDataCollection candidate = new SavePointDataCollection
            {
                saveVersion = SavePointDataCollection.CurrentVersion,
                savePointList = new List<SavePointData>(dataCollection.savePointList)
            };

            // 현재 진행 위치 이후의 세이브 포인트 초기화
            ClearFutureSavePoints(candidate.savePointList, _currentSaveOrder);

            // 이전 진행 기록을 다시 달성하는 경우 저장 방지
            if (candidate.savePointList[index].isUnlocked)
            {
                Debug.Log($"[SavePointManager] 이전 진행 기록 유지: {type}");

                return;
            }

            // 새로운 저장 순서
            int newOrder = _currentSaveOrder + 1;

            // 새로운 세이브 데이터 생성
            SavePointData snapshot = new SavePointData
            {
                savePointType = type,
                isUnlocked = true,
                saveOrder = newOrder,
                saveDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                playTime = playTime,
                sceneName = _currentSceneHandler.SceneName
            };

            // 게임 상태 수집
            if (type == ESavePointType.SubmarineEscape)
            {
                DeepSeaSaveHandler.SaveTransitionData(snapshot);
            }
            else
            {
                _currentSceneHandler.SaveState(snapshot);
            }

            // 신규 데이터 등록
            candidate.savePointList[index] = snapshot;

            // 파일 저장
            if (!SaveFileHandler.Save(candidate))
            {
                Debug.LogError("[SavePointManager] 파일 저장 실패");

                return;
            }

            // 저장 성공 이후 메모리 데이터 갱신
            dataCollection = candidate;

            _currentPlayingIdx = index;
            _currentSaveOrder = newOrder;

            Debug.Log(
                $"[SavePointManager] 저장 성공\n" +
                $"SavePoint: {type}\n" +
                $"SaveOrder: {_currentSaveOrder}"
            );

            DebugSavePointData(snapshot, "SAVE SUCCESS");

            SaveNotificationUI.Instance?.ShowSaveNotification();
        }
        catch (Exception e)
        {
            Debug.LogError($"[SavePointManager] 저장 실패: {e}");
        }
    }

    /// <summary>
    /// 현재 메모리에 저장된 전체 세이브 포인트 데이터를 파일에 저장
    /// <para> - 데이터 복원 중이거나 복원 대기 중인 경우 저장하지 않음 </para>
    /// </summary>
    public void SaveAllData()
    {
        if (EnsureLoaded() && !isRestoring && !HasPendingLoad)
        {
            SaveFileHandler.Save(dataCollection);
        }
    }

    #endregion

    #region 세이브 포인트 시작 씬 관리

    /// <summary>
    /// 세이브 포인트 종류에 따른 시작 씬 이름 반환
    /// <para> - 잠수함 탈출 및 심해 탈출: DeepSeaScene </para>
    /// <para> - 그 외 세이브 포인트: SubmarineScene </para>
    /// </summary>
    /// <param name="type">시작할 세이브 포인트 종류</param>
    /// <returns>이동할 씬 이름</returns>
    public string GetSavePointSceneName(ESavePointType type)
    {
        switch (type)
        {
            case ESavePointType.SubmarineEscape:
            case ESavePointType.DeepSeaEscape:
                return "DeepSeaScene";

            default:
                return "SubmarineScene";
        }
    }

    /// <summary>
    /// 현재 복원 대기 중인 세이브 포인트의 시작 씬 이름 반환
    /// <para> - 복원 대기 중인 데이터가 없다면 잠수함 씬 반환 </para>
    /// </summary>
    /// <returns>이동할 씬 이름</returns>
    public string GetPendingLoadSceneName()
    {
        return pendingData == null ? "SubmarineScene" : GetSavePointSceneName(pendingData.savePointType);
    }

    #endregion

    #region 세이브 포인트 로드 예약

    /// <summary>
    /// 타이틀에서 선택한 세이브 포인트의 유효성 검사 및 로드 예약
    /// <para> - 해금된 세이브 포인트만 로드 가능 </para>
    /// <para> - 씬 초기화 이후 복원할 데이터를 임시 저장 </para>
    /// </summary>
    /// <param name="type">로드할 세이브 포인트 종류</param>
    /// <returns>로드 예약 성공 여부</returns>
    public bool TryQueryLoadFromTitle(ESavePointType type)
    {
        var data = GetSavePointData(type);

        // 존재하지 않거나 잠긴 세이브 포인트는 로드 불가능
        if (data == null || !data.isUnlocked)
            return false;

        // 씬 초기화 이후 복원할 데이터 저장
        pendingData = data;
        IsLoadGameMode = true;

        return true;
    }

    /// <summary>
    /// 예약된 세이브 포인트의 공통 데이터 사전 복원
    /// <para> - 인게임 경과 시간 복원 </para>
    /// <para> - 본부 통신 성공 여부 및 통신 시간 복원 </para>
    /// <para> - 심해 씬의 Awake 및 Start 실행 이전에 호출 필요 </para>
    /// </summary>
    /// <returns>공통 데이터 복원 성공 여부</returns>
    public bool PreparePendingLoad()
    {
        if (pendingData == null)
            return false;

        try
        {
            if (GameTime.Instance == null)
            {
                throw new InvalidOperationException(
                    "GameTime이 초기화되지 않았습니다."
                );
            }

            if (DeepSeaBridge.Instance == null)
            {
                throw new InvalidOperationException(
                    "DeepSeaBridge가 초기화되지 않았습니다."
                );
            }

            if (pendingData.helicopterData == null)
            {
                throw new InvalidOperationException(
                    "헬리콥터 세이브 데이터가 존재하지 않습니다."
                );
            }

            // 인게임 경과 시간 복원
            GameTime.Instance.SetTime(pendingData.playTime);

            // 본부 통신 상태 복원
            DeepSeaBridge.Instance.RestoreHQContactState(
                pendingData.helicopterData.hasContactedHQ
            );

            // 심해 씬 진입에 필요한 아이템 데이터 복원
            if (pendingData.savePointType == ESavePointType.SubmarineEscape ||
                pendingData.savePointType == ESavePointType.DeepSeaEscape)
            {
                DeepSeaSaveHandler.RestoreTransitionData(pendingData);
            }

            Debug.Log(
                $"[SavePointManager] 공통 데이터 복원 완료\n" +
                $"PlayTime: {pendingData.playTime}\n" +
                $"HasContactedHQ: {pendingData.helicopterData.hasContactedHQ}\n"
            );

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SavePointManager] 로드 준비 실패: {e}");

            return false;
        }
    }

    /// <summary>
    /// 예약된 세이브 포인트 로드 취소
    /// <para> - 새로운 게임 시작 또는 로드 취소 시 호출 </para>
    /// </summary>
    public void CancelPendingLoad()
    {
        pendingData = null;
        IsLoadGameMode = false;
    }

    #endregion

    #region 세이브 포인트 복원

    /// <summary>
    /// 예약된 세이브 포인트 데이터 실제 복원
    /// <para> - 중복 복원 및 복원 중 세이브 포인트 갱신 방지 </para>
    /// <para> - 인게임 시간 및 본부 통신 데이터 복원 </para>
    /// <para> - 현재 씬의 Handler를 통해 게임 상태 복원 </para>
    /// <para> - 복원 성공 이후 현재 세이브 포인트 갱신 및 로드 예약 해제 </para>
    /// </summary>
    private void ApplyPendingLoad()
    {
        // 중복 복원 및 유효하지 않은 Handler 사용 방지
        if (isRestoring || pendingData == null || !HasActiveHandler())
        {
            return;
        }

        // 복원 중에는 세이브 포인트 갱신 방지
        isRestoring = true;

        try
        {
            // 인게임 시간 및 본부 통신 상태 복원
            if (!PreparePendingLoad())
                return;

            // 복원할 데이터 출력
            DebugSavePointData(pendingData, "LOAD REQUEST");

            // 현재 씬의 Handler를 통해 게임 상태 복원
            _currentSceneHandler.RestoreState(pendingData);

            // 현재 플레이 중인 세이브 포인트 갱신
            SetCurrentPlayingPoint(pendingData.savePointType);

            // 복원 완료 후 대기 데이터 제거
            pendingData = null;

            // IsLoadGameMode는 기존 외부 코드와의 호환성을 위해 유지
        }
        catch (Exception e)
        {
            Debug.LogError($"[SavePointManager] 복원 실패: {e}");
        }
        finally
        {
            // 복원 성공 여부와 관계없이 복원 중 상태 해제
            isRestoring = false;
        }
    }

    #endregion

    #region 세이브 데이터 삭제
    /// <summary>
    /// 현재 플레이 중인 세이브 포인트 이후의 기록 초기화
    /// </summary>
    private void ClearFutureSavePoints(List<SavePointData> savePointList, int currentOrder)
    {
        for (int i = 0; i < savePointList.Count; i++)
        {
            SavePointData point = savePointList[i];

            if (point == null || !point.isUnlocked)
                continue;

            Debug.Log(
            $"[SavePointManager] 진행 기록 검사\n" +
            $"SavePoint: {point.savePointType}\n" +
            $"SaveOrder: {point.saveOrder}\n" +
            $"CurrentOrder: {currentOrder}"
            );

            // 현재 세이브 포인트까지는 유지
            if (point.saveOrder <= currentOrder)
                continue;

            Debug.LogWarning(
            $"[SavePointManager] 이후 기록 초기화 예정: " +
            $"{point.savePointType}"
            );

            // 이후 세이브 포인트 초기화
            savePointList[i] = new SavePointData
            {
                savePointType = point.savePointType,
                isUnlocked = false,
                saveOrder = 0
            };
        }
    }
    #endregion

    #region 세이브 데이터 초기화

    /// <summary>
    /// 모든 세이브 포인트 데이터 초기화
    /// <para> - 모든 세이브 포인트를 잠금 상태로 변경 </para>
    /// <para> - 기존 세이브 파일을 기본 데이터로 교체 </para>
    /// <para> - 파일 저장 실패 시 기존 메모리 데이터 유지 </para>
    /// <para> - 현재 플레이 인덱스 및 로드 예약 상태 초기화 </para>
    /// </summary>
    public void ResetAllSaveData()
    {
        // 복원 중이거나 플랫폼 사용자 ID가 유효하지 않으면 초기화 중단
        if (isRestoring || !SavePathHelper.HasValidPlatformUserId())
            return;

        // 기본 세이브 포인트 데이터 생성
        var defaults = CreateDefaultSavePointData();

        // 명시적인 초기화 요청에 한해서 기존 세이브 파일 교체
        if (!SaveFileHandler.Save(defaults))
            return;

        // 파일 저장 성공 이후 메모리 데이터 초기화
        dataCollection = defaults;
        loadedPath = SaveFileHandler.SaveFilePath;

        _currentPlayingIdx = -1;
        _currentSaveOrder = 0;

        // 로드 예약 및 로드 게임 모드 초기화
        CancelPendingLoad();
    }

    #endregion

    #region 세이브 포인트 순서 반환
    /// <summary>
    /// 해금된 세이브 포인트를 실제 저장 순서대로 반환
    /// </summary>
    public List<SavePointData> GetOrderedSavePoints()
    {
        if (!EnsureLoaded())
            return new List<SavePointData>();

        return dataCollection.savePointList
            .Where(data => data != null && data.isUnlocked)
            .OrderBy(data => data.saveOrder)
            .ToList();
    }
    #endregion

    #region 디버그

    /// <summary>
    /// 세이브 포인트 데이터를 JSON 형식으로 출력
    /// <para> - 암호화되지 않은 원본 데이터 확인용 </para>
    /// <para> - Unity 에디터에서만 출력 </para>
    /// </summary>
    /// <param name="data">출력할 세이브 포인트 데이터</param>
    /// <param name="action">저장 또는 로드 작업 구분</param>
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void DebugSavePointData(SavePointData data, string action)
    {
        if (!showSaveDataLog || data == null)
            return;

        string json = JsonUtility.ToJson(data, true);

        Debug.Log(
            $"<color=#80CBC4>[SavePointManager] {action}</color>\n" +
            $"Save Point: {data.savePointType}\n" +
            $"Scene: {data.sceneName}\n" +
            $"----------------------------------------\n" +
            $"{json}\n" +
            $"----------------------------------------"
        );
    }

    #endregion
}