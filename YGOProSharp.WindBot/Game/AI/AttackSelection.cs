namespace WindBot.Game.AI;

/// <summary>执行器的攻击预选与取消记录。只有怪兽区变化、宣言成功或切换阶段后才重试被拒的攻击者。</summary>
internal sealed class AttackSelection
{
    internal HashSet<ClientCard> Rejected { get; } = new();
    internal ClientCard Attacker { get; private set; }
    internal ClientCard Target { get; private set; }
    internal bool HasPending => Attacker != null;

    internal void Remember(ClientCard attacker, ClientCard target)
    {
        Attacker = attacker;
        Target = target;
    }

    internal void ClearPending() => Remember(null, null);

    internal void Reset()
    {
        ClearPending();
        Rejected.Clear();
    }

    internal IList<ClientCard> SelectTarget(IList<ClientCard> cards, bool cancelable)
    {
        if (!HasPending)
            return null;
        if (Target != null && cards.Contains(Target))
            return [Target];
        if (!cancelable)
            return null;

        Rejected.Add(Attacker);
        ClearPending();
        return [];
    }

    internal BattlePhaseAction Choose(GameAI ai, BattlePhase battle)
    {
        // 卡组回调接收怪兽实体，同一只怪兽的多个指令只询问一次。
        var attackers = new List<ClientCard>(battle.AttackableCards.Count);
        foreach (var card in battle.AttackableCards)
            if (!Rejected.Contains(card) && !attackers.Contains(card))
                attackers.Add(card);
        attackers.Sort(CardContainer.CompareCardAttackPower);
        attackers.Reverse();

        var defenders = ai.Duel.Fields[1].GetMonsters();
        defenders.Sort(CardContainer.CompareDefensePower);
        defenders.Reverse();

        if (attackers.Count > 0 && ChooseAttack(ai, attackers, defenders) is { } decision)
            return decision;
        if (battle.CanMainPhaseTwo)
            return ai.ToMainPhase2();
        if (battle.CanEndPhase)
            return ai.ToEndPhase();

        // 无法离开战斗阶段时必须提交合法动作。不再绑定刚取消过的目标，避免重复取消。
        if (battle.AttackableCards.Count > 0)
        {
            var fallback = ai.Attack(battle.AttackableCards[0], defenders.FirstOrDefault());
            ClearPending();
            return fallback;
        }
        if (battle.ActivableCards.Count > 0)
        {
            int index = ai.IsTag
                ? TagTeamPolicy.SafeEffects(ai.Duel, battle.ActivableCards, battle.ActivableDescs).FirstOrDefault()
                : 0;
            return battle.Activation(index);
        }
        return ai.ToEndPhase();
    }

    private static BattlePhaseAction ChooseAttack(GameAI ai, List<ClientCard> attackers, List<ClientCard> defenders)
    {
        var executor = ai.Executor;
        var first = executor.OnSelectAttacker(attackers, defenders);
        bool preferred = first != null && attackers.Remove(first);
        if (preferred)
            attackers.Insert(0, first);

        if (executor.OnBattle(attackers, defenders) is { } result)
            return result;
        if (defenders.Count == 0)
        {
            // 空场时也尊重卡组指定的首攻怪兽。未指定时按旧顺序从低攻击力开始。
            var direct = preferred && first.CanDirectAttack ? first : attackers.LastOrDefault(card => card.CanDirectAttack);
            return direct == null ? null : ai.Attack(direct, null);
        }

        for (int i = 0; i < attackers.Count; i++)
        {
            var attacker = attackers[i];
            attacker.IsLastAttacker = i == attackers.Count - 1;
            if (executor.OnSelectAttackTarget(attacker, defenders) is { } choice)
                return choice;
        }
        return null;
    }
}
