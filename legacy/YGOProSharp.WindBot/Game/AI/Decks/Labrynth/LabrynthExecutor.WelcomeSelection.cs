namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private IList<ClientCard> SelectWelcomeSummon(CardSelectionPrompt prompt)
    {
        var (cards, _, _, _, _) = prompt;
        Logger.DebugWriteLine("rewrite welcome's select.");
        List<ClientCard> selection = new List<ClientCard>();

        ClientCard ariane = GetWelcomeOrBigWelcomeTarget(cards, CardId.ArianeTheLabrynthServant);
        if (ariane != null && !summonInChainList.Any(card => card.IsCode(CardId.ArianeTheLabrynthServant)))
        {
            if ((Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2 || Duel.Player == 1 && Duel.Phase >= DuelPhase.Main2)
            && Bot.HasInHandOrInSpellZone(CardId.TransactionRollback))
            {
                selection.Add(ariane);
            }
        }

        ClientCard arianna = GetWelcomeOrBigWelcomeTarget(cards, CardId.AriannaTheLabrynthServant);
        if (arianna != null && !summonInChainList.Any(card => card.IsCode(CardId.AriannaTheLabrynthServant)))
        {
            bool canActivateCheck = !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !CheckWhetherNegated(true, true, CardType.Monster)
                && DefaultCheckWhetherBotCanSearch();
            if (canActivateCheck)
            {
                bool checkFlag = !(!activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) &&
                    (Bot.HasInGraveyard(CardId.BigWelcomeLabrynth) || Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth))));
                checkFlag |= !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)
                    && (CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle) || Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true))
                    && Bot.GetSpells().Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth)
                        && (!setTrapThisTurn.Contains(card) || cooclockAffected));
                checkFlag |= !(Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true)
                    || CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle));
                if (checkFlag)
                {
                    selection.Add(arianna);
                }
            }
        }

        ClientCard arias = GetWelcomeOrBigWelcomeTarget(cards, CardId.AriasTheLabrynthButler);
        if (arias != null && !summonInChainList.Any(card => card.IsCode(CardId.AriasTheLabrynthButler)) && !Bot.HasInHandOrHasInMonstersZone(CardId.AriasTheLabrynthButler))
        {
            bool canActivateCheck = !activatedCardIdList.Contains(CardId.AriasTheLabrynthButler) && !CheckWhetherNegated(true, true, CardType.Monster);
            if (canActivateCheck && Bot.HasInHand(CardId.LovelyLabrynthOfTheSilverCastle))
            {
                selection.Add(arias);
            }
        }

        ClientCard lovely = GetWelcomeOrBigWelcomeTarget(cards, CardId.LovelyLabrynthOfTheSilverCastle);
        if (lovely != null && !summonInChainList.Any(card => card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)))
        {
            if (Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth))
            {
                selection.Add(lovely);
            }
        }

        ClientCard lady = GetWelcomeOrBigWelcomeTarget(cards, CardId.LadyLabrynthOfTheSilverCastle);
        if (lady != null)
        {
            if (Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)
            && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasRace(CardRace.Fiend) && card.Level >= 8 && !card.HasType(CardType.Xyz | CardType.Link)))
            {
                selection.Add(lady);
            }
        }

        bool attackFlag = CheckCanDirectAttack();
        bool defenseFlag = Bot.UnderAttack && Bot.GetMonsterCount() == 0;
        if (attackFlag || defenseFlag)
        {
            ClientCard bestPowerMonster = null;
            int bestPower = -1;
            foreach (ClientCard target in cards)
            {
                YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(target.Id);
                if (cardData != null)
                {
                    int power = attackFlag ? cardData.Attack : Math.Max(cardData.Attack, cardData.Defense);
                    if (bestPowerMonster == null || power > bestPower)
                    {
                        bestPowerMonster = target;
                        bestPower = power;
                    }
                }
            }
            if (defenseFlag || GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack() + bestPower >= Enemy.LifePoints)
            {
                ClientCard realTarget = GetWelcomeOrBigWelcomeTarget(cards, bestPowerMonster.Id);
                if (realTarget != null) selection.Add(realTarget);
            }
        }

        List<int> checkIdList = new List<int>{CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock, CardId.AriasTheLabrynthButler};
        foreach (int checkId in checkIdList)
        {
            if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId))
            {
                ClientCard target = GetWelcomeOrBigWelcomeTarget(cards, checkId);
                if (target != null) selection.Add(target);
            }
        }

        List<int> fullCheckIdList = new List<int>{
            CardId.LadyLabrynthOfTheSilverCastle, CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock,
            CardId.AriasTheLabrynthButler, CardId.ArianeTheLabrynthServant, CardId.AriannaTheLabrynthServant
        };
        foreach (int checkId in fullCheckIdList)
        {
            ClientCard target = GetWelcomeOrBigWelcomeTarget(cards, checkId);
            if (target != null && !selection.Contains(target)) selection.Add(target);
        }
        return null;
    }

    private IList<ClientCard> SelectBigWelcomeSummon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        bool activateTimingFlag = Duel.Phase > DuelPhase.Main2 || (Card?.IsCode(CardId.AriasTheLabrynthButler) == true && (CurrentTiming & hintTimingMainEnd) > 0);

        bool needDestroyFlag = GetProblematicEnemyCardList(false).Count() > 0;
        needDestroyFlag |= activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && activateTimingFlag;
        needDestroyFlag |= Bot.UnderAttack && (Bot.BattlingMonster?.GetDefensePower() ?? 0) <= (Enemy.BattlingMonster?.GetDefensePower() ?? 0) && Duel.LastChainPlayer != 0;
        needDestroyFlag |= Duel.Turn == 1 && Duel.Player == 0 && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1);
        needDestroyFlag |= Duel.Turn == 1 && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 0 && Enemy.Hand.Count > 0
            && (CurrentTiming & hintTimingMainEnd) > 0;

        if (needDestroyFlag && cards.Any(c => c.IsCode(CardId.LovelyLabrynthOfTheSilverCastle))
            && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1))
        {
            return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, CardId.LovelyLabrynthOfTheSilverCastle) }, cards, min, max);
        }
        if (cards.Any(c => c.IsCode(CardId.AriannaTheLabrynthServant))
            && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !Bot.HasInMonstersZone(CardId.AriannaTheLabrynthServant)
            && DefaultCheckWhetherBotCanSearch())
        {
            return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, CardId.AriannaTheLabrynthServant) }, cards, min, max);
        }
        if (cards.Any(c => c.IsCode(CardId.LovelyLabrynthOfTheSilverCastle))
            && !activatedCardIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle + 1))
        {
            return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, CardId.LovelyLabrynthOfTheSilverCastle) }, cards, min, max);
        }
        if (cards.Any(c => c.IsCode(CardId.AriannaTheLabrynthServant))
            && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
            && DefaultCheckWhetherBotCanSearch())
        {
            return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, CardId.AriannaTheLabrynthServant) }, cards, min, max);
        }
        if (cards.Any(c => c.IsCode(CardId.LadyLabrynthOfTheSilverCastle))
            && Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2 && Duel.Player == 0 && Enemy.GetMonsterCount() == 0)
        {
            return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, CardId.LadyLabrynthOfTheSilverCastle) }, cards, min, max);
        }
        List<int> furnitureCheckIdList = new List<int> { CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock, CardId.LabrynthChandraglier, CardId.AriasTheLabrynthButler };
        foreach (int furniture in furnitureCheckIdList)
        {
            if (cards.Any(c => c.IsCode(furniture)) && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(furniture))
            {
                return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, furniture) }, cards, min, max);
            }
        }
        List<int> checkIdList = new List<int>{CardId.ArianeTheLabrynthServant, CardId.LadyLabrynthOfTheSilverCastle, CardId.AriannaTheLabrynthServant,
            CardId.LabrynthStovieTorbie, CardId.LabrynthCooclock, CardId.LabrynthChandraglier, CardId.AriasTheLabrynthButler};
        foreach (int checkId in checkIdList)
        {
            if (cards.Any(c => c.IsCode(checkId)))
            {
                return Util.CheckSelectCount(new List<ClientCard> { GetWelcomeOrBigWelcomeTarget(cards, checkId) }, cards, min, max);
            }
        }
        // should not get here
        Logger.DebugWriteLine("[warning] call BigWelcomeSpSummon with no select.");
        return null;
    }

    private IList<ClientCard> SelectBigWelcomeReturn(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (bigwelcomeEscaseTarget != null && cards.Contains(bigwelcomeEscaseTarget))
        {
            return Util.CheckSelectCount(new List<ClientCard> { bigwelcomeEscaseTarget }, cards, min, max);
        }

        ClientCard cooclock = cards.FirstOrDefault(c => c.IsCode(CardId.LabrynthCooclock));
        bool canSearchWelcome = Bot.HasInDeck(CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth)
                            && (Bot.HasInHandOrHasInMonstersZone(new List<int> { CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie })
                                || summonInChainList.Any(c => c.IsCode(CardId.AriannaTheLabrynthServant))
                                || (Duel.Player == 0 && !summoned && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && Bot.HasInHand(CardId.AriannaTheLabrynthServant)));
        if (cooclock != null)
        {
            if (setTrapThisTurn.Count() > 0
                || (Duel.Turn == 1 && (
                        (!activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle) && Bot.HasInHandOrHasInMonstersZone(CardId.LadyLabrynthOfTheSilverCastle))
                        || canSearchWelcome
                    )
                )
                || Duel.Turn == 0 && canSearchWelcome
            )
            return Util.CheckSelectCount(new List<ClientCard> { cooclock }, cards, min, max);
        }

        ClientCard defenseLady = cards.FirstOrDefault(c => c.IsDefense() && c.IsCode(CardId.LadyLabrynthOfTheSilverCastle));
        ClientCard attackLady = cards.FirstOrDefault(c => c.IsAttack() && c.IsCode(CardId.LadyLabrynthOfTheSilverCastle));
        if (Bot.GetMonsters().Any(card => (Duel.Player == 1 || card.IsDefense()) && card.IsCode(CardId.LadyLabrynthOfTheSilverCastle))
            && (!activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle) || activatedCardIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle + 1)))
        {
            if (defenseLady != null) return Util.CheckSelectCount(new List<ClientCard> { defenseLady }, cards, min, max);
            if (attackLady != null) return Util.CheckSelectCount(new List<ClientCard> { attackLady }, cards, min, max);
        }
        if (summonInChainList.Any(c => c.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)))
        {
            List<int> returnCheckIdList = new List<int>{
                    _CardId.MaxxC, CardId.AriannaTheLabrynthServant, _CardId.AshBlossom, CardId.LabrynthCooclock, CardId.LadyLabrynthOfTheSilverCastle,
                    CardId.LabrynthChandraglier, CardId.LabrynthStovieTorbie, CardId.AriasTheLabrynthButler, CardId.UnchainedSoulOfSharvara, CardId.ArianeTheLabrynthServant
                };
            foreach (int checkId in returnCheckIdList)
            {
                ClientCard returnTarget = cards.FirstOrDefault(c => c.IsCode(checkId));
                if (returnTarget != null) return Util.CheckSelectCount(new List<ClientCard> { returnTarget }, cards, min, max);
            }
            return Util.CheckSelectCount(cards.OrderBy(card => card.Attack).ToList(), cards, min, max);
        }
        if (cards.Count() == 1) return Util.CheckSelectCount(cards.OrderBy(card => card.Attack).ToList(), cards, min, max);
        ClientCard ariannaNotSummon = cards.FirstOrDefault(c => c.IsCode(CardId.AriannaTheLabrynthServant) && !summonInChainList.Contains(c));
        if (ariannaNotSummon != null) return Util.CheckSelectCount(new List<ClientCard> { ariannaNotSummon }, cards, min, max);
        else
        {
            // compare which have lower attack
            ClientCard fieldTarget = Bot.GetMonsters().Where(card => !card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle))
                .OrderBy(card => card.Attack).FirstOrDefault();
            if (fieldTarget != null) return Util.CheckSelectCount(new List<ClientCard> { fieldTarget }, cards, min, max);
        }
        return null;
    }
}
