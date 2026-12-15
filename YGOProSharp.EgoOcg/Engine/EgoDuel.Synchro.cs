using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    // 经典接口可指定一只调整，现代接口传必选素材组。null 表示未限制，空组表示没有可用素材。
    private sealed record SynchroRequest(EgoCard? Tuner, EgoGroup? Must, EgoGroup? Pool, int Min, int Max)
    {
        public object?[] Arguments(bool classic)
        {
            object? required = classic && Tuner is not null ? Tuner : Must;
            return Min == 0 && Max == 0 ? [required, Pool] : [required, Pool, (long)Min, (long)Max];
        }
    }

    private static bool IsSynchroType(uint type) => (type & 0x7F000000U) == (uint)EgoSummonType.Synchro;

    internal static bool IsSynchroProcedure(EgoCard card, uint type) =>
        IsSynchroType(type) || ((type == 0 || type == (uint)EgoSummonType.Special) &&
            card is { Location: CardLocation.Extra } && card.IsType(CardType.Synchro) &&
            !card.Effects.Any(e => e.Code == EgoEffectCode.SpSummonProc && !IsSynchroType((uint)e.EvaluateIntValue(card))));

    internal bool TrySynchroSummon(int player, EgoCard sc, object? must, object? materials, int min, int max,
        bool execute, bool procedure = false)
    {
        if (sc is null || (uint)player > 1 || min < 0 || max < 0 || (max != 0 && min > max) ||
            must is not (null or EgoCard or EgoGroup) || materials is not (null or EgoCard or EgoGroup))
            return false;

        static EgoGroup? Snapshot(object? value) => value switch
        {
            EgoCard card => new EgoGroup([card]) { IsReadOnly = true },
            EgoGroup group => new EgoGroup(group) { IsReadOnly = true },
            _ => null
        };

        var tuner = !procedure && Options.Profile == EgoApiProfile.Classic ? must as EgoCard : null;
        var request = new SynchroRequest(tuner, Snapshot(must), Snapshot(materials), min, max);
        if (request.Pool is { } pool && (pool.Count < Math.Max(1, min) ||
            request.Must?.Any(c => !pool.Contains(c)) == true))
            return false;
        if (max != 0 && request.Must?.Count > max)
            return false;

        if (!TryPlanSynchro(player, sc, request, out var custom, out var groups))
            return false;
        if (!execute)
            return true;

        uint generation = sc.RelationGeneration;
        bool accepted = true;
        bool deferred = MustReserveAction;
        bool queued = RunOrReserveAction(() =>
        {
            // 连锁中请求的召唤延后执行，素材、禁令和可用区域可能已经变化。
            if (deferred && (generation != sc.RelationGeneration ||
                !TryPlanSynchro(player, sc, request, out custom, out groups)))
            {
                accepted = false;
                return;
            }
            if (custom is not null)
            {
                ExecuteSpecialSummonProc(sc, null, custom, player, request.Arguments(Options.Profile == EgoApiProfile.Classic));
                accepted = Interactions.HasActiveCoroutine || _summonCard == sc;
                return;
            }
            if (groups.Count == 1 && !ShouldPromptZoneSelection)
            {
                var group = groups[0];
                int slot = BitOperations.TrailingZeroCount(SynchroSlots(player, sc, group));
                accepted = CommitSynchro(player, sc, group, slot, CardPosition.FaceUpAttack);
                return;
            }
            var prompt = Interactions.StartAndPump(async ct =>
            {
                var selected = await ChooseSynchroMaterials(player, groups, ct);
                if (selected.Count == 0)
                    return;
                uint slots = SynchroSlots(player, sc, selected);
                if (slots == 0)
                    return;
                int slot = BitOperations.TrailingZeroCount(slots);
                if (ShouldPromptZoneSelection)
                {
                    var answer = await SelectPlaceAsync(player, 1, ~slots, false, sc.Data.Code, ct);
                    if (answer.Canceled || answer.Zones.Count == 0)
                        return;
                    slot = answer.Zones[0].Sequence;
                }
                var position = ShouldPromptZoneSelection
                    ? await SelectPositionAsync(player, sc, CardPosition.FaceUp, ct)
                    : CardPosition.FaceUpAttack;
                if (sc.RelationGeneration == generation && TryPlanSynchro(player, sc, request, out _, out var current) &&
                    current.Any(g => g.Count == selected.Count && g.All(selected.Contains)))
                    accepted = CommitSynchro(player, sc, selected, slot, position);
            }, onCompleted: () => { if (_summonStage == SummonStage.None && !IsEnded) PromptIdleCommands(); });
            if (prompt is not null)
                IssuePrompt(prompt);
        });
        return queued && accepted;
    }

    private bool TryPlanSynchro(int player, EgoCard sc, SynchroRequest request,
        out EgoEffect? custom, out List<EgoGroup> groups)
    {
        custom = null;
        groups = [];
        if (IsEnded || sc.Duel != this || !sc.IsMonster || !sc.IsType(CardType.Synchro) ||
            sc.Controller != player || sc.Location != CardLocation.Extra || !Players[player].Extra.Contains(sc))
            return false;

        // 自定义手续由脚本定义调整替代、手牌同调等特殊规则。条件未通过时不可回退到普通同调。
        if (sc.Effects.Any(e => e.Code == EgoEffectCode.SpSummonProc && IsSynchroType((uint)e.EvaluateIntValue(sc))))
        {
            custom = FindUsableSpSummonProcs(player, sc, EgoSummonType.Synchro,
                request.Arguments(Options.Profile == EgoApiProfile.Classic)).FirstOrDefault();
            if (custom is null)
                return false;
        }
        if (!CanCardBeSpecialSummoned(sc, custom, EgoSummonType.Synchro, player, player, CardPosition.FaceUp, false, false))
            return false;
        if (custom is { Operation: not null } or { AsyncOperation: not null })
        {
            // 手续自行支付素材。即使假设其可使用的场上怪兽离场仍无格位，也不应调用 operation。
            int destination = custom.IsHasProperty(EgoEffectFlag.SpSumParam) && custom.TargetRangeOpp == 1
                ? 1 - player : player;
            if (GetLocationCountFromExWithMask(destination, player, null, sc).Count > 0)
                return true;
            return Players[destination].EnumerateMonsters().Any(m =>
                (request.Pool is null || request.Pool.Contains(m)) &&
                GetLocationCountFromExWithMask(destination, player, m, sc).Count > 0);
        }
        custom = null;
        groups = FindSynchroMaterials(player, sc, request.Tuner, request.Must, request.Pool, request.Min, request.Max);
        return groups.Count != 0;
    }

    private uint SynchroSlots(int player, EgoCard sc, EgoGroup materials)
    {
        var (count, disabled) = GetLocationCountFromExWithMask(player, player, materials, sc);
        return count == 0 ? 0 : ~disabled & ((Flags & EgoDuelFlags.EmZone) != 0 ? 0x7FU : 0x1FU);
    }

    // 仅遍历己方实际格位（最多七张），传入的素材组只能缩小候选集，不能绕过位置与素材禁令。
    internal List<EgoGroup> FindSynchroMaterials(int player, EgoCard sc, EgoCard? tuner, EgoGroup? must,
        EgoGroup? pool, int min, int max, Func<EgoCard, bool>? tunerFilter = null, Func<EgoCard, bool>? otherFilter = null)
    {
        List<EgoGroup> result = [];
        if (sc is null || sc.Duel != this || (uint)player > 1 || !sc.IsType(CardType.Synchro) || sc.GetLevel() == 0)
            return result;
        uint level = sc.GetLevel();
        var candidates = Players[player].EnumerateMonsters()
            .Where(m => m != sc && (pool is null || pool.Contains(m)) && LuaBridge.CardIsCanBeSynchroMaterial(m, sc, tuner))
            .Where(m => m.IsType(CardType.Tuner)
                ? (tuner is null || tuner == m) && (tunerFilter?.Invoke(m) ?? true)
                : otherFilter?.Invoke(m) ?? true)
            .Select(m => (Card: m, Level: m.GetSynchroLevel(sc), Tuner: m.IsType(CardType.Tuner)))
            .OrderByDescending(m => m.Tuner).ToArray();
        min = Math.Max(2, min);
        max = max == 0 ? candidates.Length : Math.Min(max, candidates.Length);
        if (min > max || !candidates[0].Tuner || (tuner is not null && tuner != candidates[0].Card))
            return result;

        for (int mask = 1; mask < 1 << candidates.Length; mask++)
        {
            int count = BitOperations.PopCount((uint)mask);
            if (count < min || count > max)
                continue;
            EgoGroup selected = new();
            int tuners = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                selected.AddCard(candidates[i].Card);
                if (candidates[i].Tuner) tuners++;
            }
            if (tuners == 1 && (must is null || must.All(selected.Contains)) && MatchesLevel(0, level) &&
                SynchroSlots(player, sc, selected) != 0)
                result.Add(selected);

            // EFFECT_SYNCHRO_LEVEL 允许高、低 16 位提供同一素材的两个备选等级。
            bool MatchesLevel(int index, uint remaining)
            {
                while (index < candidates.Length && (mask & (1 << index)) == 0) index++;
                if (index == candidates.Length) return remaining == 0;
                uint first = candidates[index].Level & 0xFFFFU, second = candidates[index].Level >> 16;
                return first > 0 && first <= remaining && MatchesLevel(index + 1, remaining - first) ||
                       second > 0 && second <= remaining && MatchesLevel(index + 1, remaining - second);
            }
        }
        return result;
    }

    internal async ValueTask<EgoGroup> ChooseSynchroMaterials(int player, List<EgoGroup> groups, CancellationToken ct)
    {
        while (groups.Count > 1)
        {
            // 只提示能够继续组成合法解的卡。共同部分已经完整时，允许直接结束选择。
            var choices = groups.SelectMany(g => g).Distinct().Where(c => groups.Any(g => !g.Contains(c))).ToArray();
            var complete = groups.FirstOrDefault(g => !g.Any(choices.Contains));
            Hint((byte)EgoScriptHint.SelectMsg, player, (ulong)EgoSelectHint.SMaterial);
            var selected = await SelectCardsAsync(player, choices, complete is null ? 1 : 0, 1, ct: ct);
            if (selected.Count == 0)
                return complete ?? new EgoGroup();
            groups.RemoveAll(g => !g.Contains(selected[0]));
        }
        return groups.FirstOrDefault() ?? new EgoGroup();
    }

    private bool CommitSynchro(int player, EgoCard sc, EgoGroup materials, int slot, CardPosition position)
    {
        if ((uint)slot >= 7 || (SynchroSlots(player, sc, materials) & (1U << slot)) == 0)
            return false;
        EventBus.EnterCompoundAction();
        try
        {
            sc.SummonMaterials.Clear();
            sc.SummonMaterials.AddRange(materials);
            MoveGroup(materials, m => SendToGrave(m, EgoReason.Material | EgoReason.Synchro, player));
            return CommitSpecialPlacement(sc, player, position, EgoSummonType.Synchro, player, slot, Chains.ReasonEffect, true);
        }
        finally
        {
            EventBus.ExitCompoundAction();
        }
    }
}
