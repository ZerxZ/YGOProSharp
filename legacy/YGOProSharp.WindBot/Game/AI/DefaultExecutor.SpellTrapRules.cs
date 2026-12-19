namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>只使用 OnHintZone 在结算中确认的列。手牌发动或发动被无效时不会产生列效果。</summary>
    private protected bool SpellOrTrapWillBeNegated(ClientCard target, bool isCounter)
    {
        if (target == null || target.Location is not (CardLocation.SpellZone or CardLocation.Hand))
            return false;

        if (!isCounter && Enemy.HasInMonstersZone(_CardId.NaturalExterio, notDisabled: true, faceUp: true))
            return true;
        if (target.IsSpell())
        {
            if (Enemy.HasInMonstersZone(_CardId.NaturiaBeast, notDisabled: true, faceUp: true)) return true;
            if (HasActiveTrap(_CardId.ImperialOrder)) return true;
            if (Enemy.HasInMonstersZone(_CardId.SwordsmanLV7, notDisabled: true, faceUp: true)
                || Bot.HasInMonstersZone(_CardId.SwordsmanLV7, notDisabled: true, faceUp: true)) return true;
        }
        if (target.IsTrap() && HasActiveTrap(_CardId.RoyalDecreel)) return true;

        return target.Location == CardLocation.SpellZone && (target.IsSpell() || target.IsTrap())
            && DefaultCheckWhetherSpellActivateWillBeNegated(target);
    }

    private bool HasActiveTrap(int code) =>
        Enemy.HasInSpellZone(code, notDisabled: true, faceUp: true)
        || Bot.HasInSpellZone(code, notDisabled: true, faceUp: true);

    /// <summary>先排除占用和禁止的列，再尽量避开对方盖卡所在列。保留原有随机顺序。</summary>
    private protected void ChooseSpellTrapZone(ClientCard card, bool avoidImpermanence, List<int> excluded)
    {
        List<int> free = [];
        for (int seq = 0; seq < 5; seq++)
        {
            if (Bot.SpellZone[seq] != null || excluded?.Contains(seq) == true) continue;
            if (avoidImpermanence && card?.Location == CardLocation.Hand && infiniteImpermanenceNegatedColumns.Contains(seq))
                continue;
            free.Add(seq);
        }
        Util.ShuffleListInPlace(free);
        if (avoidImpermanence && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled()))
        {
            foreach (int seq in free)
            {
                if (Enemy.SpellZone[4 - seq]?.IsFacedown() == true) continue;
                AI.SelectPlace(1 << seq);
                return;
            }
        }
        AI.SelectPlace(free.Count == 0 ? 0 : 1 << free[0]);
    }

    /// <summary>卡组先判断是否需要连锁，再按对方卡号宣言。只有异画编号才折回原卡号。</summary>
    private protected bool DeclareCrossout(List<ClientCard> negateTargets)
    {
        if (Duel.LastChainPlayer != 1 || Util.GetLastChainCard() is not { } last) return false;
        int code = last.GetNonAltartCode();
        if (code == 0 || DefaultCheckWhetherCardIdIsNegated(code) || !Bot.HasInDeck(code)) return false;
        if (Card.Location != CardLocation.SpellZone)
            ChooseSpellTrapZone(Card, true, null);
        AI.SelectAnnounceID(code);
        negateTargets.AddRange(Enemy.MonsterZone.Where(c => c != null && c.IsFaceup() && c.IsCode(code)));
        return true;
    }
}
