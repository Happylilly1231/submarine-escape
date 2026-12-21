using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;
using UnityEngine.UI;

public class PowerSwitch : InteractableBase
{
    [Header("인스펙터 제어용")]
    [SerializeField] private bool debugPowerToggle = false;

    [SerializeField] private Transform switchHandle;
    [SerializeField] private MeshRenderer lightRenderer;
    [SerializeField] private Material greenMaterial;
    [SerializeField] private Material redMaterial;
    [SerializeField] private Material orangeMaterial;
    [SerializeField] private DieselEngine[] dieselEngines;
    private EmergencyGenerator _emergencyGenerator;

    public bool IsPowerRestored { get; private set; }
    public bool IsPowerOn { get; private set; }
    private bool _isFirst = false;

    private EngineController _engineController;
    private PowerController _powerController;

    private void Start()
    {
        _engineController = FindAnyObjectByType<EngineController>();
        _powerController = FindAnyObjectByType<PowerController>();
        _emergencyGenerator = FindAnyObjectByType<EmergencyGenerator>();

        debugPowerToggle = IsPowerOn;
    }

    private void Update()
    {
        UpdateIndicatorLight();
    }

    /// <summary>
    /// 인스펙터에서 debugPowerToggle 값을 변경했을 때 실행 - 전력 켜기/끄기
    /// </summary>
    private void OnValidate()
    {
        if (Application.isPlaying && debugPowerToggle != IsPowerOn)
        {
            TogglePower(debugPowerToggle);
        }
    }

    #region 상호작용 인터페이스 구현
    /// <summary>
    /// 상호작용 텍스트
    /// <para> - 전력이 켜진 상태: 끄는 상호작용 표시 </para>
    /// <para> - 전력이 꺼져 있으며 복구된 상태: 켜는 상호작용 표시 </para>
    /// <para> - 전력이 꺼져 있으며 복구되지 않은 상태: 전력 복구 필요 표시 </para>
    /// </summary>
    public override string GetInteractText()
    {
        if (IsPowerOn) return LocalizationHelper.GetLocalizedText("Interact/TurnOffPower", "E");
        else if (IsAllConditionsMet() || _emergencyGenerator.IsActivated) return LocalizationHelper.GetLocalizedText("Interact/RestorePower", "E");
        else if (_engineController != null && _engineController.currentRepairCount == -1) return LocalizationHelper.GetLocalizedText("Interact/PermanentFailure"); // 점프스케어로 인한 고장 시 영구적으로 전력 고장
        else if (_engineController != null && _engineController.currentRepairCount >= 3) return LocalizationHelper.GetLocalizedText("Interact/SwitchboardWireConnectionRequired");
        else if (_powerController != null && _powerController.IsComplete) return LocalizationHelper.GetLocalizedText("Interact/EngineRepairRequired");
        else return LocalizationHelper.GetLocalizedText("Interact/PowerRestorationRequired");
    }

    /// <summary>
    /// 상호작용
    /// </summary>
    public override void Interact()
    {
        if (IsPowerOn) TogglePower(false); // 전력 끄기
        else if (IsAllConditionsMet() || _emergencyGenerator.IsActivated) TogglePower(true); // 전력 키기
    }

    public override bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }
    #endregion

    /// <summary>
    /// 전력 켜는/끄는 모션
    /// </summary>
    public void TogglePower(bool turnOn)
    {
        IsPowerOn = turnOn;

        // 기존 회전값 저장 (올라간 상태 0,0,0 / 내려간 상태 180,0,0)
        Vector3 targetRotation = turnOn ? new Vector3(180, 0, 0) : new Vector3(0, 0, 0);

        switchHandle.DOLocalRotate(targetRotation, 1.5f)
                    .SetEase(turnOn ? Ease.InCubic : Ease.OutCubic) // 켤 때는 뻑뻑하게, 끌 때는 부드럽게
                    .OnComplete(() =>
                    {
                        // 고정되는 느낌의 진동
                        switchHandle.DOShakeRotation(0.5f, new Vector3(10, 0, 0), 10, 50);

                        // 라이팅 매니저 연동
                        if (LightingManager.instance != null)
                        {
                            LightingManager.instance.LightToggle(turnOn);
                            Debug.Log($"Power {(turnOn ? "Restored" : "Off")}: Lights {(turnOn ? "On" : "Off")}!");
                        }

                        if (!_isFirst)
                        {
                            IsPowerRestored = true;
                            ObjectiveManager.Instance.CompleteObjective("RestorePower");
                            SavePointManager.Instance.UpdateSavePoint(ESavePointType.PowerRestoration, GameTime.Instance.TimeSinceStart);
                            _isFirst = true;
                        }
                    });
    }

    /// <summary>
    /// 조건 달성도에 따른 라이트 색상 업데이트
    /// </summary>
    private void UpdateIndicatorLight()
    {
        if (lightRenderer == null) return;

        int metCount = GetMetConditionsCount();

        if (metCount == 2)
        {
            lightRenderer.material = greenMaterial;
        }
        else if (metCount == 1)
        {
            lightRenderer.material = orangeMaterial;
        }
        else
        {
            lightRenderer.material = redMaterial;
        }
    }

    private int GetMetConditionsCount()
    {
        int count = 0;
        if (_engineController != null && _engineController.currentRepairCount >= 3) count++;
        if (_powerController != null && _powerController.IsComplete) count++;
        return count;
    }

    private bool IsAllConditionsMet()
    {
        return GetMetConditionsCount() == 2;
    }

    public void ForcePowerRestoration()
    {
        foreach (var engine in dieselEngines)
        {
            engine.ForceComplete();
        }

        _powerController.IsComplete = true;
        _engineController.currentRepairCount = 3;

        UpdateIndicatorLight();
        TogglePower(true);
    }

    public void RestorePowerState(bool isPowerRestored, bool isPowerOn)
    {
        // 전력 복구 퍼즐 해결 상태 복원
        IsPowerRestored = isPowerRestored;
        _isFirst = isPowerRestored;

        // 실제 전원 상태 복원
        IsPowerOn = isPowerRestored && isPowerOn;

        // 전력 복구가 완료된 상태라면 엔진 및 배전반 복원
        if (IsPowerRestored)
        {
            foreach (var engine in dieselEngines)
            {
                engine.ForceComplete();
            }

            _powerController.IsComplete = true;
            _engineController.currentRepairCount = 3;
        }

        // 기존 스위치 DOTween 연출 제거
        switchHandle.DOKill(false);

        // 스위치 회전 즉시 적용
        switchHandle.localRotation = Quaternion.Euler(
            IsPowerOn ? new Vector3(180, 0, 0) : Vector3.zero
        );

        // 조명 상태 즉시 적용
        if (LightingManager.instance != null)
        {
            LightingManager.instance.LightToggle(IsPowerOn);
        }

        // 표시등 갱신
        UpdateIndicatorLight();

        Debug.Log($"[PowerSwitch] 전력 상태 복원 완료: {IsPowerOn}");
    }
}
