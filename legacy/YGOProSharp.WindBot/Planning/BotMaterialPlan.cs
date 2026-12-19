using System.Collections.Immutable;
using WindBot.Game.AI;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;

namespace WindBot;

public enum BotMaterialKind { Fusion, Synchro, Xyz, Link, Pendulum }

/// <summary>选和询问中一张卡的两个可选贡献值。第二项为零时只有单值。</summary>
public readonly record struct BotSumMaterial(BotAction Card, int Value, int Alternate = 0);

/// <summary>只处理引擎明示的候选。按卡号顺序优先使用可消耗的卡，同卡号保留原始次序。</summary>
public sealed class BotMaterialPlan
{
    public BotMaterialKind Kind { get; }
    public ImmutableArray<int> Priorities { get; }
    public int Hint { get; }
    public bool DistinctCodes { get; init; }
    public int? PreferredCount
    {
        get;
        init
        {
            if (value is < 1 or > 63)
                throw new ArgumentOutOfRangeException(nameof(PreferredCount));
            field = value;
        }
    }

    public BotMaterialPlan(BotMaterialKind kind, params int[] priorities)
    {
        Kind = kind;
        Priorities = BotEffectStep.Priorities(priorities);
        Hint = kind switch
        {
            BotMaterialKind.Fusion => HintMsg.FusionMaterial,
            BotMaterialKind.Synchro => HintMsg.SynchroMaterial,
            BotMaterialKind.Xyz => HintMsg.XyzMaterial,
            BotMaterialKind.Link => HintMsg.LinkMaterial,
            BotMaterialKind.Pendulum => HintMsg.SpSummon,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    /// <summary>普通询问返回候选下标，逐张询问返回一项或空集合结束。null 表示交还原执行器。</summary>
    public ImmutableArray<int>? Pick(BotCardSelection prompt, ReadOnlySpan<BotAction> cards,
        ReadOnlySpan<BotAction> selected = default)
    {
        if (prompt.Hint != Hint || prompt.Min < 0 || prompt.Max < prompt.Min
            || prompt.SelectedCount != selected.Length || (!prompt.Stepwise && selected.Length != 0))
            return null;

        var used = new HashSet<int>();
        foreach (var card in selected)
        {
            if (!Eligible(card) || !Priorities.Contains(card.CardCode.Value)
                || DistinctCodes && !used.Add(card.CardCode.Value))
                return null;
        }

        int preferred = PreferredCount ?? (Kind == BotMaterialKind.Pendulum ? prompt.Max : Math.Max(1, prompt.Min));
        int wanted = Math.Clamp(preferred, prompt.Min, prompt.Max);
        if (prompt.Stepwise && prompt.CanFinish && selected.Length >= wanted)
            return ImmutableArray<int>.Empty;
        if (prompt.Max == 0 || !prompt.Stepwise && prompt.Min > 63)
            return null;

        int take = prompt.Stepwise ? 1 : Math.Min(63, wanted);
        var picks = ImmutableArray.CreateBuilder<int>(take);
        foreach (int code in Priorities)
        {
            if (used.Contains(code))
                continue;
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].CardCode != code || !Eligible(cards[i]))
                    continue;
                picks.Add(i);
                if (picks.Count == take)
                    return picks.MoveToImmutable();
                if (DistinctCodes)
                    break;
            }
        }
        if (prompt.Stepwise)
            return prompt.CanFinish ? ImmutableArray<int>.Empty : null;
        return picks.Count > 0 && picks.Count >= prompt.Min ? picks.ToImmutable() : null;
    }

    /// <summary>精确和询问按引擎数值求解。返回可选组的原下标，不含必选占位字节。</summary>
    public ImmutableArray<int>? PickSum(int target, int min, int max, ReadOnlySpan<BotSumMaterial> mandatory,
        ReadOnlySpan<BotSumMaterial> cards)
    {
        if (target <= 0 || Kind is not (BotMaterialKind.Synchro or BotMaterialKind.Link)
            || mandatory.Length > 63 || cards.Length > byte.MaxValue)
            return null;
        var required = new SelectSumCandidate[mandatory.Length];
        var used = new HashSet<int>();
        for (int i = 0; i < mandatory.Length; i++)
        {
            var entry = mandatory[i];
            if (DistinctCodes && (entry.Card.CardCode is not int code || !used.Add(code)))
                return null;
            required[i] = new(entry.Card.CardCode ?? 0, entry.Value, entry.Alternate);
        }
        var indices = new List<int>();
        var candidates = new List<SelectSumCandidate>();
        foreach (int code in Priorities)
        {
            if (used.Contains(code))
                continue;
            for (int i = 0; i < cards.Length; i++)
            {
                var entry = cards[i];
                if (entry.Card.CardCode != code || !Eligible(entry.Card))
                    continue;
                indices.Add(i);
                candidates.Add(new(code, entry.Value, entry.Alternate));
            }
        }
        int[] result = MaterialSumSolver.Find(required, [.. candidates], target, min, max,
            PreferredCount ?? min, DistinctCodes);
        return result == null ? null : [.. result.Select(i => indices[i])];
    }

    private bool Eligible(BotAction card) =>
        card is { Kind: BotActionKind.SelectCard, IsOpponent: false, CardCode: > 0 }
        && Kind switch
        {
            BotMaterialKind.Pendulum => card.Location is CardLocation.Hand or CardLocation.Extra,
            BotMaterialKind.Fusion => card.Location is CardLocation.Hand or CardLocation.MonsterZone or CardLocation.Grave
                or CardLocation.Deck or CardLocation.Removed,
            _ => card.Location is CardLocation.MonsterZone or CardLocation.Hand
        };
}
