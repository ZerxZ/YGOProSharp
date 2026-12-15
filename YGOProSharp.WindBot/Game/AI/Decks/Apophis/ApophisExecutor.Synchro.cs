namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool Level10SynchroSummon()
    {
        if (!Level10SynchroSummonCheck()) return false;
        if (!Card.IsCode(new List<int> { CardId.BaronneDeFleur, CardId.SwordsoulSupremeSovereignChengying }))
        {
            return false;
        }

        int decideSummonId = 0;
        // select which to summon
        if (GetBotBestPower(true) < Util.GetBestPower(Enemy) && Util.GetBestPower(Enemy) > 3000
            && (!CheckWhetherCanActivateMonsterEffect(CardAttribute.Wind) || lodeSpSummonEffectResolved)
            && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1)
        {
            int banishCount = Bot.Banished.Count() + Enemy.Banished.Count();
            if (3000 + banishCount * 200 >= Util.GetBestPower(Enemy)
                && Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.SwordsoulSupremeSovereignChengying))
                && !Card.IsCode(CardId.SwordsoulSupremeSovereignChengying))
            {
                return false;
            }
            decideSummonId = CardId.SwordsoulSupremeSovereignChengying;
        }
        if (decideSummonId == 0 && CheckWhetherCanActivateMonsterEffect(CardAttribute.Wind)
            && Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.BaronneDeFleur))
            && !Card.IsCode(CardId.BaronneDeFleur))
        {
            return false;
        }
        if (decideSummonId == 0 && !CheckWhetherCanActivateMonsterEffect(CardAttribute.Wind)
            && Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.SwordsoulSupremeSovereignChengying))
            && !Card.IsCode(CardId.SwordsoulSupremeSovereignChengying))
        {
            return false;
        }

        ClientCard level4Monster = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && c.Level == 4 && c.IsCode(CardId.PrimiteDragonEtherBeryl));

        if (level4Monster == null)
        {
            // find level4 monster with lowest power
            level4Monster = Bot.GetMonsters().OrderBy(c => c.GetDefensePower()).FirstOrDefault(c => c.IsFaceup() && c.Level == 4 && !c.HasType(CardType.Xyz | CardType.Link));
        }
        if (level4Monster == null)
        {
            return false;
        }

        ClientCard level6Tuner = Bot.GetMonsters().OrderBy(c => c.GetDefensePower()).FirstOrDefault(c => c.IsFaceup() && c.Level == 6 && c.IsTuner());
        if (level6Tuner == null)
        {
            return false;
        }
        AI.SelectMaterials(new List<ClientCard> { level4Monster, level6Tuner });
        return true;
    }

    public bool Level10SynchroSummonCheck()
    {
        if (CheckShouldNoMoreSpSummon()) return false;
        if (GetSpecialSummonDrawCount(CardLocation.Extra) > 1 && CheckAtAdvantage()) return false;

        return true;
    }

    public bool SwordsoulSupremeSovereignChengyingActivate()
    {
        if (CheckWhetherNegated()) return false;
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool BaronneDeFleurNegateEffect()
    {
        if (ActivateDescription != Util.GetStringId(CardId.BaronneDeFleur, 1))
        {
            return false;
        }
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (Duel.LastChainPlayer == 1 && lastChainCard != null)
        {
            if (CheckAtAdvantage() && lastChainCard.IsCode(new List<int> { _CardId.MaxxC, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus, _CardId.MulcharmyPurulia }))
            {
                return false;
            }
            if (Duel.LastChainTargets.Contains(Card) && lastChainCard.IsCode(_CardId.EffectVeiler, _CardId.InfiniteImpermanence, _CardId.BreakthroughSkill))
            {
                return false;
            }
        }
        currentNegateCardList.Add(lastChainCard);
        return true;
    }

    public bool BaronneDeFleurActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BaronneDeFleur, 1))
        {
            // negate
            return false;
        }
        else if (Duel.Phase == DuelPhase.Standby)
        {
            // special summon
            // TODO waiting for handle OnCardHint
            return false;
        }
        else
        {
            // destroy
            List<ClientCard> targetList = GetNormalEnemyTargetList();
            if (targetList.Count() > 0)
            {
                return true;
            }
        }

        return false;
    }
}
