namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private protected static bool CanTargetByEffect(ClientCard card, bool requiresTarget, CardType source)
    {
        if (!requiresTarget || card == null) return true;
        if (card.IsShouldNotBeTarget()) return false;
        if ((source & CardType.Monster) != 0 && card.IsShouldNotBeMonsterTarget()) return false;
        if ((source & CardType.Spell) != 0 && card.IsShouldNotBeSpellTrapTarget()) return false;
        if ((source & CardType.Trap) != 0 && card.IsShouldNotBeSpellTrapTarget() && !card.IsDisabled()) return false;
        return true;
    }

    /// <summary>本回合刚以守备表示出场的怪兽不能转攻，比较可用攻击力时按零计算。</summary>
    private protected static int CompareReadyAttack(ClientCard a, ClientCard b, List<ClientCard> summoned)
    {
        if (a == null) return b == null ? 0 : -1;
        if (b == null) return 1;
        int left = a.IsDefense() && summoned.Contains(a) ? 0 : a.Attack;
        int right = b.IsDefense() && summoned.Contains(b) ? 0 : b.Attack;
        return left == right ? CardContainer.CompareCardLevel(a, b) : left.CompareTo(right);
    }

    private protected bool PreferDefence(int cardId)
    {
        var data = CardDatabase.Get(cardId);
        if (data == null) return false;
        if ((Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2 || Duel.Player == 1) && data.Defense >= data.Attack)
            return true;
        if (Duel.Player == 1 && Util.IsOneEnemyBetterThanValue(data.Attack, true))
            return true;
        return Util.IsAllEnemyBetterThanValue(Math.Max(Util.GetBestAttack(Bot), data.Attack), true);
    }

    private protected bool ShouldChangeBattlePosition()
    {
        if (Card.Attack <= 0) return !Card.IsDefense();
        int bestAttack = Bot.GetMonsters().Select(c => c.Attack).Prepend(0).Max();
        bool enemyStronger = Util.IsAllEnemyBetterThanValue(bestAttack, true);
        return enemyStronger ? Card.IsAttack() : Card.IsDefense();
    }
}
