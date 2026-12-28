using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 심해 씬의 게임 상태 수집 및 복원
/// </summary>
public class DeepSeaSaveHandler : MonoBehaviour, ISaveSceneHandler
{
    [Header("References")]
    [SerializeField] private DeepSeaAreaController areaController;
    [SerializeField] private DeepSeaMonsterController monsterController;
    [SerializeField] private HelicopterController helicopterController;

    [Header("Spawn Point")]
    [SerializeField] private Transform deepSeaEscapeSpawnPoint;

    public string SceneName => "DeepSeaScene";

    private IEnumerator Start()
    {
        yield return null;

        // 세이브 포인트 버튼을 눌러서 심해 씬으로 온 것이 아니면 -> 따로 GameTime을 현재 세이브 포인트(잠수함 탈출)의 playTime으로 동기화
        if (!SavePointManager.Instance.IsLoadGameMode)
            GameTime.Instance.SetTime(SavePointManager.Instance.GetCurrentSavePointData().playTime);

        // Handler 등록 및 예약된 데이터 복원
        SavePointManager.Instance?.RegisterSceneHandler(this);
    }

    private void OnDestroy()
    {
        SavePointManager.Instance?.UnregisterSceneHandler(this);
    }

    #region 씬 전환 데이터 저장 및 복원

    /// <summary>
    /// 잠수함 탈출 및 심해 탈출 공통 데이터 저장
    /// </summary>
    public static void SaveTransitionData(SavePointData data)
    {
        DeepSeaBridge bridge = DeepSeaBridge.Instance;

        if (bridge == null)
        {
            throw new InvalidOperationException("DeepSeaBridge가 존재하지 않습니다.");
        }

        data.sceneName = "DeepSeaScene";

        // 잠수복 및 심해 아이템 저장
        data.deepSeaData.playerItemStates = SavePlayerItemStates(bridge.PlayerItemStates);

        // 본부 통신 상태 저장
        data.helicopterData.hasContactedHQ = bridge.HasContactedHQ;

        Debug.Log("[DeepSeaSaveHandler] 심해 진입 데이터 저장 완료");
    }

    /// <summary>
    /// 심해 씬 초기화 이전에 아이템 데이터 복원
    /// </summary>
    public static void RestoreTransitionData(SavePointData data)
    {
        if (data.deepSeaData == null || data.deepSeaData.playerItemStates == null)
        {
            throw new InvalidOperationException("심해 아이템 저장 데이터가 없습니다.");
        }

        DeepSeaBridge.Instance.SetPlayerItemStates(SavePlayerItemStates(data.deepSeaData.playerItemStates));

        Debug.Log("[DeepSeaSaveHandler] 심해 아이템 복원 완료");
    }

    /// <summary>
    /// 아이템 상태 저장
    /// </summary>
    private static PlayerItemStates SavePlayerItemStates(PlayerItemStates source)
    {
        if (source == null)
        {
            throw new InvalidOperationException("PlayerItemStates가 초기화되지 않았습니다.");
        }

        return new PlayerItemStates
        {
            IsDivingsuitEquipped = source.IsDivingsuitEquipped,
            HasOxygenCapsule = source.HasOxygenCapsule,
            HasThermalProtector = source.HasThermalProtector,
            HasMonsterGasBomb = source.HasMonsterGasBomb,
            HasSleepingGas = source.HasSleepingGas
        };
    }
    #endregion

    #region 저장 및 복원

