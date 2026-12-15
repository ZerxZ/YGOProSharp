namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool WelcomeLabrynthActivate()
    {
        return WelcomeLabrynthActivateCheck(false);
    }

    public bool WelcomeLabrynthActivateCopy()
    {
        return WelcomeLabrynthActivateCheck(true);
    }

    public bool WelcomeLabrynthSetCheck()
    {
        return !CheckShouldNoMoreSpSummon(CardLocation.Deck) && WelcomeLabrynthActivateCheck(true, true);
    }

    public bool WelcomeLabrynthActivateCheck(bool onlyCheck = false, bool noSelect = false)
    {
        if (Card.Location == CardLocation.SpellZone || onlyCheck)
        {
            if (GetEmptyMainMonsterZoneCount() == 0) return false;
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck)) return false;
            bool activateTimingFlag = Duel.Phase > DuelPhase.Main2 || (Card.IsCode(CardId.AriasTheLabrynthButler) && (CurrentTiming & hintTimingMainEnd) > 0);

            bool becomeTarget = Card.Location == CardLocation.SpellZone && DefaultOnBecomeTarget();
            if ((Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2 || Duel.Player == 1 && activateTimingFlag)
                && Bot.HasInDeck(CardId.ArianeTheLabrynthServant) && Bot.HasInHandOrInSpellZone(CardId.TransactionRollback)
                && !chainSummoningIdList.Contains(CardId.ArianeTheLabrynthServant))
            {
                if (!noSelect)
                {
                    chainSummoningIdList.Add(CardId.ArianeTheLabrynthServant);
                    activatedCardIdList.Add(Card.Id);
                }
                return true;
            }
            bool ariannaCheck = !Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth)
                || !(Bot.HasInMonstersZone(CardId.LovelyLabrynthOfTheSilverCastle, true, false, true) || CheckBigWelcomeCanSpSummon(CardId.LovelyLabrynthOfTheSilverCastle));
            ariannaCheck |= Duel.Player == 1 && activateTimingFlag;
            ariannaCheck |= Duel.Player == 0;
            if (ariannaCheck)
            {
                if (Bot.HasInDeck(CardId.AriannaTheLabrynthServant) && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                    && !CheckWhetherNegated(true, true, CardType.Monster) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
                    && DefaultCheckWhetherBotCanSearch())
                {
                    if (!noSelect)
                    {
                        chainSummoningIdList.Add(CardId.AriannaTheLabrynthServant);
                        activatedCardIdList.Add(Card.Id);
                    }
                    return true;
                }
            }
            if (Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth))
            {
                if (Bot.HasInHand(CardId.LovelyLabrynthOfTheSilverCastle) && Bot.HasInDeck(CardId.AriasTheLabrynthButler)
                     && !chainSummoningIdList.Contains(CardId.AriasTheLabrynthButler) && !Bot.HasInMonstersZone(CardId.AriasTheLabrynthButler, true, false, true))
                {
                    if (!noSelect)
                    {
                        chainSummoningIdList.Add(CardId.AriasTheLabrynthButler);
                        activatedCardIdList.Add(Card.Id);
                    }
                    return true;
                }
            }

            bool activateFlag = becomeTarget;
            activateFlag |= Bot.UnderAttack && Bot.GetMonsterCount() == 0;
            activateFlag |= ShouldSetBigWelcome(false);
            if (activateFlag)
            {
                if (!noSelect)
                {
                    if (Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)
                        && Bot.HasInDeck(CardId.LovelyLabrynthOfTheSilverCastle) && !chainSummoningIdList.Contains(CardId.LovelyLabrynthOfTheSilverCastle))
                    {
                        chainSummoningIdList.Add(CardId.LovelyLabrynthOfTheSilverCastle);
                    }
                    else if (!activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && Bot.HasInDeck(CardId.AriannaTheLabrynthServant)
                        && !CheckWhetherNegated(true, true, CardType.Monster) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
                        && DefaultCheckWhetherBotCanSearch())
                    {
                        chainSummoningIdList.Add(CardId.AriannaTheLabrynthServant);
                    }
                    else if (Bot.HasInGraveyard(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)
                        && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasRace(CardRace.Fiend) && card.Level >= 8)
                        && Bot.HasInDeck(CardId.LadyLabrynthOfTheSilverCastle) && !chainSummoningIdList.Contains(CardId.LadyLabrynthOfTheSilverCastle))
                    {
                        chainSummoningIdList.Add(CardId.LadyLabrynthOfTheSilverCastle);
                    }
                    else {
                        int selectId = 0;
                        List<int> checkIdList = new List<int>{CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock};
                        foreach (int checkId in checkIdList)
                        {
                            if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(checkId) && Bot.HasInDeck(checkId)
                                 && !chainSummoningIdList.Contains(checkId))
                            {
                                selectId = checkId;
                                break;
                            }
                        }
                        List<int> fullCheckIdList = new List<int>{
                            CardId.LadyLabrynthOfTheSilverCastle, CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock,
                            CardId.AriasTheLabrynthButler, CardId.ArianeTheLabrynthServant, CardId.AriannaTheLabrynthServant
                        };
                        if (selectId == 0)
                        {
                            foreach (int checkId in fullCheckIdList)
                            {
                                if (Bot.HasInDeck(checkId) && !chainSummoningIdList.Contains(checkId))
                                {
                                    selectId = checkId;
                                    break;
                                }
                            }
                        }
                        if (selectId > 0) {
                            chainSummoningIdList.Add(selectId);
                        }
                    }
                    ResetCooclockEffect(onlyCheck);

                    activatedCardIdList.Add(Card.Id);
                }
                return true;
            }

        }

        return false;
    }
}
