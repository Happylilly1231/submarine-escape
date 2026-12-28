#if PLATFORM_STOVE
using System;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using static Stove.PCSDK.Base;
using static Stove.PCSDK.GameSupport;

// public static class StoveStatID
// {
//     // 잠수함 내부
//     public const string CrewRoomEscape = "CREW_ROOM_ESCAPE";
//     public const string TorpedoHitMonster = "TORPEDO_HIT_MONSTER";
//     public const string TorpedoHitHQ = "TORPEDO_HIT_HQ";
//     public const string BackroomEscape = "BACKROOM_ESCAPE";
//     public const string CureInjected = "CURE_INJECTED";
//     public const string HQContacted = "HQ_CONTACTED";
//     public const string SubmarineEscape = "SUBMARINE_ESCAPE";

//     // 심해
//     public const string DeepSeaEscape = "DEEPSEA_ESCAPE";

//     // 히든 능력
//     public const string MutationAbilityUnlocked = "MUTATION_ABILITY";
//     public const string InsideMonsterKilled = "INSIDE_MONSTER_KILLED";
//     public const string DeepSeaMonsterKilled = "DEEPSEA_MONSTER_KILLED";

//     // 엔딩
//     public const string Sacrificed = "SACRIFICED";
//     public const string GasBombDetonated = "GAS_BOMB_DETONATED";
//     public const string HelicopterHijacked = "HELICOPTER_HIJACKED";
//     public const string VanishedWithoutTrace = "VANISHED_WITHOUT_TRACE";
// }

// JSON 파싱용 데이터 클래스
[System.Serializable]
public class StoveConfigData
{
    public string environment;
    public string gameId;
    public string applicationKey;
}

public class StovePCSDK3Manager : MonoBehaviour
{
    // 초기화 여부를 저장하기 위한 변수
    private bool _isInitialized;

    // 코루틴 실행 주기를 저장하기 위한 변수
    private float _runCallbackInterval = 0.1f; // 팝업 지연을 줄이기 위해 0.1초로 단축

    // RunCallbackLoop 코루틴을 저장하기 위한 변수
    private Coroutine _runCallbackCoroutine;

    // 오브젝트를 Singleton 형태로 사용하기 위한 정적 변수
    private static StovePCSDK3Manager _instance;
    private static object _lockObject = new object();

    private OnStatFinished _onStatOnFinished;
    private OnModifyStatFinished _onModifyStatFinished;

    // 유저 고유 번호
    public string UserStoveId { get; private set; } = string.Empty;

    public static StovePCSDK3Manager Instance
    {
        get
        {
            lock (_lockObject)
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<StovePCSDK3Manager>();

                    if (_instance == null)
                    {
                        GameObject go = new GameObject("StovePCSDK3Manager");
                        _instance = go.AddComponent<StovePCSDK3Manager>();
                    }
                }
            }