    public void SaveState(SavePointData data)
    {
        ValidateReferences();

        if (data.savePointType != ESavePointType.DeepSeaEscape)
        {
            throw new InvalidOperationException("잘못된 심해 세이브 포인트입니다.");
        }

        // 심해 탈출 조건 검증
        if (!monsterController.IsFinalPatternClear ||
            areaController.CurrentZone != SeaZone.Surface ||
            !helicopterController.CanRescue())
        {
            throw new InvalidOperationException(
                "심해 탈출 저장 조건을 충족하지 않았습니다."
            );
        }

        // 아이템 및 헬리콥터 상태 저장
        SaveTransitionData(data);

        // 심해 진행 상태 저장
        data.deepSeaData.isFinalPatternCleared =
            monsterController.IsFinalPatternClear;

        data.deepSeaData.hasReachedSurface =
            areaController.CurrentZone == SeaZone.Surface;

        Debug.Log("[DeepSeaSaveHandler] 심해 탈출 저장 완료");
    }

    public void RestoreState(SavePointData data)
    {
        switch (data.savePointType)
        {
            case ESavePointType.SubmarineEscape:
                RestoreDeepSeaInventory(data); // 잠수함 탈출 당시의 아이템 상태 복원
                helicopterController.RestoreWaitingState(); // 헬기 상태 복원
                Debug.Log("[DeepSeaSaveHandler] 잠수함 탈출 복원 완료");
                break;

            case ESavePointType.DeepSeaEscape:
                ValidateReferences();
                RestoreDeepSeaInventory(data); // 잠수함 탈출 당시의 아이템 상태 복원
                RestoreDeepSeaEscape(data.deepSeaData); // 헬기 상태 & 심해 괴물 최종 패턴 완료 상태 & 플레이어 위치 및 수면 환경 복원
                break;

            default:
                throw new InvalidOperationException("지원하지 않는 심해 세이브 포인트입니다.");
        }
    }

    private void ValidateReferences()
    {
        if (areaController == null ||
            monsterController == null ||
            helicopterController == null ||
            deepSeaEscapeSpawnPoint == null)
        {
            throw new InvalidOperationException("[DeepSeaSaveHandler] 필수 참조가 없습니다.");
        }
    }

    /// <summary>
    /// 심해 인벤토리 아이템 상태 복원
    /// </summary>
    private void RestoreDeepSeaInventory(SavePointData data)
    {
        if (data.deepSeaData?.playerItemStates == null)
        {
            throw new InvalidOperationException("[DeepSeaSaveHandler] 심해 아이템 저장 데이터가 없습니다.");
        }

        DeepSeaInventoryManager inventory = DeepSeaInventoryManager.Instance;

        PlayerItemStates itemStates = SavePlayerItemStates(data.deepSeaData.playerItemStates);

        // 씬 전환 데이터 복원
        DeepSeaBridge.Instance.SetPlayerItemStates(itemStates);

        // 실제 인벤토리 복원
        inventory.RestoreInventory(itemStates);

        Debug.Log(
            $"[DeepSeaSaveHandler] 심해 아이템 복원 완료\n" +
            $"잠수복: {itemStates.IsDivingsuitEquipped}\n" +
            $"산소 캡슐: {itemStates.HasOxygenCapsule}\n" +
            $"열 보호 장치: {itemStates.HasThermalProtector}\n" +
            $"괴물화 가스 폭탄: {itemStates.HasMonsterGasBomb}\n" +
            $"수면 가스: {itemStates.HasSleepingGas}"
        );
    }

    #endregion

    #region 심해 탈출 복원

    private void RestoreDeepSeaEscape(DeepSeaSaveData data)
    {
        if (data == null ||
            !data.isFinalPatternCleared ||
            !data.hasReachedSurface)
        {
            throw new InvalidOperationException("심해 탈출 저장 데이터가 올바르지 않습니다.");
        }

        // 1. 헬기 구조 대기 상태 복원
        helicopterController.RestoreWaitingState();

        // 2. 심해 괴물 최종 패턴 완료 상태 복원
        monsterController.RestoreFinalPatternClear();

        // 3. 플레이어 위치 및 수면 환경 복원
        areaController.RestoreSurfaceEnvironment(deepSeaEscapeSpawnPoint);

        Debug.Log("[DeepSeaSaveHandler] 심해 탈출 복원 완료");
    }

    #endregion
}
