using System;

[Serializable]
public class DeepSeaSaveData
{
    // 잠수복 및 심해 아이템 보유 상태
    public PlayerItemStates playerItemStates = new PlayerItemStates();

    // 심해 진행 상태
    public bool isFinalPatternCleared;
    public bool hasReachedSurface;
}