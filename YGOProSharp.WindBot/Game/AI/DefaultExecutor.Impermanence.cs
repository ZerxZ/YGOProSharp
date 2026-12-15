namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private protected int PickOpenSpellZone(ClientCard card, bool avoidImpermanence, bool preferSafeColumn = false)
    {
        List<int> columns = [0, 1, 2, 3, 4];
        Util.ShuffleListInPlace(columns);
        bool avoidSets = preferSafeColumn && avoidImpermanence && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled());
        int fallback = 0;
        foreach (int column in columns)
        {
            if (Bot.SpellZone[column] != null) continue;
            if (avoidImpermanence && card?.Location == CardLocation.Hand
                && infiniteImpermanenceNegatedColumns.Contains(column)) continue;
            int zone = 1 << column;
            if (!avoidSets || Enemy.SpellZone[4 - column]?.IsFacedown() != true) return zone;
            if (fallback == 0) fallback = zone;
        }
        return fallback;
    }

    /// <summary>盖放的泡影可以连锁同列魔陷，或在自身即将被处理时使用。</summary>
    private protected bool ShouldChainSetImpermanence()
    {
        if (Card?.Location != CardLocation.SpellZone) return false;
        var last = Util.GetLastChainCard();
        if (Util.IsChainTarget(Card) || last?.Controller == 1 && last.IsCode(_CardId.HarpiesFeatherDuster))
            return true;

        int column = Array.IndexOf(Bot.SpellZone, Card);
        if (column is < 0 or > 4) return false;
        ClientCard opposite = Enemy.SpellZone[4 - column];
        if (opposite == null) return false;
        return opposite == last && last.Controller == 1 && last.Location == CardLocation.SpellZone
            || Duel.Player == 0 && opposite.IsFaceup() && opposite.IsFloodgate() && !opposite.IsDisabled();
    }

    private bool CanImpermanenceTarget(ClientCard monster) =>
        monster is { Controller: 1, Location: CardLocation.MonsterZone }
        && monster.IsFaceup() && !ChainInterruptions.Covered(Duel, monster)
        && !monster.IsShouldNotBeTarget() && !monster.IsShouldNotBeSpellTrapTarget();

    private protected bool TryCounterWithImpermanence(Func<bool> skipNegation = null,
        Func<ClientCard> priorityTarget = null, bool preferSafeColumn = true, bool proactive = false)
    {
        var monsters = Enemy.GetMonsters();
        ClientCard target = Duel.LastChainPlayer == 0 ? null
            : monsters.FirstOrDefault(c => CanImpermanenceTarget(c) && c.IsMonsterShouldBeDisabledBeforeItUseEffect());
        if (target == null && (proactive || ShouldChainSetImpermanence()))
        {
            target = priorityTarget?.Invoke();
            if (!CanImpermanenceTarget(target))
                target = monsters.Where(CanImpermanenceTarget).MaxBy(c => c.Attack);
        }
        if (target == null)
        {
            target = Util.GetLastChainCard();
            if (!CanImpermanenceTarget(target) || skipNegation?.Invoke() == true) return false;
        }

        // 选定有效目标后再排入指令。是否封锁该列，等结算时的 HINT_ZONE 确认。
        if (Card.Location == CardLocation.Hand)
        {
            if (preferSafeColumn) ChooseSpellTrapZone(Card, true, null);
            else AI.SelectPlace(PickOpenSpellZone(Card, true));
        }
        AI.SelectCard(target);
        return true;
    }

    /// <summary>相剑和教导先选本连锁尚未预定无效的怪兽，只有选到目标后才更新计划。</summary>
    private protected bool CounterWithPlannedImpermanence(List<ClientCard> pending,
        Func<ClientCard> priority, Func<List<ClientCard>> chainTargets)
    {
        ClientCard target;
        if (ShouldChainSetImpermanence())
        {
            target = priority();
            if (!CanImpermanenceTarget(target) || pending.Contains(target))
                target = Enemy.GetMonsters().FirstOrDefault(c => CanImpermanenceTarget(c) && !pending.Contains(c));
        }
        else
        {
            target = chainTargets().FirstOrDefault(CanImpermanenceTarget);
        }
        if (target == null) return false;
        pending.Add(target);
        if (Card.Location == CardLocation.Hand) ChooseSpellTrapZone(Card, true, null);
        AI.SelectCard(target);
        return true;
    }
}
