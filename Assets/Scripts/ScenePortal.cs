using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using UnityEngine.SceneManagement;

public class ScenePortal : Door
{
    [SerializeField] private string sceneName; // 이동할 씬 이름
    [SerializeField] private Transform viewPoint; // 카메라 이동 위치
    [SerializeField] private GameModeSelectionUI gameModeSelectionUI;

    private bool _isTransitioning = false;

    public override void OpenDoor(float angle, bool isRotate = true)
    {
        if (_isTransitioning) return;

        // 잠수함 씬으로 이동하는 경우 선택지 표시
        if (sceneName == "SubmarineScene")
        {
            gameModeSelectionUI.ShowSelection(
                (isHiddenMode) =>
                {
                    // 일반 / 히든 플레이 설정
                    GameManager.instance.SetAbilityActive(isHiddenMode);

                    // 새 게임으로 설정
                    SavePointManager.Instance.IsLoadGameMode = false;

                    // 문 열림 및 씬 전환 연출
                    StartPortalSequence(angle);
                }
            );

            return;
        }

        // 다른 씬은 기존 방식대로 이동
        StartPortalSequence(angle);
    }

    /// <summary>
    /// 문 열림 및 씬 전환 연출
    /// </summary>
    private void StartPortalSequence(float angle)
    {
        if (_isTransitioning) return;

        _isTransitioning = true;

        FocusManager.Instance.PushFocusState(
            GameFocusState.GameTimePauseSequence
        );

        base.OpenDoor(angle);

        Sequence portalSeq = DOTween.Sequence();

        portalSeq.Append(
            Camera.main.transform.DOMove(
                viewPoint.position, 1.5f
            ).SetEase(Ease.OutQuad)
        );

        portalSeq.Join(
            Camera.main.transform.DORotateQuaternion(
                viewPoint.rotation, 1.5f
            ).SetEase(Ease.OutQuad)
        );

        portalSeq.AppendInterval(0.5f);

        portalSeq.OnComplete(() =>
        {
            if (sceneName == "SubmarineScene")
            {
                GameManager.instance.StartGame();
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        });
    }
}
