namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
        => CanTargetByEffect(card, canBeTarget, selfType);

    public bool CheckWhetherHaveFinalMonster()
    {
        foreach (ClientCard monster in Bot.MonsterZone)
        {
            if (monster == null) continue;
            if (monster.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir) && monster.IsDefense()) return true;
            if (monster.IsCode(CardId.AbyssDweller) && monster.Overlays.Count() > 0) return true;
            if (monster.IsCode(CardId.RyzealDeadnader) && monster.Overlays.Count() > 0) return true;
        }

        return false;
    }

    /// <summary>
    /// Check whether'll be negated
    /// </summary>
    /// <param name="isCounter">check whether card itself is disabled.</param>
    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0, bool ignore41 = false)
    {
        bool isMonster = type == 0 && Card.IsMonster();
        isMonster |= ((int)type & (int)CardType.Monster) != 0;
        bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
        isSpellOrTrap |= (((int)type & (int)CardType.Spell) != 0) || (((int)type & (int)CardType.Trap) != 0);
        bool isCounter = ((int)type & (int)CardType.Counter) != 0;
        if (isSpellOrTrap && toFieldCheck && CheckSpellWillBeNegate(isCounter))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if (!ignore41 && ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense()))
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
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
        => SpellOrTrapWillBeNegated(target ?? Card, isCounter);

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
        if (card.IsMonster() && card.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (NotToNegateIdList.Contains(card.Id)) return false;
        if (card.HasSetcode(_Setcode.Danger) && card.Location == CardLocation.Hand) return false;
        if (card.IsMonster() && card.Location == CardLocation.MonsterZone && card.HasPosition(CardPosition.Defence))
        {
            if (DefaultCheckWhetherNumber41IsActive()) return false;
        }
        if (DefaultCheckWhetherCardIsNegated(card)) return false;
        if (Duel.Player == 1 && card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus)) return false;
        if (card.IsDisabled()) return false;

        return true;
    }

    public bool CheckCardShouldNegate(ChainInfo chainInfo)
    {
        if (chainInfo == null) return false;
        ClientCard card = chainInfo.RelatedCard;

        if (card == null) return false;
        if (card.IsMonster() && card.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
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
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw()
            && (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2))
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
}