            return _instance;
        }
    }

    #region

    // 게임 시작 시 씬 로드 전에 자동으로 오브젝트 생성 및 초기화 (Script Execution Order보다도 먼저 실행되므로 유저 고유 번호를 다른 컴포넌트 Awake에서 접근 가능)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreate()
    {
        var _ = Instance;
    }

    // DontDestroyOnLoad 처리를 진행
    private void Awake()
    {
        // 싱글톤 중복 방어
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        // 콜백 델리게이트를 Start가 아닌 Awake에서 미리 등록 (초기화 직후 호출 대비)
        RegisterCallbacks();

        Initialize();
    }

    private void RegisterCallbacks()
    {
        _onStatOnFinished = (CallbackResult callbackResult, StovePCStat stat) =>
        {
            if (callbackResult.result.IsSuccessful())
                Debug.Log($"[STOVE] Stat 조회 성공: {stat}");
            else
                Debug.LogWarning($"[STOVE] Stat 조회 실패: {callbackResult.result.resultCode}");
        };

        _onModifyStatFinished = (CallbackResult callbackResult, StovePCModifyStatValue stat) =>
        {
            if (callbackResult.result.IsSuccessful())
                Debug.Log($"[STOVE] Stat 수정 성공: {stat}");
            else
                Debug.LogWarning($"[STOVE] Stat 수정 실패: {callbackResult.result.resultCode}");
        };
    }

    private void OnApplicationQuit()
    {
        if (_instance == this && _isInitialized)
        {
            UnInitialize();
        }
    }

    // OnDestroy 에서 UnInitialize 호출
    // 초기화 여부에 따라 SDK 모듈을 자동 정리
    private void OnDestroy()
    {
        // 본인 인스턴스일 때만 종료 처리
        if (_instance == this && _isInitialized)
        {
            UnInitialize();
        }
    }

    #endregion

    #region Coroutine

    /// <summary>
    /// RunCallback을 처리하기 위한 코루틴
    /// </summary>
    /// <returns></returns>
    private IEnumerator RunCallbackCoroutine()
    {
        var wfs = new WaitForSecondsRealtime(_runCallbackInterval); // 일시정지(TimeScale=0) 중에도 콜백이 돌도록 Realtime 권장

        while (true)
        {
            Base_RunCallback();

            yield return wfs;
        }
    }

    #endregion

    #region STOVEPCSDK3Manager public methods

    /// <summary>
    /// Result 구조체 출력 메서드
    /// </summary>
    public void PrintResult(Result r)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("# Result");
        sb.AppendLine($" - Result.sdkName : {r.sdkName}");
        sb.AppendLine($" - Result.methodCode : {r.methodCode}");
        sb.AppendLine($" - Result.resultCode : {r.resultCode}");
        sb.AppendLine($" - Result.exceptionMessage : {r.exceptionMessage}");

        Debug.Log(sb.ToString());
    }

    /// <summary>
    /// CallbackResult 구조체 출력 메서드
    /// </summary>
    public void PrintCallbackResult(CallbackResult cr)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("# CallbackResult");
        sb.AppendLine($" - CallbackResult.Result.sdkName : {cr.result.sdkName}");
        sb.AppendLine($" - CallbackResult.Result.methodCode : {cr.result.methodCode}");
        sb.AppendLine($" - CallbackResult.Result.resultCode : {cr.result.resultCode}");
        sb.AppendLine($" - CallbackResult.Result.exceptionMessage : {cr.result.exceptionMessage}");
        sb.AppendLine($" - CallbackResult.externalError : {cr.externalError}");

        Debug.Log(sb.ToString());
    }

    /// <summary>
    /// 모듈 통합 초기화를 위한 Initialize 메소드
    /// <para> - Base SDK 연동 및 초기화 후 GameSupport SDK 초기화 </para>
    /// </summary>
    public void Initialize()
    {
        // Resources 폴더에서 StoveConfig.json 읽기
        TextAsset configText = Resources.Load<TextAsset>("StoveConfig");
        if (configText == null)
        {
            Debug.LogError("[STOVE] Resources/StoveConfig.json 파일이 없습니다! 키 설정 파일을 생성해 주세요.");
            return;
        }

        StoveConfigData config = JsonUtility.FromJson<StoveConfigData>(configText.text);

        StartRunCallbackLoop();

        var initParam = new StovePCInitializeParamEx2
        {
            environment = config.environment,
            gameId = config.gameId,
            applicationKey = config.applicationKey,
            waitTimeMillisec = 60000,
            launchLauncher = true
        };

        // 런처 확인
        Base_RestartAppIfNecessaryAsyncEx2(initParam,
            (CallbackResult callbackResult, bool restartAppIfNecessary) =>
        {
            if (restartAppIfNecessary)
            {
                // 런처를 통해 게임을 실행하지 않았므로 게임종료 처리
                Debug.Log("Please run the game through the stove launcher.");
                Application.Quit();
                return;
            }

            // 캐시된 파라미터로 Base SDK 초기화
            Base_InitializeEx((CallbackResult cbResult) =>
            {
                // Print CallbackResult
                PrintCallbackResult(cbResult);

                if (cbResult.result.IsSuccessful()) // Base SDK 초기화 성공
                {
                    // 유저 고유 번호(MemberNo) 조회 요청
                    FetchUserInfo();

                    Result result = GameSupport_Initialize();
                    PrintResult(result);

                    if (result.IsSuccessful())
                    {
                        _isInitialized = true;
                        Debug.Log("[STOVE] 초기화 완료");
                    }
                }
                else // Base SDK 초기화 실패
                {
                    Debug.LogError("[STOVE] Base SDK 초기화 실패");
                }
            });
        });
    }

    /// <summary>
    /// 로그인된 유저 정보(MemberNo, Nickname) 조회
    /// </summary>
    private void FetchUserInfo()
    {
        StovePCUser user = default;
        Result result = Base_GetUser(ref user);
        PrintResult(result);

        if (result.IsSuccessful())
        {
            UserStoveId = user.gameUserId.ToString();
            Debug.Log($"[STOVE] 유저 정보 조회 성공 - MemberNo: {UserStoveId}, Nickname: {user.nickname}");

            // 만약 타이틀 씬 진입 직후 세이브가 이미 로드되었을 경우를 대비해 재로드
            if (SavePointManager.Instance != null)
            {
                SavePointManager.Instance.LoadAllSavePoints();
            }
            if (EndingSaveManager.Instance != null)
            {
                EndingSaveManager.Instance.LoadEndingData();
            }
        }
        else
        {
            Debug.LogWarning($"[STOVE] 유저 정보 조회 실패: {result.resultCode}");
        }
    }

    /// <summary>
    /// 모듈 통합 정리를 위한 UnInitialize 메소드
    /// </summary>
    public void UnInitialize()
    {
        if (!_isInitialized) return;

        StopRunCallbackLoop();

        // 초기화의 역순으로 종료 진행 (GameSupport -> Base)
        Result result = GameSupport_UnInitialize();
        PrintResult(result);

        result = Base_UnInitialize();
        PrintResult(result);

        _isInitialized = false;
        Debug.Log("[STOVE] 종료 완료");

        // Result result;

        // this.StopRunCallbackLoop();

        // result = Base_UnInitialize();
        // PrintResult(result);

        // result = GameSupport_UnInitialize();
        // PrintResult(result);

        // _isInitialized = false;
    }

    /// <summary>
    /// RunCallback을 주기적으로 호출하기 위한 메소드
    /// </summary>
    public void StartRunCallbackLoop()
    {
        if (_runCallbackCoroutine == null)
        {
            Debug.Log("Start RunCallbackLoop");

            _runCallbackCoroutine = StartCoroutine(RunCallbackCoroutine());
        }
    }

    /// <summary>
    /// Coroutine을 중지하기 위한 메소드
    /// </summary>
    public void StopRunCallbackLoop()
    {
        if (_runCallbackCoroutine != null)
        {
            Debug.Log("Stop RunCallbackLoop");

            StopCoroutine(_runCallbackCoroutine);
            _runCallbackCoroutine = null;
        }
    }

    /// <summary>
    /// 스탯 정보 조회
    /// </summary>
    /// <param name="gameStatId"></param>
    public void GetStat(string gameStatId)
    {
        if (!_isInitialized) return;

        GameSupport_Stat(gameStatId, _onStatOnFinished);
    }

    /// <summary>
    /// 스탯 정보 수정
    /// </summary>
    /// <param name="gameStatId"></param>
    /// <param name="value"></param>
    public void ModifyStat(string gameStatId, int value)
    {
        if (!_isInitialized)
        {
            Debug.LogWarning($"[STOVE] SDK 초기화 미완료: {gameStatId}");
            return;
        }
        GameSupport_ModifyStat(gameStatId, value, _onModifyStatFinished);
    }

    /// <summary>
    /// 도전과제 달성을 위한 스탯 갱신
    /// </summary>
    /// <param name="gameStatId">도전과제 Stat ID</param>
    public void UnlockAchievement(string gameStatId)
    {
        ModifyStat(gameStatId, 1);
    }

    #endregion
}
#endif