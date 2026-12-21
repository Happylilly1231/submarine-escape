using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EHelicopterState
{
    NotRequested,   // 구조 요청하지 않음
    EnRoute,        // 헬기 이동 중
    Waiting,        // 헬기 구조 대기 중
    Departed        // 헬기 출발 완료
}

public class HelicopterController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject helicopter;

    private const float HelicopterArrivalDelay = 10f * 60f; // 헬기 도착까지 걸리는 시간
    private const float HelicopterStayDuration = 30f * 60f; // 헬기가 머무르는 시간
    public float HelicopterArrivalTime => DeepSeaBridge.Instance.HQContactTime + HelicopterArrivalDelay; // 헬기 도착 예정 시간
    public float HelicopterDepartureTime => HelicopterArrivalTime + HelicopterStayDuration; // 헬기 출발 예정 시간

    private EHelicopterState currentState; // 현재 헬기 상태

    private bool _isStateLocked = false; // 헬기 상태 고정 여부

    private void Start()
    {
        currentState = GetHelicopterState();

        ApplyHelicopterState();
    }

    private void Update()
    {
        // 컷씬이 시작되면 상태 변경 중지
        if (_isStateLocked) return;

        EHelicopterState newState = GetHelicopterState();

        // 상태가 변경되지 않았다면 종료
        if (currentState == newState) return;

        currentState = newState;

        Debug.Log($"헬기 상태 변경: {currentState}");

        ApplyHelicopterState();
    }

    /// <summary>
    /// 현재 게임 시간에 따른 헬기 상태 반환
    /// </summary>
    public EHelicopterState GetHelicopterState()
    {
        // 컷씬 진행 중에는 확정된 상태 반환
        if (_isStateLocked)
            return currentState;

        // 본부와 sos 통신하지 않아 헬기 안 옴
        if (DeepSeaBridge.Instance == null ||
            !DeepSeaBridge.Instance.HasContactedHQ)
            return EHelicopterState.NotRequested;

        float currentTime = GameTime.Instance.TimeSinceStart;

        // 헬기 이동 중
        if (currentTime < HelicopterArrivalTime)
            return EHelicopterState.EnRoute;

        // 헬기 구조 대기 중
        if (currentTime < HelicopterDepartureTime)
            return EHelicopterState.Waiting;

        // 헬기 출발 완료
        return EHelicopterState.Departed;
    }

    /// <summary>
    /// 현재 헬기 상태에 따른 오브젝트 및 UI 갱신
    /// </summary>
    private void ApplyHelicopterState()
    {
        bool isWaiting = currentState == EHelicopterState.Waiting;

        helicopter.SetActive(isWaiting);

        DeepSeaUIManager.Instance.SetHelicopterUI(isWaiting);
    }

    /// <summary>
    /// 컷씬 시작 시 헬기 상태 변경 중지
    /// </summary>
    public void LockedHelicopterState()
    {
        if (_isStateLocked) return;

        // 현재 시점의 정확한 헬기 상태 확정
        currentState = GetHelicopterState();

        _isStateLocked = true;

        ApplyHelicopterState();
    }

    /// <summary>
    /// 현재 구조 가능한 상태인지 확인
    /// </summary>
    public bool CanRescue()
    {
        return !_isStateLocked && GetHelicopterState() == EHelicopterState.Waiting;
    }

    /// <summary>
    /// 심해 탈출 세이브 포인트 로드 시
    /// 헬리콥터 구조 대기 상태 복원
    /// </summary>
    public void RestoreWaitingState()
    {
        // 컷씬 상태 고정 해제
        _isStateLocked = false;

        // 복원된 인게임 시간 기준 헬기 상태 계산
        currentState = GetHelicopterState();

        if (currentState != EHelicopterState.Waiting)
        {
            throw new System.InvalidOperationException("저장된 헬리콥터 구조 대기 시간이 올바르지 않습니다.");
        }

        // 헬리콥터 오브젝트 및 UI 활성화
        ApplyHelicopterState();

        Debug.Log("[HelicopterController] 헬리콥터 구조 대기 상태 복원");
    }
}
