using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum TorpedoLoadPanelButtonType { Power, Joystick, MoveUp, MoveDown, SetUp, CameraSwitch, Load, TorpedoTubeDoorCloseButton }

public class TorpedoLoadPanelButton : HoverInteractable
{
    [SerializeField] private TorpedoLoadPanelButtonType buttonType;
    public TorpedoLoadPanelButtonType ButtonType => buttonType;
    [SerializeField] private TorpedoTube linkedTorpedoTube; // 어뢰 발사관 문 버튼만 연결된 어뢰 발사관 알기 위해 사용
    public TorpedoTube LinkedTorpedoTube => linkedTorpedoTube;

    public bool isCurrentActive = true; // 현재 활성화 여부
    //public int torpedoTubeId; // 어뢰 발사관 문 버튼만 사용

    private Material material;

    public override void Awake()
    {
        base.Awake();

        if (buttonType == TorpedoLoadPanelButtonType.SetUp
        || buttonType == TorpedoLoadPanelButtonType.Load
        || buttonType == TorpedoLoadPanelButtonType.TorpedoTubeDoorCloseButton)
        {
            material = GetComponent<Renderer>()?.material;

            // 버튼 비활성화
            SetActiveButton(false);
        }
    }

    private void OnEnable()
    {
        switch (buttonType)
        {
            case TorpedoLoadPanelButtonType.SetUp:
                TorpedoLoadPanel.OnSetUpButtonStateChanged += SetActiveButton;
                break;
            case TorpedoLoadPanelButtonType.Load:
                TorpedoLoadPanel.OnLoadButtonStateChanged += SetActiveButton;
                break;
            case TorpedoLoadPanelButtonType.TorpedoTubeDoorCloseButton:
                // 문이 열린 여부에 따라 버튼 활성화 여부 변경 이벤트 구독
                if (linkedTorpedoTube != null)
                {
                    linkedTorpedoTube.OnCloseButtonStateChanged += SetActiveButton;
                    SetActiveButton(linkedTorpedoTube.IsOpened && linkedTorpedoTube.IsCloseAvailable); // 활성화 시점의 현재 문 상태 동기화
                }
                break;
        }
    }

    private void OnDisable()
    {
        switch (buttonType)
        {
            case TorpedoLoadPanelButtonType.SetUp:
                TorpedoLoadPanel.OnSetUpButtonStateChanged -= SetActiveButton;
                break;
            case TorpedoLoadPanelButtonType.Load:
                TorpedoLoadPanel.OnLoadButtonStateChanged -= SetActiveButton;
                break;
            case TorpedoLoadPanelButtonType.TorpedoTubeDoorCloseButton:
                if (linkedTorpedoTube != null)
                    linkedTorpedoTube.OnCloseButtonStateChanged -= SetActiveButton;
                break;
        }
    }

    private void SetActiveButton(bool isActive)
    {
        isCurrentActive = isActive;
        if (isActive)
            material.EnableKeyword("_EMISSION");
        else
            material.DisableKeyword("_EMISSION");
    }
}
