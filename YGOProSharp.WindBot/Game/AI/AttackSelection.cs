namespace WindBot.Game.AI;

/// <summary>执行器的攻击预选与取消记录。只有怪兽区变化、宣言成功或切换阶段后才重试被拒的攻击者。</summary>
internal sealed class AttackSelection
{
    internal HashSet<ClientCard> Rejected { get; } = new();
    internal ClientCard Attacker { get; private set; }
    internal ClientCard Target { get; private set; }
    internal bool HasPending => Attacker != null;
    private bool _expectWin;

    internal void Remember(ClientCard attacker, ClientCard target, bool expectWin = false)
    {
        Attacker = attacker;
        Target = target;
        _expectWin = expectWin;
    }

    internal void ClearPending() => Remember(null, null);

    internal void Reset()
    {
        ClearPending();
        Rejected.Clear();
    }

    internal IList<ClientCard> SelectTarget(Executor executor, IList<ClientCard> cards, bool cancelable)
    {
        if (!HasPending)
            return null;
        // 卡组可能有意主动交换。只复核原本按公开数值能单方面击破的默认攻击。
        int power = Attacker.GetAttackPower();
        if (Target != null && cards.Contains(Target) && (!_expectWin || Damage(power, Target).HasValue))
            return [Target];
        if (FindReplacement(executor, cards, power) is { } replacement)
        {
            // 攻击指令已经提交，换目标不再重复发送攻击对话或指令。
            Remember(Attacker, replacement, expectWin: true);
            return [replacement];
        }
        if (!cancelable)
            return null;

        Cancel();
        return [];
    }

    private ClientCard FindReplacement(Executor executor, IList<ClientCard> cards, int power)
    {
        if (Attacker.Controller != 0 || Attacker.Location != CardLocation.MonsterZone || !Attacker.IsFaceup()
            || executor.Duel.GetCard(0, CardLocation.MonsterZone, Attacker.Sequence) != Attacker)
            return null;

        // 同伤害按询问顺序。只比较能击破的公开目标，再由卡组排除危险战斗。
        var choices = cards.Select(card => (Card: card, Damage: Damage(power, card)))
            .Where(item => item.Damage.HasValue).OrderByDescending(item => item.Damage);
        foreach (var (card, _) in choices)
            if (CanBattle(executor, Attacker, card, power) && Attacker.RealPower > card.RealPower)
                return card;
        return null;
    }

    internal void Cancel()
    {
        if (HasPending)
            Rejected.Add(Attacker);
        ClearPending();
    }

    internal static int? Damage(int power, ClientCard defender) =>
        defender is { Controller: 1, Location: CardLocation.MonsterZone, Id: > 0 }
            ? BotBattlePlan.Damage(power, BotPerspective.Monster(defender)) : null;

    internal static bool CanBattle(Executor executor, ClientCard attacker, ClientCard defender, int power)
    {
        attacker.RealPower = power;
        defender.RealPower = defender.GetDefensePower();
        return executor.OnPreBattleBetween(attacker, defender);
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
                ? ai.SafeEffects(battle.ActivableCards, battle.ActivableDescs).FirstOrDefault()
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
        int life = ai.Duel.Fields[1].LifePoints;
        var lethal = life > 0 ? attackers.FirstOrDefault(c => c.CanDirectAttack && c.GetAttackPower() >= life) : null;
        if (defenders.Count == 0)
        {
            // 明确的首攻指令优先。无指令时先看能否取胜，跳过已知零伤害的空场直攻。
            var direct = preferred && first.CanDirectAttack ? first : lethal ?? attackers.LastOrDefault(ShouldAttackDirectly);
            return direct == null ? null : ai.Attack(direct, null);
        }

        if (!preferred)
        {
            // 只剩一只表侧守备怪时，优先让刚好能打过的怪兽去解场，保留高打点直攻。
            var next = lethal;
            if (next == null && defenders is [var blocker] && blocker.IsFaceup() && blocker.IsDefense()
                && blocker.HasDefense && blocker.Defense >= 0)
                next = attackers.LastOrDefault(card => card.GetAttackPower() > blocker.Defense);
            if (next != null && attackers.Remove(next))
                attackers.Insert(0, next);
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

    // 零攻效果怪兽可能需要战斗才能触发效果。未知数值也交给原有规则。
    internal static bool ShouldAttackDirectly(ClientCard card) => card.CanDirectAttack
        && (card.GetAttackPower() > 0 || !card.HasAttack || card.HasType(CardType.Effect) && !card.IsDisabled());
}
