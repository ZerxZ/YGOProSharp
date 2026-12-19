namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool PsychicEndPunisherActivate()
    {
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            return true;
        }
        if (Bot.LifePoints <= 1500 || CheckWhetherNegated())
        {
            return false;
        }
        List<ClientCard> selfBanishTarget = Bot.GetMonsters().Where(card => card != Card && (card.IsFacedown() || card.GetDefensePower() <= 1000)).ToList();
        if (selfBanishTarget.Count() == 0)
        {
            return false;
        }
        selfBanishTarget.Sort(CardContainer.CompareCardAttack);
        AI.SelectCard(selfBanishTarget);
        AI.SelectNextCard(GetNormalEnemyTargetList(true));
        return true;
    }

    public bool SwordsoulSupremeSovereign_ChengyingActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.SwordsoulSupremeSovereign_Chengying, 0) || ActivateDescription == -1)
        {
            activatedCardIdList.Add(Card.Id);
            List<ClientCard> banishTargetList = Duel.CurrentChain.Where(card => card.Controller == 1 && card.Location == CardLocation.Grave).ToList();
            banishTargetList.AddRange(CheckDangerousCardinEnemyGrave(false));
            if (banishTargetList.Count() > 0)
            {
                ClientCard graveTarget = banishTargetList[0];
                Logger.DebugWriteLine("Chengying banish grave: " + graveTarget?.Name);
            }
            List<ClientCard> fieldTargetList = GetNormalEnemyTargetList();
            if (fieldTargetList.Count() > 0)
            {
                ClientCard fieldTarget = fieldTargetList[0];
                Logger.DebugWriteLine("Chengying banish field: " + fieldTarget?.Name);
            }
            banishTargetList.AddRange(fieldTargetList);
            AI.SelectCard(banishTargetList);

        }
        else if (ActivateDescription == hintReplaceDestroy)
        {
            List<int> removeCardIdList = new List<int>{
                _CardId.CalledByTheGrave, CardId.CrossoutDesignator, _CardId.InfiniteImpermanence, _CardId.AshBlossom,
                _CardId.MaxxC, _CardId.EffectVeiler, CardId.MonkOfTheTenyi, CardId.ShamanOfTheTenyi, CardId.SwordsoulGrandmaster_Chixiao,
                CardId.SwordsoulOfTaia, CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulOfMoYe
            };
            AI.SelectCard(removeCardIdList);
        }
        else
        {
            Logger.DebugWriteLine("Chengying desc: " + ActivateDescription.ToString());
        }

        return true;
    }

    public bool BaronneDeFleurActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BaronneDeFleur, 1))
        {
            // negate
            if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
            if (Duel.LastChainPlayer == 1)
            {
                ClientCard lastChainCard = Util.GetLastChainCard();
                if (CheckAtAdvantage() && lastChainCard.IsCode(_CardId.MaxxC))
                {
                    return false;
                }
                if (Duel.LastChainTargets.Contains(Card) && lastChainCard.IsCode(_CardId.EffectVeiler, _CardId.InfiniteImpermanence, _CardId.BreakthroughSkill))
                {
                    return false;
                }
            }
            CheckDeactiveFlag();
            effectUsedBaronneDeFleurList.Add(Card);
            return true;
        }
        else if (Duel.Phase == DuelPhase.Standby)
        {
            // special summon after effect used
            if (effectUsedBaronneDeFleurList.Contains(Card) && !CheckWhetherNegated())
            {
                if (Duel.Player == 1)
                {
                    if (!Bot.HasInMonstersZone(CardId.SwordsoulGrandmaster_Chixiao) && Bot.HasInGraveyard(CardId.SwordsoulGrandmaster_Chixiao))
                    {
                        AI.SelectCard(CardId.SwordsoulGrandmaster_Chixiao);
                        return true;
                    }
                }
                else if (GetProblematicEnemyCardList(true, true).Count() > 0)
                {
                    return false;
                }
                else if (CheckAtAdvantage())
                {
                    if (Bot.ExtraDeck.Any(card => card.IsFacedown() && card.HasType(CardType.Synchro) && card.Level == 8))
                    {
                        if (Bot.HasInGraveyard(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck() && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0)
                        {
                            AI.SelectCard(CardId.SwordsoulOfMoYe);
                            return true;
                        }
                        if (CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0)
                        {
                            ClientCard taia = Bot.Graveyard.FirstOrDefault(card => card.IsCode(CardId.SwordsoulOfTaia));
                            if (taia != null && SwordsoulOfTaiaEffectCheck(taia))
                            {
                                AI.SelectCard(CardId.SwordsoulOfTaia);
                                return true;
                            }
                        }
                    }
                }
            }
        }
        else
        {
            // destroy
            List<ClientCard> targetList = GetNormalEnemyTargetList();
            if (targetList.Count() > 0)
            {
                AI.SelectCard(targetList);
                return true;
            }
        }

        return false;
    }

    public bool SwordsoulSinisterSovereign_QixingLongyuanActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.SwordsoulSinisterSovereign_QixingLongyuan, 0))
        {
            // draw
            return true;
        }
        else if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SwordsoulSinisterSovereign_QixingLongyuan, 1))
        {
            // remove monster
            return true;
        }
        else if (ActivateDescription == Util.GetStringId(CardId.SwordsoulSinisterSovereign_QixingLongyuan, 2))
        {
            // remove spell/trap
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard != null && lastChainCard.Controller == 1)
            {
                bool activateFlag = DefaultOnBecomeTarget();
                activateFlag |= Enemy.LifePoints <= 1200;
                activateFlag |= lastChainCard.HasType(CardType.Continuous | CardType.Equip | CardType.Field | CardType.Pendulum);
                if (activateFlag)
                {
                    return true;
                }
            }
        }
        else
        {
            Logger.DebugWriteLine("qixinglongyuan desc: " + ActivateDescription);
        }

        return false;
    }

    public bool AdamancipatorRisen_DragiteActivate()
    {
        // bounce
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.AdamancipatorRisen_Dragite, 0))
        {
            if (CheckWhetherNegated())
            {
                return false;
            }
            if (Bot.HasInDeck(CardId.NibiruThePrimalBeing) && (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0))
            {
                AI.SelectCard(GetNormalEnemyTargetList(false));
                return true;
            }
            return false;
        }

        // negate
        if (CheckWhetherNegated())
        {
            return false;
        }

        return true;
    }

    public bool DracoBerserkerOfTheTenyiActivate()
    {
        // do not banish Nibiru
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard != null && lastChainCard.IsCode(CardId.NibiruThePrimalBeing) && lastChainCard.Controller == 1)
        {
            return false;
        }
        return true;
    }
}
