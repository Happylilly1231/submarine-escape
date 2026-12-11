using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public enum EGasRecipeType
{
    None,
    MutationGas,
    SleepGas
}

public class Centrifuge : LabEquipment
{
    public override bool IsGrabbable => false;
    public override int MaxSlots => 3;
    public override EAcceptableType AcceptedTypes => EAcceptableType.TestTube; // 시험관만 넣을 수 있음
    protected override Vector3 gripPositionOffset => Vector3.zero;
    protected override Vector3 gripRotationOffset => Vector3.zero;
    protected override Vector3 slotScaleOffset => new Vector3(0.007f, 0.017f, 0.007f);
    public override Vector3 GetSlotPosition(int index) => slotPositions[index];
    public override Vector3 GetSlotRotation(int index) => slotRotations[index];

    [Header("Slot Transform Settings")]
    [SerializeField] private Vector3[] slotPositions = new Vector3[3];
    [SerializeField] private Vector3[] slotRotations = new Vector3[3];

    [Header("Centrifuge Visuals")]
    [SerializeField] private Transform glassTransform; // 뚜껑 오브젝트
    public Transform rotorTransform; // 회전판 오브젝트

    [Header("괴물화 가스 폭탄 재료")]
    [SerializeField] private Item regenerativeMarrowGland;

    [Header("수면 가스 재료")]
    [SerializeField] private Item metabolicInhibitorSerum;
    [SerializeField] private Item compoundInhibitorSerum;

    [Header("공통 재료")]
    [SerializeField] private Item gasSac;

    [Header("가스 제조 결과물")]
    [SerializeField] private GameObject mutationGasPrefab;
    [SerializeField] private GameObject sleepGasPrefab;
    [SerializeField] private Transform resultSpawnPoint;

    private GameObject _spawnedGas;

    private bool _isOperating = false;
    public bool IsOperating => _isOperating;

    private InventoryManager _inventoryManager;

    private bool _isPowerOn = false; // 전력 켜져 있는지 여부
    public bool IsPowerOn => _isPowerOn;

    protected override void Awake()
    {
        base.Awake();
        _inventoryManager = FindObjectOfType<InventoryManager>();
    }

    private void OnEnable()
    {
        LightingManager.instance.OnLightChanged += SetPower;
    }

    void OnDisable()
    {
        LightingManager.instance.OnLightChanged -= SetPower;
    }

    /// <summary>
    /// 전력 켜거나 끄기
    /// </summary>
    private void SetPower(bool isPowerOn)
    {
        _isPowerOn = isPowerOn;
    }

    /// <summary>
    /// 작동 가능 조건 체크 - 시험관 3개
    /// </summary>
    /// <returns></returns>
    public bool CanStartOperation()
    {
        // 작동 중이거나 전력이 꺼져 있으면 불가
        if (_isOperating || !_isPowerOn)
            return false;

        // 이전 가스 결과물이 남아 있다면 작동 불가
        if (_spawnedGas != null)
            return false;

        // 시험관 3개 및 내용물 확인
        for (int i = 0; i < MaxSlots; i++)
        {
            if (Slots[i].equipment is not TestTube tube)
                return false;

            if (tube.IsResultTube)
                return false;

            bool hasContent = false;

            foreach (var slot in tube.Slots)
            {
                if (!slot.IsEmpty)
                {
                    hasContent = true;
                    break;
                }
            }

            if (!hasContent)
                return false;
        }

        CollectMaterials(
            out List<Item> samples,
            out int bloodCount
        );

        EGasRecipeType recipeType =
            CheckGasRecipe(samples, bloodCount);

        // 혈액이 포함된 잘못된 조합은 작동 불가
        if (bloodCount > 0 &&
            recipeType != EGasRecipeType.MutationGas)
            return false;

        // 가스 결과물 설정 확인
        if (recipeType == EGasRecipeType.MutationGas)
            return mutationGasPrefab != null &&
                   resultSpawnPoint != null;

        if (recipeType == EGasRecipeType.SleepGas)
            return sleepGasPrefab != null &&
                   resultSpawnPoint != null;

        return true;
    }

