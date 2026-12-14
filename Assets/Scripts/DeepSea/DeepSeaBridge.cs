using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class PlayerItemStates
{
    public bool IsDivingsuitEquipped; // 잠수복 착용 여부
    public bool HasOxygenCapsule; // 산소 캡슐 보유 여부
    public bool HasThermalProtector; // 열 보호 장치 보유 여부
    public bool HasMonsterGasBomb; // 괴물 가스 폭탄 보유 여부
    public bool HasSleepingGas; // 수면 가스 폭탄 보유 여부
}

public class DeepSeaBridge : MonoBehaviour
{
    public static DeepSeaBridge Instance { get; private set; }
    public PlayerItemStates PlayerItemStates { get; private set; }
    public bool HasContactedHQ { get; private set; } = false;

    public float HQContactTime { get; private set; } = -1f; // SOS 통신 성공 시간
    private const float HelicopterArrivalDelay = 10f * 60f; // 헬기 도착까지 걸리는 시간
    private const float HelicopterStayDuration = 30f * 60f; // 헬기가 머무르는 시간
    public float HelicopterArrivalTime => HQContactTime + HelicopterArrivalDelay; // 헬기 도착 예정 시간
    public float HelicopterDepartureTime => HelicopterArrivalTime + HelicopterStayDuration; // 헬기 출발 예정 시간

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

    /// <summary>
    /// 플레이어 아이템(잠수복, 산소 캡슐, 열 보호 장치, 괴물 가스 폭탄, 수면 가스 폭탄) 설정
    /// </summary>
    /// <param name="data"></param>
    public void SetPlayerItemStates(PlayerItemStates data)
    {
        PlayerItemStates = data;
    }

    /// <summary>
    /// 잠수함에서 전달받은 플레이어 아이템 데이터 초기화
    /// </summary>
    public void ClearPlayerItemStates()
    {
        PlayerItemStates = null;
    }

    /// <summary>
    /// 플레이어가 본부와 통신을 했는지 설정
    /// </summary>
    /// <param name="contacted"></param>
    public void SetContactedHQ(bool contacted)
    {
        if (contacted)
        {
            // 이미 통신에 성공했다면 시간 갱신 방지
            if (HasContactedHQ) return;

            HasContactedHQ = true;
            HQContactTime = GameTime.Instance.TimeSinceStart;

            Debug.Log($"SOS 통신 성공: {HQContactTime}초");
            Debug.Log($"헬기 도착 예정: {HelicopterArrivalTime}초");
            Debug.Log($"헬기 출발 예정: {HelicopterDepartureTime}초");
        }
        else
        {
            HasContactedHQ = false;
            HQContactTime = -1f;
        }
    }

    /// <summary>
    /// 테스트용 함수
    /// </summary>
    /// <param name="contacted"></param>
    public void SetContactedHQForce(bool contacted)
    {
#if UNITY_EDITOR
        if (contacted)
        {
            // 이미 통신에 성공했다면 시간 갱신 방지
            if (HasContactedHQ) return;

            HasContactedHQ = true;
            HQContactTime = -600f;

            Debug.Log($"SOS 통신 성공: {HQContactTime}초");
            Debug.Log($"헬기 도착 예정: {HelicopterArrivalTime}초");
            Debug.Log($"헬기 출발 예정: {HelicopterDepartureTime}초");
        }
        else
        {
            HasContactedHQ = false;
            HQContactTime = -1f;
        }
#endif
    }

    /// <summary>
    /// 현재 게임 시간에 따른 헬기 상태 반환
    /// </summary>
    public EHelicopterState GetHelicopterState()
    {
        if (!HasContactedHQ)
            return EHelicopterState.NotRequested;

        float currentTime = GameTime.Instance.TimeSinceStart;

        if (currentTime < HelicopterArrivalTime)
            return EHelicopterState.EnRoute;

        if (currentTime < HelicopterDepartureTime)
            return EHelicopterState.Waiting;

        return EHelicopterState.Departed;
    }

    /// <summary>
    /// 세이브 데이터의 본부 통신 상태 및 시간 복원
    /// </summary>
    /// <param name="contacted">본부 통신 성공 여부</param>
    /// <param name="contactTime">본부 통신 성공 시간</param>
    public void RestoreHQContactState(bool contacted, float contactTime)
    {
        HasContactedHQ = contacted;
        HQContactTime = contacted ? contactTime : -1f;

        Debug.Log($"본부 통신 데이터 복원: {HasContactedHQ}, {HQContactTime}초");
    }
}
