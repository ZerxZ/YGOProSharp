namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private IList<ClientCard> SelectAriannaSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> furnitureCheckIdList = new List<int> { CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock, CardId.LabrynthChandraglier };
        ClientCard bigWelcome = GetWelcomeOrBigWelcomeTarget(cards, CardId.BigWelcomeLabrynth);
        ClientCard welcome = GetWelcomeOrBigWelcomeTarget(cards, CardId.WelcomeLabrynth);
        ClientCard arianna = GetWelcomeOrBigWelcomeTarget(cards, CardId.AriannaTheLabrynthServant);

        // search big welcome to activate this turn
        if (Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2)
        {
            if (!summoned && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !CheckWhetherNegated(true, true, CardType.Monster)
                && CheckCalledbytheGrave(CardId.AriannaTheLabrynthServant) == 0 && arianna != null && !Bot.HasInHand(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch())
            {
                return Util.CheckSelectCount(new List<ClientCard> { arianna }, cards, min, max);
            }
            if (!CheckShouldNoMoreSpSummon(CardLocation.Deck))
            {
                if (bigWelcome != null && !activatedCardIdList.Contains(CardId.AriasTheLabrynthButler)
                    && Bot.HasInHandOrHasInMonstersZone(CardId.AriasTheLabrynthButler))
                {
                    return Util.CheckSelectCount(new List<ClientCard> { bigWelcome }, cards, min, max);
                }

                bool canActivateSetTrap = (cooclockAffected || Bot.HasInHand(CardId.LabrynthCooclock))
                    && Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth));
                if (canActivateSetTrap && !Bot.HasInHandOrInSpellZone(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth))
                {
                    return Util.CheckSelectCount(new List<ClientCard> { AriannaSearchWelcomeTrap(cards, CardId.BigWelcomeLabrynth) }, cards, min, max);
                }
            }
        }

        // search cooclock/bulter to activate trap
        ClientCard arias = null;
        ClientCard cooclock = null;
        if (!activatedCardIdList.Contains(CardId.AriasTheLabrynthButler) && Bot.HasInDeck(CardId.AriasTheLabrynthButler)
            && !Bot.HasInHand(CardId.AriasTheLabrynthButler))
        {
            arias = GetWelcomeOrBigWelcomeTarget(cards, CardId.AriasTheLabrynthButler);
        }
        if (!activatedCardIdList.Contains(CardId.LabrynthCooclock) && Bot.HasInDeck(CardId.LabrynthCooclock)
            && !Bot.HasInHand(CardId.LabrynthCooclock))
        {
            cooclock = GetWelcomeOrBigWelcomeTarget(cards, CardId.LabrynthCooclock);
        }
        if (arias != null || cooclock != null)
        {
            SortedDictionary<int, Func<bool>> trapCheckDict = new SortedDictionary<int, Func<bool>> {
                {CardId.BigWelcomeLabrynth, BigWelcomeLabrynthSetCheck},
                {_CardId.DimensionalBarrier, DimensionalBarrierActivate},
                {CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonSetCheck},
                {CardId.WelcomeLabrynth, WelcomeLabrynthSetCheck}
            };
            foreach (KeyValuePair<int, Func<bool>> checkPair in trapCheckDict)
            {
                if (Bot.GetSpells().Any(card => card.IsFacedown() && !setTrapThisTurn.Contains(card) && card.IsCode(checkPair.Key))) continue;
                if (!activatedCardIdList.Contains(checkPair.Key))
                {
                    if (Bot.GetSpells().Any(card => card.IsFacedown() && setTrapThisTurn.Contains(card) && card.IsCode(checkPair.Key))
                        && cooclock != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { cooclock }, cards, min, max);
                    }
                    else if (Bot.HasInHand(checkPair.Key))
                    {
                        if (checkPair.Value())
                        {
                            if (arias != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { arias }, cards, min, max);
                            }
                            if (Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2 && cooclock != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { cooclock }, cards, min, max);
                            }
                        }
                    }
                }
            }
        }

        bool lackUnimportantCost = !Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth));
        if (lackUnimportantCost)
        {
            List<ClientCard> handCost = Bot.Hand.Where(card => card != Card).ToList();
            lackUnimportantCost &= handCost.Count() <= 2 && !handCost.Any(card => !card.IsCode(_CardId.MaxxC, _CardId.AshBlossom, CardId.LabrynthCooclock));
        }
        if (!lackUnimportantCost && cooclock != null && bigWelcome != null)
        {
            foreach (int furnitureId in furnitureCheckIdList)
            {
                if (furnitureId == CardId.LabrynthCooclock) continue;
                if (CheckCalledbytheGrave(furnitureId) == 0 && !activatedCardIdList.Contains(furnitureId) && Bot.HasInHand(furnitureId))
                {
                    return Util.CheckSelectCount(new List<ClientCard> { cooclock }, cards, min, max);
                }
            }
        }

        if (Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2)
        {
            // search not exist furniture
            if (!lackUnimportantCost)
            {
                foreach (int checkId in furnitureCheckIdList)
                {
                    ClientCard furniture = GetWelcomeOrBigWelcomeTarget(cards, checkId);
                    if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId) && furniture != null)
                    {
                        if (checkId == CardId.LabrynthCooclock)
                        {
                            if (Enemy.GetMonsterCount() > 0 && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.LabrynthChandraglier)) continue;
                        }
                        return Util.CheckSelectCount(new List<ClientCard> { furniture }, cards, min, max);
                    }
                }
            }

            // search big welcome
            if (bigWelcome != null)
            {
                bool needSpSummonLovely = !Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true)
                    && !Bot.HasInHandOrInSpellZone(CardId.BigWelcomeLabrynth) && cards.Any(c => c.IsCode(CardId.LovelyLabrynthOfTheSilverCastle));
                needSpSummonLovely |= Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) && !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth);
                if (needSpSummonLovely)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { AriannaSearchWelcomeTrap(cards, CardId.BigWelcomeLabrynth) }, cards, min, max);
                }
            }
            // search welcome
            if (welcome != null && Bot.HasInHandOrInSpellZone(CardId.BigWelcomeLabrynth) && !Bot.HasInHandOrInSpellZone(CardId.WelcomeLabrynth))
            {
                return Util.CheckSelectCount(new List<ClientCard> { AriannaSearchWelcomeTrap(cards, CardId.WelcomeLabrynth) }, cards, min, max);
            }
        }

        // search big welcome/arias
        if (Duel.Player == 1 && (Duel.Phase <= DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
            && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.AriasTheLabrynthButler)
            && !Bot.HasInSpellZone(CardId.BigWelcomeLabrynth))
        {
            if (Bot.HasInHand(CardId.BigWelcomeLabrynth) && !Bot.HasInHandOrHasInMonstersZone(CardId.AriasTheLabrynthButler) && arias != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { arias }, cards, min, max);
            }
            if (Bot.HasInHand(CardId.AriasTheLabrynthButler) && !Bot.HasInHandOrHasInMonstersZone(CardId.BigWelcomeLabrynth) && bigWelcome != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { bigWelcome }, cards, min, max);
            }
        }
        return SelectRemainingSearch(prompt, arianna, furnitureCheckIdList, lackUnimportantCost);
    }

    private IList<ClientCard> SelectRemainingSearch(CardSelectionPrompt prompt, ClientCard arianna,
        List<int> furnitureCheckIdList, bool lackUnimportantCost)
    {
        var (cards, min, max, _, _) = prompt;
        // search lady
        ClientCard lady = GetWelcomeOrBigWelcomeTarget(cards, CardId.LadyLabrynthOfTheSilverCastle);
        bool haveTrap = Duel.Player == 0 && Bot.Hand.Any(card => card.Type == (int)CardType.Trap) && Duel.Phase <= DuelPhase.Main2;
        haveTrap |= Bot.GetSpells().Any(card => card.IsFacedown() && card.Type == (int)CardType.Trap);
        if (!Bot.HasInHandOrHasInMonstersZone(CardId.LadyLabrynthOfTheSilverCastle) && !activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle)
            && haveTrap && lady != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { lady }, cards, min, max);
        }

        if (!activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !CheckWhetherNegated(true, true, CardType.Monster)
            && CheckCalledbytheGrave(CardId.AriannaTheLabrynthServant) == 0 && arianna != null && !Bot.HasInHand(CardId.AriannaTheLabrynthServant)
            && DefaultCheckWhetherBotCanSearch())
        {
            return Util.CheckSelectCount(new List<ClientCard> { arianna }, cards, min, max);
        }

        // search not exist furniture
        if (!lackUnimportantCost)
        {
            foreach (int checkId in furnitureCheckIdList)
            {
                ClientCard furniture = GetWelcomeOrBigWelcomeTarget(cards, checkId);
                if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId) && furniture != null)
                {
                    if (checkId == CardId.LabrynthCooclock)
                    {
                        if (Enemy.GetMonsterCount() > 0 && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.LabrynthChandraglier)) continue;
                    }
                    return Util.CheckSelectCount(new List<ClientCard> { furniture }, cards, min, max);
                }
            }
        }

        // search not exist card
        List<int> uniqueCheckIdList = new List<int>{
            CardId.BigWelcomeLabrynth, CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock, CardId.LabrynthChandraglier,
            CardId.LadyLabrynthOfTheSilverCastle, CardId.AriasTheLabrynthButler, CardId.ArianeTheLabrynthServant, CardId.WelcomeLabrynth};
        foreach (int checkId in uniqueCheckIdList)
        {
            ClientCard targetCard = GetWelcomeOrBigWelcomeTarget(cards, checkId);
            if (!Bot.HasInMonstersZone(checkId) && !Bot.HasInHandOrInSpellZone(checkId) && targetCard != null)
            {
                if (checkId == CardId.BigWelcomeLabrynth || checkId == CardId.WelcomeLabrynth)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { AriannaSearchWelcomeTrap(cards, checkId) }, cards, min, max);
                }
                else
                {
                    return Util.CheckSelectCount(new List<ClientCard> { targetCard }, cards, min, max);
                }
            }
        }

        foreach (int checkId in uniqueCheckIdList)
        {
            ClientCard targetCard = GetWelcomeOrBigWelcomeTarget(cards, checkId);
            if (Bot.HasInDeck(checkId))
            {
                if (checkId == CardId.BigWelcomeLabrynth || checkId == CardId.WelcomeLabrynth)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { AriannaSearchWelcomeTrap(cards, checkId) }, cards, min, max);
                }
                else
                {
                    return Util.CheckSelectCount(new List<ClientCard> { targetCard }, cards, min, max);
                }
            }
        }
        return null;
    }

    public ClientCard GetWelcomeOrBigWelcomeTarget(IList<ClientCard> cards, int cardId)
    {
        ClientCard graveTarget = cards.FirstOrDefault(card => card.IsCode(cardId) && card.Location == CardLocation.Grave);
        ClientCard deckTarget = cards.FirstOrDefault(card => card.IsCode(cardId) && card.Location == CardLocation.Deck);
        ClientCard handTarget = cards.FirstOrDefault(card => card.IsCode(cardId) && card.Location == CardLocation.Hand);

        List<ClientCard> ordered = new List<ClientCard>();
        if (graveTarget != null) ordered.Add(graveTarget);
        if (deckTarget != null) ordered.Add(deckTarget);
        if (handTarget != null) ordered.Add(handTarget);
        if (ordered.Count == 0) return null;

        // 尽量从不会喂抽的区域特召；Maxx C 或所有来源都会抽卡时走原优先级
        if (DefaultCheckWhetherEnemyCanDraw())
        {
            List<ClientCard> safeTargets = new List<ClientCard>();
            foreach (ClientCard target in ordered)
            {
                CardLocation loc = target.Location;
                bool wouldDraw = enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
                if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) wouldDraw = true;
                if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck)) != 0) wouldDraw = true;
                if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave)) != 0) wouldDraw = true;
                if (!wouldDraw) safeTargets.Add(target);
            }
            if (safeTargets.Count > 0) return safeTargets[0];
        }

        return ordered[0];
    }

    public ClientCard AriannaSearchWelcomeTrap(IList<ClientCard> cards, int welcomeId)
    {
        bool haveCostToSolve = Bot.HasInHand(new List<int> { CardId.LovelyLabrynthOfTheSilverCastle, CardId.TransactionRollback, CardId.AriasTheLabrynthButler });
        if (haveCostToSolve)
        {
            List<int> checkIdList = new List<int> { CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier };
            foreach (int checkId in checkIdList)
            {
                ClientCard targetCard = GetWelcomeOrBigWelcomeTarget(cards, checkId);
                if (targetCard != null && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId) && CheckCalledbytheGrave(checkId) == 0 && !activatedCardIdList.Contains(checkId))
                {
                    return targetCard;
                }
            }
            foreach (int checkId in checkIdList)
            {
                ClientCard targetCard = GetWelcomeOrBigWelcomeTarget(cards, checkId);
                if (targetCard != null && CheckCalledbytheGrave(checkId) == 0 && !activatedCardIdList.Contains(checkId))
                {
                    return targetCard;
                }
            }
        }

        return GetWelcomeOrBigWelcomeTarget(cards, welcomeId);
    }
}
