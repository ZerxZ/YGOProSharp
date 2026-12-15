namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Activate only except this card is the target or we summon monsters.
    /// </summary>
    protected bool DefaultSolemnJudgment()
    {
        ChainInfo lastChain = Duel.CurrentChainInfo.LastOrDefault();
        if (lastChain != null &&
            lastChain.ActivatePlayer == 1 &&
            lastChain.RelatedCard.IsCode(_CardId.MysticalSpaceTyphoon, _CardId.GalaxyCyclone) &&
            lastChain.Targets.Any(card => card.IsFacedown() && card.Controller == 0))
        {
            return false;
        }

        return !Util.IsChainTargetOnly(Card) && !(Duel.Player == 0 && Duel.LastChainPlayer == -1) && !DefaultOnlyHorusSpSummoning() && DefaultTrap();
    }

    /// <summary>
    /// Activate only except we summon monsters.
    /// </summary>
    protected bool DefaultSolemnWarning()
    {
        return (Bot.LifePoints > 2000) && !(Duel.Player == 0 && Duel.LastChainPlayer == -1)
            && !DefaultOnlyHorusSpSummoning()
            && !(Util.GetLastChainCard()?.IsCode(_CardId.TreebornFrog) ?? false)
            && DefaultTrap();
    }

    /// <summary>
    /// Activate only except we summon monsters.
    /// </summary>
    protected bool DefaultSolemnStrike()
    {
        return (Bot.LifePoints > 1500) && !(Duel.Player == 0 && Duel.LastChainPlayer == -1) && !DefaultOnlyHorusSpSummoning() && DefaultTrap();
    }

    /// <summary>
    /// Check whether only Horus monster is special summoning.
    /// If returning true, should not negate the special summon since it can be special summoned again.
    /// </summary>
    /// <returns></returns>
    protected bool DefaultOnlyHorusSpSummoning()
    {
        if (Duel.SummoningCards.Count != 0)
        {
            bool notOnlyHorusFlag = false;
            foreach (ClientCard card in Duel.SummoningCards)
            {
                if (!card.HasSetcode(_Setcode.Horus) || card.LastLocation != CardLocation.Grave)
                {
                    notOnlyHorusFlag = true;
                    break;
                }
            }
            return !notOnlyHorusFlag;
        }
        return false;
    }

    /// <summary>
    /// Activate when all enemy monsters have better ATK.
    /// </summary>
    protected bool DefaultTorrentialTribute()
    {
        if (Util.HasChainedTrap(0) || !Util.IsAllEnemyBetter(true))
            return false;

        return Enemy.GetMonsters()
            .Any(card => !IsCardAlreadyHandledInCurrentChain(card));
    }

    /// <summary>
    /// Activate enemy have more S&T.
    /// </summary>
    protected bool DefaultHeavyStorm()
    {
        return Bot.GetSpellCount() < Enemy.GetSpellCount();
    }

    /// <summary>
    /// Activate before other winds, if enemy have more than 2 S&T.
    /// </summary>
    protected bool DefaultHarpiesFeatherDusterFirst()
    {
        return Enemy.GetSpellCount() >= 2;
    }

    /// <summary>
    /// Activate when one enemy monsters have better ATK.
    /// </summary>
    protected bool DefaultHammerShot()
    {
        return Util.IsOneEnemyBetter(true);
    }

    /// <summary>
    /// Activate when one enemy monsters have better ATK or DEF.
    /// </summary>
    protected bool DefaultDarkHole()
    {
        return Util.IsOneEnemyBetter();
    }

    /// <summary>
    /// Activate when one enemy monsters have better ATK or DEF.
    /// </summary>
    protected bool DefaultRaigeki()
    {
        return Util.IsOneEnemyBetter();
    }

    /// <summary>
    /// Activate when one enemy monsters have better ATK or DEF.
    /// </summary>
    protected bool DefaultSmashingGround()
    {
        return Util.IsOneEnemyBetter();
    }

    /// <summary>
    /// Activate when we have more than 15 cards in deck.
    /// </summary>
    protected bool DefaultPotOfDesires()
    {
        return Bot.Deck.Count > 15;
    }

    /// <summary>
    /// Set traps only and avoid block the activation of other cards.
    /// </summary>
    protected bool DefaultSpellSet()
    {
        return (Card.IsTrap() || Card.HasType(CardType.QuickPlay) || DefaultSpellMustSetFirst()) && Bot.GetSpellCountWithoutField() < 4;
    }

    /// <summary>
    /// Summon with no tribute, or with tributes ATK lower.
    /// </summary>
    protected bool DefaultMonsterSummon()
    {
        if (Card.Level <= 4)
            return true;

        if (!UniqueFaceupMonster())
            return false;
        int tributecount = (int)Math.Ceiling((Card.Level - 4.0d) / 2.0d);
        for (int j = 0; j < 7; ++j)
        {
            ClientCard tributeCard = Bot.MonsterZone[j];
            if (tributeCard == null) continue;
            if (tributeCard.GetDefensePower() < Card.Attack)
                tributecount--;
        }
        return tributecount <= 0;
    }

    /// <summary>
    /// Turn if all enemy is better.
    /// </summary>
    protected bool DefaultMonsterRepos()
    {
        if (Card.IsMonsterInvincible())
            return Card.IsDefense();

        if (Card.Attack == 0)
        {
            if (Card.IsFaceup() && Card.IsAttack())
                return true;
            if (Card.IsFaceup() && Card.IsDefense())
                return false;
        }

        if (Enemy.HasInMonstersZone(_CardId.BlueEyesChaosMAXDragon, true) &&
            Card.IsAttack() && (4000 - Card.Defense) * 2 > (4000 - Card.Attack))
            return false;
        if (Enemy.HasInMonstersZone(_CardId.BlueEyesChaosMAXDragon, true) &&
            Card.IsDefense() && Card.IsFaceup() &&
            (4000 - Card.Defense) * 2 > (4000 - Card.Attack))
            return true;

        bool enemyBetter = Util.IsAllEnemyBetter();
        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsDefense() && !enemyBetter &&
            (Card.Attack > Card.Defense || (Duel.Phase == DuelPhase.Main1 && Card.Attack >= Util.GetBestPower(Enemy))))
            return true;

        return false;
    }

    /// <summary>
    /// If spell will be negated
    /// </summary>
    protected bool DefaultSpellWillBeNegated(ClientCard currentCard = null)
    {
        return (Bot.HasInSpellZone(_CardId.ImperialOrder, true, true) || Enemy.HasInSpellZone(_CardId.ImperialOrder, true)) && !Util.ChainContainsCard(_CardId.ImperialOrder)
            || DefaultCheckWhetherCardIsNegated(currentCard ?? Card);
    }

    /// <summary>
    /// If trap will be negated
    /// </summary>
    protected bool DefaultTrapWillBeNegated(ClientCard currentCard = null)
    {
        return (Bot.HasInSpellZone(_CardId.RoyalDecreel, true, true) || Enemy.HasInSpellZone(_CardId.RoyalDecreel, true)) && !Util.ChainContainsCard(_CardId.RoyalDecreel)
            || DefaultCheckWhetherCardIsNegated(currentCard ?? Card);
    }

    /// <summary>
    /// If spell must set first to activate
    /// </summary>
    protected bool DefaultSpellMustSetFirst()
    {
        return Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true, true) || Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true);
    }

    /// <summary>
    /// Draw when we have Dark monster in hand,and banish random one. Can be overrided.
    /// </summary>
    protected bool DefaultAllureofDarkness()
    {
        ClientCard target = Bot.Hand.FirstOrDefault(card => card.HasAttribute(CardAttribute.Dark));
        return target != null;
    }
}
