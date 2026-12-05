using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 连锁项预声明的操作信息（对应 <c>Duel.SetOperationInfo</c>）。
/// </summary>
public sealed record EgoOperationInfo(
    ulong Category,
    EgoGroup? Targets,
    int TargetCount,
    int TargetPlayer,
    int TargetParam);

/// <summary>
/// 连锁栈上的单条连锁项（保存发动瞬间的状态快照，供 <c>Duel.GetChainInfo</c> 与 <c>MSG_CHAINING</c> 查询）。
/// </summary>
public sealed class EgoChainLink
{
    public int ChainNumber { get; init; }
    public uint ChainId { get; init; }
    public required EgoEffect Effect { get; init; }
    public required EgoEffectContext Context { get; init; }
    public required EgoCard Handler { get; init; }
    public required int TriggerPlayer { get; init; }

    public int TriggerController { get; init; }
    public CardLocation TriggerLocation { get; init; }
    public int TriggerSequence { get; init; }
    public CardPosition TriggerPosition { get; init; }
    public uint TriggerCode { get; init; }

    public bool IsNegated { get; set; }
    public bool IsDisabled { get; set; }
    public EgoEffect? DisableReason { get; set; }
    public int DisablePlayer { get; set; }

    public List<EgoOperationInfo> OperationInfos { get; } = [];
    public List<EgoOperationInfo> PossibleOperationInfos { get; } = [];
}
