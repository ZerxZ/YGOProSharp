namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool IceRyzealSpSummonFirst()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= GetLevel4CountOnField() >= 2;
            if (flag) return false;
        }
        List<ClientCard> costList = GetCostFromHandAndFieldFirst(Card);
        if (costList.Count() > 0)
        {
            AI.SelectCard(costList);
            return true;
        }

        return false;
    }

    public bool IceRyzealSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= GetLevel4CountOnField() >= 2;
            if (flag) return false;
        }
        if (Card.Level != 4) return false;
        if (summonCount <= 0 && GetLevel4CountOnField() == 1)
        {
            List<ClientCard> firstCostList = GetCostFromHandAndField(Card, false);
            if (firstCostList.Count() > 0)
            {
                AI.SelectCard(firstCostList);
                return true;
            }
            if (Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled() && c.IsFloodgate()) || !CheckWhetherHaveFinalMonster())
            {
                List<ClientCard> costList = GetCostFromHandAndField(Card, true);
                if (costList.Count() > 0)
                {
                    AI.SelectCard(costList);
                    return true;
                }
            }
        }

        return false;
    }

    public bool IceRyzealSummon()
    {
        if (CheckWhetherNegated(true, true)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= GetLevel4CountOnField() >= 2;
            if (flag) return false;
        }
        summonCount -= 1;
        return true;
    }

    public bool IceRyzealActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Deck) && GetLevel4CountOnField() >= 2)
        {
            return false;
        }
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool ThodeRyzealSpSummon()
    {
        int lv4Count = GetLevel4CountOnField();
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= lv4Count >= 2;
            flag |= lv4Count == 1 && summonCount > 0;
            if (flag) return false;
        }
        bool spsummonFlag = lv4Count == 1;
        spsummonFlag |= !CheckWhetherNegated(true, true, CardType.Monster) && Bot.HasInDeck(CardId.IceRyzeal, CardId.ExRyzeal)
            && !activatedCardIdList.Contains(CardId.ThodeRyzeal) && DefaultCheckWhetherBotCanSearch();
        if (GetLevel4CountOnField() == 0)
        {
            spsummonFlag |= GetLevel4FinalCountOnField(true, out _) >= 2 && !CheckWhetherHaveFinalMonster();
        }

        return spsummonFlag;
    }

    public bool ThodeRyzealSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            int lv4Count = GetLevel4CountOnField();
            if (lv4Count == 1)
            {
                bool flag = !activatedCardIdList.Contains(CardId.ThodeRyzeal);
                flag &= !(Bot.HasInHand(CardId.ExRyzeal) && !activatedCardIdList.Contains(CardId.ExRyzeal));
                if (flag)
                {
                    summonCount -= 1;
                    return true;
                }
            }
            bool skipFlag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            skipFlag |= lv4Count >= 2;
            if (skipFlag) return false;
        }
        if (CheckWhetherNegated(true)) return false;

        summonCount -= 1;
        return true;
    }

    public bool ThodeRyzealActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool NodeRyzealSpSummon()
    {
        int lv4Count = GetLevel4CountOnField();
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= lv4Count >= 2;
            flag |= lv4Count == 1 && summonCount > 0;
            if (flag) return false;
        }
        bool spsummonFlag = lv4Count == 1;
        spsummonFlag |= !CheckWhetherNegated(true, true, CardType.Monster) && Bot.Graveyard.Any(c => !c.HasType(CardType.Xyz) && c.HasSetcode(SetcodeRyzeal) && c.Level == 4);
        return spsummonFlag;
    }

    public bool NodeRyzealSpSummonFirst()
    {
        int lv4Count = GetLevel4CountOnField();
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Deck | CardLocation.Extra))
        {
            bool flag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= lv4Count >= 2;
            flag |= lv4Count == 1 && summonCount > 0;
            if (flag) return false;
        }
        if (!activatedCardIdList.Contains(Card.Id) && GetCostFromHandAndField(Card, false).Count() > 0)
        {
            return true;
        }
        return false;
    }

    public bool NodeRyzealActivate()
    {
        if (NodeRyzealActivateInner(true))
        {
            return true;
        }

        return false;
    }

    public bool NodeRyzealActivateFirst()
    {
        if (NodeRyzealActivateInner(false))
        {
            return true;
        }

        return false;
    }

    public bool NodeRyzealActivateInner(bool sendNotNessary)
    {
        if (CheckWhetherNegated(true)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave | CardLocation.Extra))
        {
            if (Bot.GetMonsters().Count(c => c.HasType(CardType.Xyz) && c.IsFaceup()) > 0) return false;
        }

        ClientCard nonLightDarkTarget = Bot.Graveyard.Where(c => c != null && !c.HasType(CardType.Xyz) && c.HasSetcode(SetcodeRyzeal) && c.Level == 4
            && !c.HasAttribute((CardAttribute)attrbuteLightDark)).OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
        ClientCard normalTarget = Bot.Graveyard.Where(c => c != null && !c.HasType(CardType.Xyz) && c.HasSetcode(SetcodeRyzeal) && c.Level == 4
            && c != nonLightDarkTarget).OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
        if (nonLightDarkTarget == null || normalTarget == null) return false;
        List<ClientCard> rebornTarget = new List<ClientCard> { nonLightDarkTarget, normalTarget };

        List<ClientCard> firstCostList = GetCostFromHandAndField(Card, false);
        if (firstCostList.Count() > 0)
        {
            AI.SelectCard(firstCostList);
            AI.SelectNextCard(rebornTarget);
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        if (GetLevel4CountOnField() == 1 && sendNotNessary)
        {
            List<ClientCard> nextCostList = GetCostFromHandAndField(Card, true);
            if (nextCostList.Count() > 0)
            {
                AI.SelectCard(nextCostList);
                AI.SelectNextCard(rebornTarget);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }

        return false;
    }

    public bool ExRyzealSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Extra))
        {
            bool checkFlag = !CheckWhetherHaveFinalMonster() && GetLevel4CountOnField() == 1;
            if (checkFlag && ExRyzealDiscardExtra())
            {
                return true;
            }
            return false;
        }
        if (Duel.Turn == 1)
        {
            bool checkFlag = !activatedCardIdList.Contains(CardId.ExRyzeal) && DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIdIsNegated(CardId.ExRyzeal) && !Bot.HasInMonstersZone(_CardId.Number41BagooskatheTerriblyTiredTapir);
            checkFlag |= !Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz)) && GetLevel4CountOnField() == 1;
            if (checkFlag)
            {
                // discard ryzeal
                AI.SelectCard(CardId.RyzealDeadnader, CardId.RyzealDuodrive);
                return true;
            }
        }
        if (ExRyzealDiscardExtra())
        {
            return true;
        }

        return false;
    }

    public bool ExRyzealDiscardExtra()
    {
        List<int> discardIdCheckList = new List<int> { CardId.MereologicAggregator, CardId.TwinsOfTheEclipse, CardId.Number104Masquerade, CardId.StarliegePhotonBlastDragon,
            CardId.TornadoDragon, CardId.AbyssDweller, _CardId.EvilswarmExcitonKnight, CardId.FullArmoredUtopicRayLancer, CardId.Number60DugaresTheTimeless,
            CardId.RyzealDuodrive, CardId.RyzealDeadnader};

        // delay id
        List<int> discardIdList = new List<int>();
        foreach (int discardId in discardIdCheckList)
        {
            if (discardId == CardId.MereologicAggregator)
            {
                if (!Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeMonsterTarget())
                    && Enemy.SpellZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled() && !c.IsShouldNotBeMonsterTarget()))
                {
                    continue;
                }
            }
            if (discardId == CardId.TwinsOfTheEclipse)
            {
                if (Bot.Graveyard.Count(c => c.HasType(CardType.Xyz)) < 2 || !Bot.Graveyard.Any(c => c.HasType(CardType.Xyz) && c.IsCanRevive()))
                {
                    continue;
                }
            }
            if (discardId == CardId.Number104Masquerade)
            {
                if (Bot.HasInDeck(CardId.SeventhTachyon) || Bot.HasInHandOrInSpellZone(CardId.Number104Masquerade))
                {
                    continue;
                }
            }
            if (discardId == CardId.TornadoDragon)
            {
                if (Enemy.GetSpellCount() > 0)
                {
                    continue;
                }
            }
            discardIdList.Add(discardId);
        }
        discardIdList.AddRange(discardIdCheckList);

        foreach (int id in discardIdList)
        {
            if (Bot.HasInExtra(id))
            {
                AI.SelectCard(id);
                return true;
            }
        }

        return false;
    }

    public bool ExRyzealSpSummonLater()
    {
        // TODO
        return false;
    }

    public bool ExRyzealSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            if (GetLevel4CountOnField() == 1)
            {
                bool flag = !activatedCardIdList.Contains(CardId.ExRyzeal);
                flag &= !(Bot.HasInHand(CardId.ThodeRyzeal) && !activatedCardIdList.Contains(CardId.ThodeRyzeal));
                if (flag)
                {
                    summonCount -= 1;
                    return true;
                }
            }
        }
        return false;
    }

    public bool ExRyzealActivate()
    {
        if (CheckWhetherNegated(true))
        {
            // use mero to negate No.41?
            int count41 = Enemy.GetMonsters().Count(c => c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir) && c.IsFaceup()
                && !c.IsDisabled() && c.HasPosition(CardPosition.FaceUpDefence));
            bool canNegate41 = count41 == 1 && currentCanActivateEffect.Any(c => c != null && c.IsCode(CardId.MereologicAggregator));

            if (canNegate41)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            } else
            {
                return false;
            }
        }
        activatedCardIdList.Add(Card.Id);
        return true;
    }
}
