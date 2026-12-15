namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private int SelectCooclockOption(IList<int> options)
    {
        // 1190=Add to Hand, 1152=Special Summon
        // return to hand to activate trap set this turn
        bool canLink = Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2;
        if (!canLink && !Bot.HasInHand(CardId.LabrynthCooclock) && Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth))
            && !activatedCardIdList.Contains(CardId.LabrynthCooclock) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)
            && (activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) || Bot.GetSpells().All(card => setTrapThisTurn.Contains(card) || !card.IsCode(CardId.BigWelcomeLabrynth)))
            && setTrapThisTurn.Any(card => card.IsFacedown() && card.IsCode(CardId.BigWelcomeLabrynth, _CardId.DimensionalBarrier, _CardId.InfiniteImpermanence, CardId.DestructiveDarumaKarmaCannon)))
        {
            return options.IndexOf(1190);
        }
        if (!DefaultCheckWhetherEnemyCanDraw()
            || (!enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus)))
            return options.IndexOf(1152);
        if (activatedCardIdList.Contains(CardId.LabrynthCooclock))
        {
            if (!CheckShouldNoMoreSpSummon(CardLocation.Grave)) return options.IndexOf(1152);
        }
        return options.IndexOf(1190);
    }

    private int SelectLovelyOption(IList<int> options)
    {
        int botWorstAttack = 0;
        ClientCard botWorstMonster = Util.GetWorstBotMonster(true);
        if (botWorstMonster != null)
        {
            botWorstAttack = botWorstMonster.Attack;
        }
        List<ClientCard> targetList = GetProblematicEnemyCardList(false);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
            && card.GetDefensePower() >= botWorstAttack && !currentDestroyCardList.Contains(card)).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => !currentDestroyCardList.Contains(card) && card.IsFacedown()).ToList()));
        if (targetList.Count() > 0)
        {
            currentDestroyCardList.Add(targetList[0]);
            AI.SelectCard(targetList);
            return options.IndexOf(Util.GetStringId(CardId.LovelyLabrynthOfTheSilverCastle, 4));
        }
        else
        {
            return options.IndexOf(Util.GetStringId(CardId.LovelyLabrynthOfTheSilverCastle, 3));
        }
    }

    private int SelectServantOption(IList<int> options)
    {
        if (options.Contains(Util.GetStringId(CardId.AriannaTheLabrynthServant, 2)) || options.Contains(Util.GetStringId(CardId.ArianeTheLabrynthServant, 2)))
        {
            if (GetEmptyMainMonsterZoneCount() > chainSummoningIdList.Count())
            {
                bool checkFlag = false;
                if (!activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant) && Bot.HasInHand(CardId.AriannaTheLabrynthServant)
                    && !CheckWhetherNegated(true, true, CardType.Monster) && !chainSummoningIdList.Contains(CardId.AriannaTheLabrynthServant)
                    && DefaultCheckWhetherBotCanSearch())
                {
                    checkFlag = true;
                    AI.SelectCard(CardId.AriannaTheLabrynthServant);
                }
                if (!checkFlag)
                {
                    List<int> checkIdList = new List<int> { CardId.LovelyLabrynthOfTheSilverCastle, CardId.LadyLabrynthOfTheSilverCastle };
                    foreach (int checkId in checkIdList)
                    {
                        if (Bot.HasInHand(checkId))
                        {
                            checkFlag = true;
                            AI.SelectCard(checkId);
                            break;
                        }
                    }
                }
                if (!checkFlag && Duel.Player == 0 && Duel.Phase < DuelPhase.End)
                {
                    List<ClientCard> linkMaterialList = GetCanBeUsedForLinkMaterial(true, card => !card.HasRace(CardRace.Fiend));
                    if (linkMaterialList.Count() + chainSummoningIdList.Count() == 2)
                    {
                        // summon less atk for link
                        ClientCard selected = null;
                        int attack = 0;
                        foreach (ClientCard hand in Bot.Hand)
                        {
                            YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(hand.Id);
                            if (cardData == null || cardData.Race != (int)CardRace.Fiend) continue;
                            if (selected == null || attack > hand.Attack)
                            {
                                selected = hand;
                                attack = hand.Attack;
                            }
                        }
                        if (selected != null)
                        {
                            checkFlag = true;
                            AI.SelectCard(selected);
                        }
                    }
                }
                if (!checkFlag && CheckCanDirectAttack())
                {
                    // summon best attack for attack
                    ClientCard selected = null;
                    int attack = 0;
                    foreach (ClientCard hand in Bot.Hand)
                    {
                        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(hand.Id);
                        if (cardData == null || cardData.Race != (int)CardRace.Fiend) continue;
                        if (selected == null || attack < hand.Attack)
                        {
                            selected = hand;
                            attack = hand.Attack;
                        }
                    }
                    if (selected != null)
                    {
                        checkFlag = true;
                        AI.SelectCard(selected);
                    }
                }

                if (checkFlag)
                {
                    if (options.Contains(Util.GetStringId(CardId.AriannaTheLabrynthServant, 2))) return options.IndexOf(Util.GetStringId(CardId.AriannaTheLabrynthServant, 2));
                    if (options.Contains(Util.GetStringId(CardId.ArianeTheLabrynthServant, 2))) return options.IndexOf(Util.GetStringId(CardId.ArianeTheLabrynthServant, 2));
                }
            }
        }

        // set
        if (options.Contains(Util.GetStringId(CardId.AriannaTheLabrynthServant, 3)) || options.Contains(Util.GetStringId(CardId.ArianeTheLabrynthServant, 3)))
        {
            if (!Util.ChainContainsCard(CardId.WelcomeLabrynth) || Bot.GetSpellCountWithoutField() < 4)
            {
                List<int> checkIdList = new List<int> { CardId.BigWelcomeLabrynth, CardId.WelcomeLabrynth, _CardId.InfiniteImpermanence, _CardId.DimensionalBarrier, CardId.DestructiveDarumaKarmaCannon };
                foreach (int checkId in checkIdList)
                {
                    if (Bot.HasInHand(checkId) && (checkId == _CardId.InfiniteImpermanence || !Bot.HasInSpellZone(checkId, faceUp:false)))
                    {
                        AI.SelectCard(checkId);
                        if (options.Contains(Util.GetStringId(CardId.AriannaTheLabrynthServant, 3))) return options.IndexOf(Util.GetStringId(CardId.AriannaTheLabrynthServant, 3));
                        if (options.Contains(Util.GetStringId(CardId.ArianeTheLabrynthServant, 3))) return options.IndexOf(Util.GetStringId(CardId.ArianeTheLabrynthServant, 3));
                    }
                }
            }
        }

        // do nothing
        if (options.Contains(Util.GetStringId(CardId.AriannaTheLabrynthServant, 4))) return options.IndexOf(Util.GetStringId(CardId.AriannaTheLabrynthServant, 4));
        if (options.Contains(Util.GetStringId(CardId.ArianeTheLabrynthServant, 4))) return options.IndexOf(Util.GetStringId(CardId.ArianeTheLabrynthServant, 4));

        return base.OnSelectOption(options);
    }

    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    public override bool OnSelectMonsterSummonOrSet(ClientCard card)
    {
        if (card.Attack > 0 && CheckCanDirectAttack()) return false;
        if (card.Attack <= 1000) return true;

        return base.OnSelectMonsterSummonOrSet(card);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            // selected in summon process
            if (cardId == CardId.RelinquishedAnima)
            {
                return base.OnSelectPlace(cardId, player, location, available);
            }
            if (cardId == CardId.UnchainedSoulLordOfYama || cardId == CardId.UnchainedSoulOfAnguish)
            {
                if (Bot.MonsterZone[0] != null && Bot.MonsterZone[2] != null && (Zones.z6 & available) != 0) return Zones.z6;
                if (Bot.MonsterZone[2] != null && Bot.MonsterZone[4] != null && (Zones.z5 & available) != 0) return Zones.z5;
            }
            if (cardId == CardId.MuckrakerFromTheUnderworld || cardId == CardId.UnchainedSoulOfRage)
            {
                if (Bot.MonsterZone[1] != null && (Zones.z6 & available) != 0) return Zones.z6;
                if (Bot.MonsterZone[3] != null && (Zones.z5 & available) != 0) return Zones.z5;
            }

            List<int> zoneIdList = Util.ShuffleList(new List<int> { 0, 2, 4 });
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 1, 3 }));
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 5, 6 }));
            foreach (int zoneId in zoneIdList)
            {
                int zone = (int)System.Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                {
                    return zone;
                }
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        => PreferDefence(cardId) ? CardPosition.FaceUpDefence : base.OnSelectPosition(cardId, positions);

    public override int OnSelectOption(IList<int> options)
    {
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link?.ActivatePlayer == 0 && link.IsActivateCode(CardId.LabrynthCooclock)
            && options.Count == 2 && options.Contains(1190) && options.Contains(1152))
            return SelectCooclockOption(options);

        if (options.Contains(Util.GetStringId(CardId.LovelyLabrynthOfTheSilverCastle, 3))
            && options.Contains(Util.GetStringId(CardId.LovelyLabrynthOfTheSilverCastle, 4)))
            return SelectLovelyOption(options);

        if (options.Any(o => o is HintMsg.RITUAL or HintMsg.FUSION or HintMsg.SYNCHRO or HintMsg.XYZ or HintMsg.PENDULUM))
            return SelectBarrierType(options);
        return SelectServantOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == 96)
        {
            Logger.DebugWriteLine("*** muckraker replace.");
            AI.SelectCard(Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasRace(CardRace.Fiend)).OrderBy(card => card.Attack).ToList());
            return true;
        }
        return base.OnSelectYesNo(desc);
    }
}
