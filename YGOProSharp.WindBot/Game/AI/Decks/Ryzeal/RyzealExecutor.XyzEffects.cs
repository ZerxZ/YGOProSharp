namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    // TODO extra effect
    public bool MereologicAggregatorActivateFirst()
    {
        List<Func<ClientCard, bool>> multiNegateFuncList = new List<Func<ClientCard, bool>> {
            {c => c.IsCode(44665365, 48546368, 54178659) && c.IsMonster() },
            {c => c.IsCode(4280258) && c.Attack >= 800 },
            {c => c.IsCode(47297616) && c.Attack >= 500 && c.Defense >= 500 },
            {c => c.IsCode(19652159) && c.Attack >= 1000 && c.Defense >= 1000 },
            {c => c.IsCode(79600447) && Enemy.MonsterZone.Any(m => m != null && m.IsFaceup() && m.IsCode(23288411) && m.Attack >= 1000) }
        };
        List<ClientCard> searchCardList = new List<ClientCard>(Enemy.GetMonsters());
        searchCardList.AddRange(Enemy.GetSpells());
        foreach (ClientCard card in searchCardList)
        {
            if (card == null || card.IsFacedown() || card.IsDisabled()) continue;
            foreach (Func<ClientCard, bool> func in multiNegateFuncList)
            {
                if (func(card))
                {
                    AI.SelectCard(card);
                    currentNegateCardList.Add(card);
                    activatedCardIdList.Add(Card.Id + 2);
                    return true;
                }
            }
        }
        return false;
    }

    public bool MereologicAggregatorActivateLater()
    {
        if (CheckWhetherNegated(true)) return false;

        ClientCard lastChainCard = Util.GetLastChainCard();

        // for Chain1 ExRyzeal Chain2 Mereo to negate No41
        if (lastChainCard != null && lastChainCard.Controller == 0 && lastChainCard.IsCode(CardId.ExRyzeal))
        {
            ClientCard no41 = Enemy.GetMonsters().FirstOrDefault(c =>
                c.IsFaceup() && !c.IsDisabled() && c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir) && c.HasPosition(CardPosition.FaceUpDefence) && !currentNegateCardList.Contains(c));
            if (no41 != null)
            {
                currentNegateCardList.Add(no41);
                AI.SelectCard(no41);
                activatedCardIdList.Add(Card.Id + 2);
                return true;
            }
        }

        List<ClientCard> targetList = GetNormalEnemyTargetList(true, false, CardType.Monster, true).Where(c => c.IsFaceup() && !c.IsDisabled()).ToList();
        if (targetList.Count() > 0)
        {
            currentNegateCardList.Add(targetList[0]);
            AI.SelectCard(targetList);
            activatedCardIdList.Add(Card.Id + 2);
            return true;
        }

        // protect chain
        if (lastChainCard != null && lastChainCard.Controller == 0 && lastChainCard.IsCode(CardId.ExRyzeal))
        {
            foreach (ClientCard card in Bot.GetMonsters())
            {
                if (card.IsFacedown() || Duel.CurrentChain.Contains(card) || card.IsDisabled() || !card.HasType(CardType.Effect)) continue;
                bool flag = card.IsCode(CardId.IceRyzeal, CardId.ThodeRyzeal);
                flag |= card.IsCode(CardId.NodeRyzeal) && activatedCardIdList.Contains(CardId.NodeRyzeal);
                flag |= card.HasType(CardType.Xyz) && !card.HasXyzMaterial() && !card.IsCode(CardId.RyzealDeadnader, CardId.RyzealDuodrive, CardId.FullArmoredUtopicRayLancer);
                if (flag)
                {
                    AI.SelectCard(card);
                    activatedCardIdList.Add(Card.Id + 2);
                    return true;
                }
            }
        }

        return false;
    }

    public bool RyzealDeadnaderActivate()
    {
        if (ActivateDescription == 96)
        {
            Logger.DebugWriteLine("** deadnader replace destroy");
            if (deadnaderDestroySelf != Card)
            {
                activatedCardIdList.Add(CardId.RyzealDeadnader + 2);
                return true;
            }
            return false;
        }
        if (CheckWhetherNegated(true)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.RyzealDeadnader, 1))
        {
            // destroy self
            bool shouldDestroySelf = false;
            bool willBeNegated = false;
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard != null && lastChainCard.Controller == 1 && lastChainCard.IsCode(targetNegateIdList))
            {
                shouldDestroySelf = true;
                willBeNegated = true;
            }
            shouldDestroySelf |= Duel.CurrentChain.Any(c => c != null && c.Controller == 1 && !c.IsDisabled() && !DefaultCheckWhetherCardIdIsNegated(c.Id)
                && c.IsCode(_CardId.EvenlyMatched, 35480699));
            shouldDestroySelf |= Card.Overlays.Count() == 1 && !activatedCardIdList.Contains(CardId.RyzealDeadnader)
                && GetProblematicEnemyCardList(true, false, CardType.Monster).Count() == 0;

            if (shouldDestroySelf)
            {
                bool canRebornSelf = Bot.SpellZone.Count(c => c != null && c.IsFacedown() && c.IsCode(CardId.RyzealPlugIn) && !Duel.ChainTargets.Contains(c)) > 0;
                bool canActivateTwin = !activatedCardIdList.Contains(CardId.TwinsOfTheEclipse + 1) && !DefaultCheckWhetherCardIdIsNegated(CardId.TwinsOfTheEclipse)
                    && !DefaultCheckWhetherBotWillBeBanished(Card);
                canRebornSelf |= canActivateTwin && Card.Overlays.Contains(CardId.TwinsOfTheEclipse);
                if (Duel.CurrentChain.Any(c => c != null && c.Controller == 1 && !c.IsDisabled() && !DefaultCheckWhetherCardIdIsNegated(c.Id)
                    && c.IsCode(_CardId.EvenlyMatched)))
                {
                    canRebornSelf |= Bot.MonsterZone.Any(c => c != null && c.HasType(CardType.Xyz) && c.Overlays.Contains(CardId.TwinsOfTheEclipse));
                }

                if (canRebornSelf)
                {
                    deadnaderDestroySelf = Card;
                    return true;
                }
            }

            // destroy
            if (CanDestroyList(willBeNegated).Count() > 0)
            {
                return true;
            }
        }
        else
        {
            // attach
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;

    }

    public bool RyzealDuodriveActivate()
    {
        if (CheckWhetherNegated(true)) return false;

        if (ActivateDescription == Util.GetStringId(CardId.RyzealDuodrive, 1))
        {
            int overlayCount = 0;
            foreach (ClientCard card in Bot.MonsterZone)
            {
                if (card == null || card.Overlays.Count() == 0) continue;
                if (card.IsCode(CardId.Number60DugaresTheTimeless) && !card.IsDisabled() && !activatedCardIdList.Contains(CardId.Number60DugaresTheTimeless))
                {
                    continue;
                }
                overlayCount += card.Overlays.Count();
            }
            if (overlayCount >= 2)
            {
                // deattach and search
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        } else
        {
            // attach
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        return false;
    }

    public bool TwinsOfTheEclipseActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            // double attack
            // dump remove material
            if (CheckWhetherNegated(true)) return Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn);
            activatedCardIdList.Add(Card.Id);
            return true;

        } else if (Card.Location == CardLocation.Grave)
        {
            // spsummon
            if (CheckWhetherNegated(true)) return false;

            activatedCardIdList.Add(Card.Id + 1);
            ClientCard rebornTarget = TwinsOfTheEclipseRebornTarget(null);
            if (rebornTarget != null)
            {
                ClientCard mereo = Bot.Graveyard.FirstOrDefault(c => c.IsCode(CardId.MereologicAggregator));
                if (mereo != null)
                {
                    AI.SelectCard(new List<ClientCard> { rebornTarget, mereo });
                    return true;
                }
                ClientCard nonLightDark = Bot.Graveyard.FirstOrDefault(c => c.HasType(CardType.Xyz) && !c.HasAttribute((CardAttribute)attrbuteLightDark));
                if (nonLightDark != null)
                {
                    AI.SelectCard(new List<ClientCard> { rebornTarget, nonLightDark });
                    return true;
                }
                ClientCard xyzMonster = Bot.Graveyard.FirstOrDefault(c => c.HasType(CardType.Xyz));
                if (xyzMonster != null)
                {
                    AI.SelectCard(new List<ClientCard> { rebornTarget, xyzMonster });
                    return true;
                }
            }

            // although cannot find target, still should activate.
            Logger.DebugWriteLine("** Twins of The Eclipse: although cannot find target, still should activate.");
            return true;
        }

        return false;
    }

    public ClientCard TwinsOfTheEclipseRebornTarget(List<ClientCard> targetList)
    {
        if (targetList == null)
        {
            targetList = Bot.Graveyard.Where(c => c.HasType(CardType.Xyz) && c.IsCanRevive()).ToList();
        }
        ClientCard duoDriver = targetList.FirstOrDefault(c => c.IsCode(CardId.RyzealDuodrive));
        ClientCard deadnader = targetList.FirstOrDefault(c => c.IsCode(CardId.RyzealDeadnader));
        ClientCard no41 = targetList.FirstOrDefault(c => c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir));
        ClientCard abyssDweller = targetList.FirstOrDefault(c => c.IsCode(CardId.AbyssDweller));

        if (no41 != null && !DefaultCheckWhetherCardIdIsNegated(_CardId.Number41BagooskatheTerriblyTiredTapir)
            && !(deadnader != null && !activatedCardIdList.Contains(CardId.RyzealDeadnader))
            && !(Duel.Turn == 1 && duoDriver != null))
        {
            return no41;
        }

        if (abyssDweller != null && !DefaultCheckWhetherCardIdIsNegated(CardId.AbyssDweller) && !botSolvedCardIdList.Contains(CardId.AbyssDweller)
            && AbyssDwellerSummonCheck())
        {
            return abyssDweller;
        }

        if (deadnader != null)
        {
            return deadnader;
        }
        if (duoDriver != null && (!activatedCardIdList.Contains(CardId.RyzealDuodrive + 1) || Bot.HasInHandOrInSpellZone(CardId.RyzealCross)))
        {
            return duoDriver;
        }

        // random spsummon
        if (targetList.Count() > 0)
        {
            return Util.ShuffleList(targetList)[0];
        }
        return null;
    }
}
