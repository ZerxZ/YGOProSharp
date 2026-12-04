namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 连锁栈上的单条连锁项。
/// </summary>
public sealed class EgoChainLink
{
    public int ChainNumber { get; init; }
    public required EgoEffect Effect { get; init; }
    public required EgoEffectContext Context { get; init; }
    public required EgoCard Handler { get; init; }
    public required int TriggerPlayer { get; init; }
    public bool IsNegated { get; set; }
    public bool IsDisabled { get; set; }
}
