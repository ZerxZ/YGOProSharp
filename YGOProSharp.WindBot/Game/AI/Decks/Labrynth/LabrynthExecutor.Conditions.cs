namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    /// <summary>
    /// Check negated turn count of id
    /// </summary>
    public int CheckCalledbytheGrave(int id)
    {
        if (DefaultCheckWhetherCardIdIsNegated(id)) return 1;
        return 0;
    }

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
    {
        if (card == null) return true;
        if (canBeTarget)
        {
            if (card.IsShouldNotBeTarget()) return false;
            if (((int)selfType & (int)CardType.Monster) > 0 && card.IsShouldNotBeMonsterTarget()) return false;
            if (((int)selfType & (int)CardType.Spell) > 0 && card.IsShouldNotBeSpellTrapTarget()) return false;
            if (((int)selfType & (int)CardType.Trap) > 0
                && (card.IsShouldNotBeSpellTrapTarget() || (!card.IsDisabled() && notToBeTrapTargetList.Contains(card.Id)))) return false;
        }
        return true;
    }

    /// <summary>
    /// Whether spell or trap will be negate. If so, return true.
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
        => SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    /// <summary>预判即将出场的怪兽时，当前行动卡可能是负责特召的陷阱。</summary>
    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0)
    {
        if (toFieldCheck && (type & CardType.Monster) != 0)
        {
            return ((type & CardType.Link) == 0 && DefaultCheckWhetherNumber41IsActive())
                || Enemy.HasInSpellZone(CardId.SkillDrain, notDisabled: true, faceUp: true);
        }
        if (Card == null) return false;
        if ((Card.IsSpell() || Card.IsTrap()) && CheckSpellWillBeNegate()) return true;
        if (CheckCalledbytheGrave(Card.Id) > 0) return true;
        if (Card.IsMonster() && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if ((toFieldCheck || Card.IsDefense()) && DefaultCheckWhetherNumber41IsActive()) return true;
            if (Enemy.HasInSpellZone(CardId.SkillDrain, notDisabled: true, faceUp: true)) return true;
        }
        return disablecheck && Card.IsDisabled();
    }

    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null && (Duel.Player == 0 || Bot.GetMonsterCount() > 0)) return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(bool isLabrynth = true)
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw()
            && (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2))
        {
            return CheckLabrynthShouldStopAfterDrawThreat(isLabrynth);
        }
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc, bool isLabrynth = true)
    {
        if (CheckShouldNoMoreSpSummon(isLabrynth)) return true;
        if (!CheckAtAdvantage() || !DefaultCheckWhetherEnemyCanDraw() || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)) return false;
        bool match = false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) match = true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) match = true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) match = true;
        if (!match) return false;
        return CheckLabrynthShouldStopAfterDrawThreat(isLabrynth);
    }

    public bool CheckLabrynthShouldStopAfterDrawThreat(bool isLabrynth)
    {
        if (!isLabrynth) return true;
        if (cooclockAffected)
        {
            if (Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth))) return true;
            if (Duel.Player == 0 && !summoned) return true;
            if (setTrapThisTurn.Count() == 0) return true;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(lastcard.Id)) return false;

        return true;
    }

    public bool CheckChainContainEnemyMaxxC()
    {
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card.Controller == 1 && card.IsCode(_CardId.MaxxC)) return true;
        }

        return false;
    }

    public bool CheckBigWelcomeCanSpSummon(int cardId)
    {
        return Bot.HasInHandOrInGraveyard(cardId) || Bot.HasInDeck(cardId);
    }

    public int CompareUsableAttack(ClientCard cardA, ClientCard cardB)
        => CompareReadyAttack(cardA, cardB, summonThisTurn);
}
