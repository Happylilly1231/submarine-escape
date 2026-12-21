using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class IntroSequencer : MonoBehaviour
{
    [SerializeField] private GameObject statUI;
    [SerializeField] private GameObject inventoryUI;
    [SerializeField] private GameObject interactorUI;
    [SerializeField] private PlayerCameraController playerCameraController;

    private Animator _animator; // 레이어 0: 아무것도 없음 / 1: 인트로 / 2: 플레이어

    /// <summary>
    /// 세이브 포인트를 통한 게임 시작 여부
    /// </summary>
    private bool IsSavePointLoading =>
        SavePointManager.Instance != null &&
        SavePointManager.Instance.HasPendingLoad;

    void Awake()
    {
        if (!enabled) return;

        _animator = GetComponent<Animator>();

        // 세이브 로드 또는 능력 플레이 시 일반 인트로 비활성화
        bool skipIntro = IsSavePointLoading || GameManager.instance.IsAbilityActive;
        _animator.SetLayerWeight(1, skipIntro ? 0f : 1f);

        // 카메라 컨트롤러에 인트로 시퀀스 재생 중임을 알림
        if (playerCameraController != null)
        {
            playerCameraController.IsIntroPlaying = !skipIntro;
        }
    }

    void Start()
    {
        // 게임 초기 설정
        SubmarineInGameManager.instance.InitGame();

        if (GameManager.instance.IsAbilityActive) // 히든 능력 사용 시에 -> 인트로 아예 스킵
        {
            _animator.SetLayerWeight(1, 0f); // 인트로 레이어 끄기
            FindAnyObjectByType<AbilityIntroSequence>().PlayAbilityIntroSequence(); // 능력 사용 게임 인트로 연출 재생
            enabled = false; // 컴포넌트 비활성화
            Debug.Log("능력이 활성화되어 있으므로 -> 인트로 스킵");
            return;
        }

        // 세이브 로드 상태라면
        if (IsSavePointLoading)
        {
            Debug.Log("세이브 로드 상태");
            SkipIntroSequenceRoutine();
        }
        else
        {
            Debug.Log("새 게임 시작");
            // 새 게임인 경우에만 인트로 연출 시작
            StartCoroutine(PlayIntroSequence());
        }
    }

    /// <summary>
    /// 일반 플레이 인트로 연출
    /// </summary>
    /// <returns></returns>
    IEnumerator PlayIntroSequence()
    {
        SubmarineInGameManager.instance.SetActiveInGameUI(false); // 인게임 UI 비활성화

        transform.position = new Vector3(9.2f, 0.12f, 4.5f);
        transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        // SubmarineInGameManager.instance.IntroPause(); // 인트로 시퀀스 시작
        // 인트로 시퀀스 시작
        Debug.Log("인트로 시퀀스 시작");
        FocusManager.Instance.TransitionToState(GameFocusState.GameTimePauseSequence); // 게임 시간 정지 연출 포커스 상태로 변경
        PlayerManager.Instance.playerCameraController.enabled = true; // 카메라는 활성화

        // 애니메이션이 끝날 때까지 대기
        yield return new WaitUntil(() =>
            _animator.GetCurrentAnimatorStateInfo(1).IsName("Sit To Stand") &&
            _animator.GetCurrentAnimatorStateInfo(1).normalizedTime >= 1.0f);

        yield return new WaitForSeconds(0.5f);

        transform.rotation = Quaternion.Euler(0, -180f, 0);

        Debug.Log("인트로 시퀀스 종료");

        FinalizeIntroState();
    }

    /// <summary>
    /// 세이브 로드 시 연출을 스킵하고 인게임 상태로 즉시 전환
    /// <para> - 플레이어 위치 및 스탯은 SaveHandler에서 복원 </para>
    /// <para> - 인트로 애니메이션 및 카메라 상태만 초기화 </para>
    /// </summary>
    private void SkipIntroSequenceRoutine()
    {
        Debug.Log("[인트로 스킵] 세이브 기점 로드로 인해 인트로 연출 건너뛰기 프로세스 시작.");

        // 인트로 애니메이션 및 카메라 상태 정상화
        FinalizeIntroState();
    }

    /// <summary>
    /// 인트로가 끝나거나 스킵되었을 때 공통적으로 처리해야 하는 인게임 정상화 로직
    /// </summary>
    private void FinalizeIntroState()
    {
        if (playerCameraController != null)
            playerCameraController.IsIntroPlaying = false; // 카메라 컨트롤러에 인트로 시퀀스 종료 알림

        _animator.speed = 1f;

        // 레이어 교체
        _animator.SetLayerWeight(1, 0f); // 인트로 레이어 끄기
        _animator.SetLayerWeight(2, 1f); // 플레이어 레이어 켜기

        // 게임 재개 및 UI 표시
        FocusManager.Instance.ResetFocusState(GameFocusState.None); // 일반 포커스 상태로 초기화
        // SubmarineInGameManager.instance.Resume();
        SubmarineInGameManager.instance.SetActiveInGameUI(true); // 인게임 UI 활성화
    }
}
