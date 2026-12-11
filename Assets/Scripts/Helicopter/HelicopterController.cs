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

    private EHelicopterState _currentState;

    private bool _isRescueStarted = false;

    private void Start()
    {
        _currentState = DeepSeaBridge.Instance.GetHelicopterState();

        InitializeHelicopter();
    }

    private void Update()
    {
        // 구조 컷씬이 시작되면 상태 변경 중지
        if (_isRescueStarted) return;

        EHelicopterState newState =
            DeepSeaBridge.Instance.GetHelicopterState();

        // 상태가 변경되지 않았다면 종료
        if (_currentState == newState) return;

        _currentState = newState;

        Debug.Log($"헬기 상태 변경: {_currentState}");

        switch (_currentState)
        {
            case EHelicopterState.NotRequested:
            case EHelicopterState.EnRoute:
            case EHelicopterState.Departed:
                helicopter.SetActive(false);
                DeepSeaUIManager.Instance.SetHelicopterUI(false);
                break;
            case EHelicopterState.Waiting:
                helicopter.SetActive(true);
                DeepSeaUIManager.Instance.SetHelicopterUI(true);
                break;
        }
    }

    /// <summary>
    /// 심해 씬 진입 시 헬기 초기 상태 설정
    /// </summary>
    private void InitializeHelicopter()
    {
        helicopter.SetActive(
            _currentState == EHelicopterState.Waiting
        );
        DeepSeaUIManager.Instance.SetHelicopterUI(
            _currentState == EHelicopterState.Waiting
        );
    }

    /// <summary>
    /// 구조 컷씬 시작 시 헬기 상태 변경 중지
    /// </summary>
    public void StartRescue()
    {
        _isRescueStarted = true;
    }

    /// <summary>
    /// 현재 구조 가능한 상태인지 확인
    /// </summary>
    public bool CanRescue()
    {
        return !_isRescueStarted &&
            _currentState == EHelicopterState.Waiting;
    }
}
