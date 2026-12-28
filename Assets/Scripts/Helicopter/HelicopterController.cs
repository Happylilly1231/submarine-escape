using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EHelicopterState
{
    NotRequested,   // 구조 요청하지 않음
    Waiting,        // 헬기 구조 대기 중
}

public class HelicopterController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject helicopter;

    private EHelicopterState currentState; // 현재 헬기 상태

    private bool _isStateLocked = false; // 헬기 상태 고정 여부

    private void Start()
    {
        SetCurrentHelicopterState();
    }

    /// <summary>
    /// 현재 헬리콥터 상태 설정 및 상태에 따른 오브젝트 및 UI 갱신
    /// </summary>
    public void SetCurrentHelicopterState()
    {
        currentState = GetHelicopterState();
        ApplyHelicopterState();
    }

    /// <summary>
    /// 현재 게임 시간에 따른 헬기 상태 반환
    /// </summary>
    public EHelicopterState GetHelicopterState()
    {
        if (DeepSeaBridge.Instance != null && DeepSeaBridge.Instance.HasContactedHQ)
            return EHelicopterState.Waiting;
        else
            return EHelicopterState.NotRequested;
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
        SetCurrentHelicopterState();

        _isStateLocked = true;
    }

    /// <summary>
    /// 현재 구조 가능한 상태인지 확인
    /// </summary>
    public bool CanRescue()
    {
        return !_isStateLocked && GetHelicopterState() == EHelicopterState.Waiting;
    }

    /// <summary>
    /// 잠수함 탈출, 심해 탈출 세이브 포인트 로드 시
    /// 헬리콥터 구조 대기 상태 복원
    /// </summary>
    public void RestoreWaitingState()
    {
        // 컷씬 상태 고정 해제
        _isStateLocked = false;

        // 복원된 인게임 시간 기준 헬기 상태 계산
        // 헬리콥터 오브젝트 및 UI 활성화
        SetCurrentHelicopterState();

        Debug.Log("[HelicopterController] 헬리콥터 구조 대기 상태 복원");
    }
}