    /// <summary>
    /// 작동 시작
    /// </summary>
    public void StartCentrifuge()
    {
        if (!CanStartOperation()) return;

        _isOperating = true;

        // 뚜껑 닫기
        glassTransform.DOLocalRotate(new Vector3(90f, 0, 0), 1.2f)
            .OnComplete(() =>
            {
                // 회전판 돌리기
                Tween rotorTween = rotorTransform.DOLocalRotate(new Vector3(0, 360f, 0), 0.3f, RotateMode.FastBeyond360)
                    .SetLoops(-1, LoopType.Incremental)
                    .SetEase(Ease.Linear);

                DOVirtual.DelayedCall(3f, () =>
                {
                    // 회전 멈추기
                    rotorTween.Kill();
                    ShowFinalResult();

                    // 뚜껑 다시 열기
                    glassTransform.DOLocalRotate(new Vector3(0, 0, 0), 1.2f)
                        .SetEase(Ease.OutCubic)
                        .OnComplete(() =>
                    {
                        _isOperating = false;
                        _inventoryManager.UpdateActionText();
                    });
                });
            });
    }

    /// <summary>
    /// 최종 결과 표시
    /// - 일반 조합: 2번 시험관에 결과물 저장
    /// - 가스 조합: 원심분리기 앞에 결과물 생성
    /// </summary>
    public void ShowFinalResult()
    {
        // 1. 모든 재료 수집
        CollectMaterials(
            out List<Item> allCollectedSamples,
            out int bloodCount
        );

        // 2. 제조법 판정
        EGasRecipeType recipeType =
            CheckGasRecipe(allCollectedSamples, bloodCount);

        GameObject resultPrefab = null;

        switch (recipeType)
        {
            case EGasRecipeType.MutationGas:
                resultPrefab = mutationGasPrefab;
                break;

            case EGasRecipeType.SleepGas:
                resultPrefab = sleepGasPrefab;
                break;
        }

        // 잘못된 혈액 조합 방지
        if (bloodCount > 0 &&
            recipeType == EGasRecipeType.None)
            return;

        // 가스 제조 설정 확인
        if (recipeType != EGasRecipeType.None)
        {
            if (resultPrefab == null ||
                resultSpawnPoint == null ||
                _spawnedGas != null)
                return;
        }

        // 3. 모든 시험관 내부 데이터 비우기
        for (int i = 0; i < MaxSlots; i++)
        {
            if (Slots[i].equipment is TestTube tube)
            {
                for (int j = tube.Slots.Length - 1; j >= 0; j--)
                {
                    tube.Remove(j);
                }
            }
        }

        // 4. 제조 결과 처리
        switch (recipeType)
        {
            case EGasRecipeType.MutationGas:
            case EGasRecipeType.SleepGas:
                _spawnedGas = Instantiate(
                    resultPrefab,
                    resultSpawnPoint.position,
                    resultSpawnPoint.rotation
                );
                Debug.Log($"<color=green>{recipeType} 제조 성공!</color>");
                break;
            case EGasRecipeType.None:
                // 기존 치료제 제조 방식 유지
                if (Slots[1].equipment is TestTube targetTube)
                {
                    targetTube.UpdateResultData(allCollectedSamples);
                    ObjectiveManager.Instance.CompleteObjective("CraftCure");
                }
                break;
        }

        SampleSlotUIManager.Instance.UpdateSampleUI();
    }

    /// <summary>
    /// 시험관 3개에 들어 있는 모든 샘플 및 혈액 수집
    /// </summary>
    private void CollectMaterials(
        out List<Item> samples,
        out int bloodCount)
    {
        samples = new List<Item>();
        bloodCount = 0;

        for (int i = 0; i < MaxSlots; i++)
        {
            if (Slots[i].equipment is TestTube tube)
            {
                samples.AddRange(tube.GetAllNestedSamples());

                if (tube.HasMonsterBlood)
                    bloodCount++;
            }
        }
    }

    /// <summary>
    /// 재료에 따른 가스 제조법 판정
    /// </summary>
    private EGasRecipeType CheckGasRecipe(
        List<Item> samples,
        int bloodCount)
    {
        // 괴물화 가스 폭탄
        // 혈액 1개 + 일반 샘플 2개
        if (bloodCount == 1 &&
            samples.Count == 2 &&
            samples.Contains(regenerativeMarrowGland) &&
            samples.Contains(gasSac))
        {
            return EGasRecipeType.MutationGas;
        }

        // 수면 가스
        // 혈액 0개 + 일반 샘플 3개
        if (bloodCount == 0 &&
            samples.Count == 3 &&
            samples.Contains(gasSac) &&
            samples.Contains(metabolicInhibitorSerum) &&
            samples.Contains(compoundInhibitorSerum))
        {
            return EGasRecipeType.SleepGas;
        }

        return EGasRecipeType.None;
    }
}
