using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public sealed partial class EgoDuel
{
    private sealed record GroupSummonPlan(int Player, EgoSummonType Type, bool ByEffect, EgoCard Entry,
        List<EgoEffect> Procedures, List<EgoCard> Candidates);

    private bool TryGetPendulumScaleEntry(int player, out EgoCard? leftScaleCard)
    {
        leftScaleCard = PlanGroupSummon(player, EgoSummonType.Pendulum, false, null)?.Entry;
        return leftScaleCard is not null;
    }

    internal bool CanProcedureSummonGroup(int player, EgoSummonType type) =>
        PlanGroupSummon(player, type, true, Chains.ReasonEffect) is not null;

    internal void RequestProcedureSummonGroup(int player, EgoSummonType type)
    {
        var reason = Chains.ReasonEffect;
        // 连锁结算过程中不打断当前脚本，等到真正执行时再检查刻度、次数和场面。
        RunOrReserveAction(() =>
        {
            if (PlanGroupSummon(player, type, true, reason) is { } plan)
                ExecuteGroupSummon(plan, null);
        });
    }

    private GroupSummonPlan? PlanGroupSummon(int player, EgoSummonType type, bool byEffect, EgoEffect? reason)
    {
        if (IsEnded || (uint)player > 1 || !CanPlayerSpecialSummon(player, sumType: type))
            return null;
        EgoCard? left = null, right = null;
        if (type == EgoSummonType.Pendulum)
        {
            if ((Flags & EgoDuelFlags.PZone) == 0 || _pendulumSummonedThisTurn[player])
                return null;
            var (l, r) = Zones.GetPendulumZoneSlots();
            var zones = Players[player].SpellZones;
            left = (uint)l < (uint)zones.Length ? zones[l] : null;
            right = (uint)r < (uint)zones.Length ? zones[r] : null;
            if (left is not { IsInPendulumZone: true, IsFaceUp: true } ||
                right is not { IsInPendulumZone: true, IsFaceUp: true })
                return null;
        }

        // 存在指定类型的成组手续时遵循卡脚条件，不允许用内置流程绕过脚本的限制。
        var effects = Players.SelectMany(p => p.EnumerateAllCards()).SelectMany(c => c.Effects)
            .Concat(_fieldEffects).Where(e => e.Code == EgoEffectCode.SpSummonProcG && e.IsActive &&
                (e.Handler.Controller == player || e.IsHasProperty(EgoEffectFlag.BothSide)) &&
                (!e.Handler.IsOnField || e.Handler.IsFaceUp) && e.IsInRange(e.Handler) &&
                (EgoSummonType)e.EvaluateIntValue(e.Handler) == type).Distinct().ToList();
        if (effects.Count != 0)
        {
            effects.RemoveAll(e => !Chains.CanUseEffectCountLimit(player, e) ||
                (e.Operation is null && e.AsyncOperation is null) ||
                e.Condition?.Invoke(new EgoEffectContext
                {
                    Duel = this, Effect = e, Handler = e.Handler, TriggerPlayer = player,
                    SummonArguments = [byEffect, reason, (long)player]
                }) == false);
            return effects.Count == 0 ? null : new(player, type, byEffect, left ?? effects[0].Handler, effects, []);
        }
        if (left is null || right is null)
            return null;

        var candidates = CollectPendulumSummonCandidates(player, left, right);
        return candidates.Count == 0 ? null : new(player, type, byEffect, left, [], candidates);
    }

    private List<EgoCard> CollectPendulumSummonCandidates(int player, EgoCard left, EgoCard right)
    {
        uint a = left.GetLeftScale(), b = right.GetRightScale();
        uint low = Math.Min(a, b), high = Math.Max(a, b);
        List<EgoCard> candidates = [];
        foreach (var card in Players[player].Hand.Concat(Players[player].Extra))
        {
            if (!card.IsMonster || card.IsStatus(EgoCardStatus.Forbidden) ||
                (card.Location == CardLocation.Extra && (!card.IsFaceUp || !card.IsType(CardType.Pendulum))))
                continue;
            uint level = card.GetLevel();
            if (level <= low || level >= high || AvailableGroupSlots(player, card) == 0)
                continue;
            if (CanCardBeSpecialSummoned(card, null, EgoSummonType.Pendulum, player, player, CardPosition.FaceUp, false, false))
                candidates.Add(card);
        }
        return candidates;
    }

    private uint AvailableGroupSlots(int player, EgoCard card) =>
        ~BuildMonsterPlaceDisabledMask(player, player, card, player) & 0x7Fu;

    // 5、6 共享一个额外怪兽区名额。每次选格都要给同组余下的卡保留至少一种合法摆法。
    private static uint ReserveGroupSlot(uint bit) => (bit & 0x60u) != 0 ? 0x60u : bit;

    private static uint ViableGroupSlots(ReadOnlySpan<uint> masks, uint used = 0)
    {
        uint available = masks[0] & ~used;
        if (masks.Length == 1)
            return available;
        uint result = 0;
        while (available != 0)
        {
            uint bit = 1u << BitOperations.TrailingZeroCount(available);
            available &= ~bit;
            if (ViableGroupSlots(masks[1..], used | ReserveGroupSlot(bit)) != 0)
                result |= bit;
        }
        return result;
    }

    private uint[]? GroupPlacementMasks(int player, IReadOnlyList<EgoCard> selected)
    {
        if (selected.Count is 0 or > 6)
            return null;
        HashSet<uint> onceCodes = [];
        var masks = new uint[selected.Count];
        for (int i = 0; i < selected.Count; i++)
        {
            var card = selected[i];
            if (card.Duel != this || card.Location is CardLocation.MonsterZone or CardLocation.Overlay or 0 ||
                (card.SpSummonOnceCode != 0 && !onceCodes.Add(card.SpSummonOnceCode)))
                return null;
            masks[i] = AvailableGroupSlots(player, card);
        }
        return ViableGroupSlots(masks) != 0 ? masks : null;
    }

    private async ValueTask<IReadOnlyList<EgoCard>> SelectPendulumGroup(GroupSummonPlan plan, CancellationToken ct)
    {
        var candidates = plan.Candidates;
        var hand = candidates.FirstOrDefault(c => c.Location == CardLocation.Hand);
        var extra = candidates.FirstOrDefault(c => c.Location == CardLocation.Extra);
        uint handSlots = hand is null ? 0 : AvailableGroupSlots(plan.Player, hand);
        uint extraSlots = extra is null ? 0 : AvailableGroupSlots(plan.Player, extra);
        static int Capacity(uint mask) => BitOperations.PopCount(mask & 0x1Fu) + ((mask & 0x60u) != 0 ? 1 : 0);
        int handCount = candidates.Count(c => c.Location == CardLocation.Hand);
        int max = Math.Min(Capacity(handSlots | extraSlots),
            Math.Min(handCount, Capacity(handSlots)) + Math.Min(candidates.Count - handCount, Capacity(extraSlots)));
        if (max == 0)
            return [];
        var prompt = new EgoCardSelectPrompt(plan.Player, candidates, 1, max, !plan.ByEffect, "pendulum_summon")
        {
            ValidateSelection = chosen => GroupPlacementMasks(plan.Player, chosen) is not null
        };
        var answer = await Interactions.SuspendAsync(prompt, ct);
        return answer is EgoCardsSelectedAnswer { Canceled: false } selection ? selection.Cards : [];
    }

    private void ExecuteGroupSummon(GroupSummonPlan plan, EgoPendingPrompt? fallback)
    {
        int player = plan.Player;
        bool succeeded = false;
        var suspended = Interactions.StartAndPump(async ct =>
        {
            EgoEffect? proc = null;
            IReadOnlyList<EgoCard> chosen;
            if (plan.Procedures.Count == 0)
                chosen = await SelectPendulumGroup(plan, ct);
            else
            {
                int index = plan.Procedures.Count == 1 ? 0 : await SelectOptionAsync(player,
                    [.. plan.Procedures.Select(p => p.Description.ToString(System.Globalization.CultureInfo.InvariantCulture))], ct: ct);
                proc = plan.Procedures[index];
                EgoGroup group = new();
                var ctx = new EgoEffectContext
                {
                    Duel = this, Effect = proc, TriggerPlayer = player, Handler = proc.Handler,
                    SummonArguments = [group, plan.ByEffect]
                };
                if (proc.AsyncOperation is not null)
                    await proc.AsyncOperation(ctx, ct);
                else
                    proc.Operation?.Invoke(ctx);
                Chains.RecordEffectUsage(player, proc);
                chosen = group.Count > 0 ? group.ToList() : ctx.Targets.ToList();
            }

            if (IsEnded || GroupPlacementMasks(player, chosen) is not { } masks)
                return;
            var places = new (int Slot, CardPosition Position)[chosen.Count];
            uint used = 0;
            for (int i = 0; i < chosen.Count; i++)
            {
                var card = chosen[i];
                if (!CanCardBeSpecialSummoned(card, proc, plan.Type, player, player, CardPosition.FaceUp, false, false))
                    return;
                uint viable = ViableGroupSlots(masks.AsSpan(i), used);
                var choice = await ChooseSpecialPlacement(card, player, player, CardPosition.FaceUp, viable, ct);
                if (choice is not { } place)
                    return;
                int slot = place.Slot ?? BitOperations.TrailingZeroCount(viable);
                if ((viable & (1u << slot)) == 0)
                    return;
                places[i] = (slot, place.Position);
                used |= ReserveGroupSlot(1u << slot);
            }

            // 先收齐整组选择再修改场面，保证没有半组入场、次数重复扣减或多次成功事件。
            for (int i = 0; i < chosen.Count; i++)
                if ((AvailableGroupSlots(player, chosen[i]) & (1u << places[i].Slot)) == 0)
                    return;
            for (int i = 0; i < chosen.Count; i++)
                CommitSpecialPlacement(chosen[i], player, places[i].Position, plan.Type | EgoSummonType.Special,
                    player, places[i].Slot, proc, false);
            if (plan.Type == EgoSummonType.Pendulum)
                _pendulumSummonedThisTurn[player] = true;
            succeeded = SpecialSummonComplete() != 0;
        }, onCompleted: () =>
        {
            if (!succeeded && !IsEnded && fallback is not null)
                RejectAndRetry(fallback);
            else if (succeeded && !IsEnded)
                EventBus.TryProcessPendingTriggers(EgoChainContinuation.IdleMainPhase);
        });
        if (suspended is not null)
            IssuePrompt(suspended);
    }
}
