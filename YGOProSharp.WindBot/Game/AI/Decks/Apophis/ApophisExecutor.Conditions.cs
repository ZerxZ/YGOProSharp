namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType) =>
        CanTargetByEffect(card, canBeTarget, selfType);

    /// <summary>
    /// Check whether'll be negated
    /// </summary>
    /// <param name="isCounter">check whether card itself is disabled.</param>
    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0, bool ignore41 = false)
    {
        bool isMonster = type == 0 && Card.IsMonster();
        isMonster |= (type & CardType.Monster) != 0;
        bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
        isSpellOrTrap |= (type & (CardType.Spell | CardType.Trap)) != 0;
        bool isCounter = (type & CardType.Counter) != 0;
        if (isSpellOrTrap && toFieldCheck)
        {
            if (CheckSpellWillBeNegate(isCounter)) return true;
            if (DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return true;
        }
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if (!ignore41 && ((toFieldCheck && (type & CardType.Link) == 0) || Card.IsDefense()))
            {
                if (DefaultCheckWhetherNumber41IsActive()) return true;
            }
            if (Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return true;
        }
        if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
        return false;
    }

    /// <summary>
    /// Whether spell or trap will be negate. If so, return true.
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        return CheckCardShouldNegate(lastcard);
    }

    public bool CheckCardShouldNegate(ClientCard card)
    {
        if (card == null) return false;
        if (card.IsMonster() && card.HasSetcode(_Setcode.TimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (NotToNegateIdList.Contains(card.Id)) return false;
        if (card.HasSetcode(_Setcode.Danger) && card.Location == CardLocation.Hand) return false;
        if (card.IsMonster() && card.Location == CardLocation.MonsterZone && card.HasPosition(CardPosition.Defence))
        {
            if (DefaultCheckWhetherNumber41IsActive()) return false;
        }
        if (DefaultCheckWhetherCardIsNegated(card)) return false;
        if (card.Location == CardLocation.SpellZone)
        {
            int sequence = card.Sequence;
            if (card.Controller == 1) sequence = 4 - sequence;
            if (infiniteImpermanenceNegatedColumns.Contains(sequence)) return false;
        }
        if (card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus, _CardId.MaxxC)) return false;
        if (card.IsDisabled()) return false;

        return true;
    }

    public bool CheckCardShouldNegate(ChainInfo chainInfo)
    {
        if (chainInfo == null) return false;
        ClientCard card = chainInfo.RelatedCard;

        if (card == null) return false;
        if (card.IsMonster() && card.HasSetcode(_Setcode.TimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (NotToNegateIdList.Contains(card.Id)) return false;
        if (card.HasSetcode(_Setcode.Danger) && card.Location == CardLocation.Hand) return false;
        if (card.IsMonster() && chainInfo.HasLocation(CardLocation.MonsterZone) && chainInfo.HasPosition(CardPosition.Defence))
        {
            if (DefaultCheckWhetherNumber41IsActive()) return false;
        }
        if (DefaultCheckWhetherCardIsNegated(card)) return false;
        if (Duel.Player == 1 && card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus)) return false;
        if (card.IsDisabled()) return false;

        return true;
    }

    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null && (Duel.Player == 0 || Bot.GetMonsterCount() > 0)) return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon()
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw() && (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2))
        {
            return true;
        }
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc)
    {
        if (CheckShouldNoMoreSpSummon()) return true;
        if (!DefaultCheckWhetherEnemyCanDraw() || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;

        return false;
    }

    public bool CheckWhetherCanSummon()
    {
        return Duel.Player == 0 && Duel.Phase < DuelPhase.End && summonCount > 0;
    }

    public bool CheckWhetherCanActivateMonsterEffect(CardAttribute attribute)
    {
        if (Bot.HintDescriptions.Contains(Util.GetStringId(CardId.DominusSpark, 3))
        && (attribute & (CardAttribute.Earth | CardAttribute.Water | CardAttribute.Fire | CardAttribute.Wind)) != 0)
        {
            return false;
        }
        if (Bot.HintDescriptions.Contains(Util.GetStringId(CardId.DominusImpulse, 2))
        && (attribute & (CardAttribute.Light | CardAttribute.Earth | CardAttribute.Wind)) != 0)
        {
            return false;
        }
        if (Bot.HintDescriptions.Contains(Util.GetStringId(CardId.DominusPurge, 2))
        && (attribute & (CardAttribute.Dark | CardAttribute.Water | CardAttribute.Fire)) != 0)
        {
            return false;
        }
        return true;
    }

    public int CompareUsableAttack(ClientCard cardA, ClientCard cardB)
    {
        if (cardA == null && cardB == null)
            return 0;
        if (cardA == null)
            return -1;
        if (cardB == null)
            return 1;
        int powerA = (cardA.IsDefense() && summonThisTurn.Contains(cardA)) ? 0 : cardA.Attack;
        int powerB = (cardB.IsDefense() && summonThisTurn.Contains(cardB)) ? 0 : cardB.Attack;
        if (powerA < powerB)
            return -1;
        if (powerA == powerB)
            return CardContainer.CompareCardLevel(cardA, cardB);
        return 1;
    }
}
