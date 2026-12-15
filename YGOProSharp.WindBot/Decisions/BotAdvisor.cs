using System.Collections.Immutable;
using WindBot.Game;

namespace WindBot;

/// <summary>仅汇总公开场面。永不传递卡号、候选、手牌内容或牌堆顺序。</summary>
public readonly record struct BotPublicField(int LifePoints, int HandCount, int MonsterCount, int FaceDownMonsters,
    int SpellTrapCount, int SetSpellTraps, int? StrongestAttack, int? StrongestDefense);

public sealed record BotAdviceContext(Guid DuelId, long Version, int Seat, int Turn, string Phase,
    bool IsMyTurn, BotPublicField Self, BotPublicField Opponent, string PendingTactic);

/// <summary>一个大厅席位的一局授权。持有者只能给出下一次适用的战术，无权提交协议响应。</summary>
public sealed class BotAdvisor
{
    public const int LifetimeSeconds = 15;

    private static readonly IReadOnlyDictionary<string, WindBotPlayer> Strategies =
        new Dictionary<string, WindBotPlayer>(StringComparer.Ordinal)
        {
            ["summon_strongest"] = new(BotSkills.SummonStrongest),
            ["summon_over_opponent"] = new(BotSkills.SummonOverOpponent),
            ["direct_attack"] = new(BotSkills.DirectAttack),
            ["battle_plan"] = new WindBotPlayer().WithBattlePlan(new BotBattlePlan())
        };

    public static ImmutableArray<string> Tactics { get; } = [.. Strategies.Keys];
    public int Seat { get; }

    private readonly TimeProvider _clock;
    private sealed record State(long Owner, BotAdviceContext Context, Offer Pending = null);
    private static readonly State Closed = new(-1, null);
    private State _state;

    public BotAdvisor(int seat, TimeProvider clock = null)
    {
        if (seat is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(seat));
        Seat = seat;
        _clock = clock ?? TimeProvider.System;
    }

    // 状态只从未绑定变为活跃，再永久关闭。不同 Bot 的退出事件不能关闭已绑定的席位。
    internal bool Open(long owner, int seat, Duel duel)
    {
        if (seat != Seat || Volatile.Read(ref _state) != null)
            return false;
        var context = new BotAdviceContext(Guid.NewGuid(), 1, seat, 0, "Start", false,
            PublicField(duel.Fields[0]), PublicField(duel.Fields[1]), null);
        return Interlocked.CompareExchange(ref _state, new State(owner, context), null) == null;
    }

    internal void Close(long owner)
    {
        var state = Volatile.Read(ref _state);
        if (state?.Owner == owner)
            Interlocked.Exchange(ref _state, Closed);
    }

    public BotAdviceContext GetContext() => Current()?.Context;

    public bool TrySubmit(Guid duelId, long version, string tactic)
    {
        if (tactic == null || !Strategies.TryGetValue(tactic, out var strategy))
            return false;
        var state = Current();
        if (state?.Context == null || state.Context.DuelId != duelId || state.Context.Version != version
            || state.Pending != null)
            return false;
        var offer = new Offer(this, strategy, _clock.GetTimestamp());
        var next = state with
        {
            Context = state.Context with { Version = version + 1, PendingTactic = tactic },
            Pending = offer
        };
        return Swap(state, next);
    }

    internal void Refresh(long owner, Duel duel, bool retry)
    {
        // 仅在对局线程复制公开数值。读取方不持有 Duel、ClientCard 或可变集合。
        var state = Volatile.Read(ref _state);
        if (state?.Owner != owner)
            return;
        var self = PublicField(duel.Fields[0]);
        var opponent = PublicField(duel.Fields[1]);
        string phase = duel.Turn == 0 ? "Start" : duel.Phase.ToString();
        bool myTurn = duel.Turn > 0 && duel.Player == 0;
        while (state?.Owner == owner)
        {
            var old = state.Context;
            if (!retry && old.Turn == duel.Turn && old.Phase == phase && old.IsMyTurn == myTurn
                && old.Self == self && old.Opponent == opponent)
                return;
            var context = old with
            {
                Turn = duel.Turn, Phase = phase, IsMyTurn = myTurn, Self = self, Opponent = opponent,
                Version = old.Version + 1, PendingTactic = retry ? null : old.PendingTactic
            };
            var next = new State(owner, context, retry ? null : state.Pending);
            if (Swap(state, next))
                return;
            state = Volatile.Read(ref _state);
        }
    }

    private static BotPublicField PublicField(ClientField field)
    {
        int monsters = 0, faceDown = 0;
        int? attack = null, defense = null;
        foreach (var card in field.MonsterZone)
        {
            if (card == null) continue;
            monsters++;
            if (card.IsFacedown() || !card.IsFaceup())
            {
                faceDown++;
                continue;
            }
            if (card.IsAttack() && card.HasAttack)
                attack = Math.Max(attack ?? 0, card.Attack);
            if (card.IsDefense() && card.HasDefense)
                defense = Math.Max(defense ?? 0, card.Defense);
        }
        return new(field.LifePoints, field.Hand.Count, monsters, faceDown,
            field.SpellZone.Count(c => c != null), field.SpellZone.Count(c => c?.IsFacedown() == true), attack, defense);
    }

    private State Current()
    {
        var state = Volatile.Read(ref _state);
        while (state?.Pending is { } offer && offer.Expired)
        {
            var next = Clear(state);
            if (Swap(state, next))
                return next;
            state = Volatile.Read(ref _state);
        }
        return state;
    }

    private bool Swap(State expected, State value) =>
        ReferenceEquals(Interlocked.CompareExchange(ref _state, value, expected), expected);

    private static State Clear(State state) => state with
    {
        Pending = null,
        Context = state.Context with { PendingTactic = null, Version = state.Context.Version + 1 }
    };

    internal Offer Capture(long owner)
    {
        var state = Current();
        return state?.Owner == owner ? state.Pending : null;
    }

    // 询问开始后提交的建议不会改变当前选择。不匹配的菜单不消耗建议。
    internal sealed class Offer(BotAdvisor channel, WindBotPlayer strategy, long submitted)
    {
        internal bool Expired => channel._clock.GetElapsedTime(submitted) >= TimeSpan.FromSeconds(LifetimeSeconds);

        internal BotDecision? Decide(BotObservation board, ReadOnlySpan<BotAction> actions)
        {
            if (!board.IsMyTurn || Expired || strategy.Decide(board, actions) is not { } choice)
                return null;
            var state = Volatile.Read(ref channel._state);
            return state?.Pending == this && !Expired && channel.Swap(state, Clear(state)) ? choice : null;
        }
    }
}
