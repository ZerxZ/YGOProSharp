namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool UnchainedAbominationSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false)) return false;
        if (Enemy.GetMonsterCount() > 0 && Bot.HasInMonstersZone(CardId.UnchainedSoulOfAnguish) && !activatedCardIdList.Contains(CardId.UnchainedSoulOfAnguish)) return false;
        ClientCard anguish = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.UnchainedSoulOfAnguish));
        List<ClientCard> expendableMaterials = GetCanBeUsedForLinkMaterial(false);
        List<ClientCard> candidates = GetCanBeUsedForLinkMaterial(true)
            .Where(card => card == anguish || !card.HasType(CardType.Link) || card.LinkCount <= 2)
            .OrderByDescending(card => card == anguish)
            .ThenByDescending(card => card.Sequence >= 5 && card.IsCode(CardId.SPLittleKnight))
            .ThenBy(card => card.HasType(CardType.Link) ? 0 : 1)
            .ThenBy(card => card.Attack)
            .ToList();
        List<List<ClientCard>> usableMaterialMultiList = Util.GetLinkMaterials(candidates, 4, 2, 4)
            .Where(materials => (materials.Contains(anguish)
                    || materials.Count(card => card.HasType(CardType.Link) && card.LinkCount == 2) >= 2
                    || (materials.Count(card => card.HasType(CardType.Link) && card.LinkCount == 2) == 1
                        && materials.Where(card => !card.HasType(CardType.Link) || card.LinkCount != 2)
                            .All(card => expendableMaterials.Contains(card))))
                && Util.GetBotAvailZonesFromExtraDeck(materials) > 0)
            .ToList();

        // check material list
        foreach (List<ClientCard> currMaterials in usableMaterialMultiList)
        {
            bool summonFlag = CheckCanDirectAttack() && GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(currMaterials) + 3000 >= Enemy.LifePoints;
            summonFlag |= GetProblematicEnemyMonster(0) != null && GetProblematicEnemyMonster(3000) == null;

            if (summonFlag)
            {
                AI.SelectMaterials(currMaterials);
                return true;
            }
        }

        return false;
    }

    public bool UnchainedAbominationActivate()
    {
        if (CheckWhetherNegated()) return false;
        List<ClientCard> targetList = GetNormalEnemyTargetList(true, true, CardType.Monster);
        if (targetList.Count() == 0) return false;
        int logDesc = ActivateDescription;
        if (logDesc >= Util.GetStringId(CardId.UnchainedAbomination, 0))
        {
            logDesc = Util.GetStringId(CardId.UnchainedAbomination, 0) - 10;
        }
        Logger.DebugWriteLine("[UnchainedAbomination]desc: " + logDesc + ", timing = " + CurrentTiming);
        if (ActivateDescription == Util.GetStringId(CardId.UnchainedAbomination, 0)) activatedCardIdList.Add(Card.Id);
        if (ActivateDescription == Util.GetStringId(CardId.UnchainedAbomination, 1) || ActivateDescription == -1) activatedCardIdList.Add(Card.Id + 1);
        if (ActivateDescription == Util.GetStringId(CardId.UnchainedAbomination, 2)) activatedCardIdList.Add(Card.Id + 2);
        AI.SelectCard(targetList);

        return true;
    }

    public bool UnchainedSoulOfAnguishSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false)) return false;

        ClientCard unchainedNonLink = Bot.GetMonsters().FirstOrDefault(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained) && !card.HasType(CardType.Link));
        ClientCard unchainedLink2 = Bot.GetMonsters().FirstOrDefault(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained) && card.HasType(CardType.Link) && card.LinkCount == 2);
        Logger.DebugWriteLine("[Anguish summon] unchainedNonLink = " + unchainedNonLink?.Name + ", unchainedLink2 = " + unchainedLink2?.Name);
        if (unchainedNonLink == null && unchainedLink2 == null) return false;
        int needMonsterCount = 2;
        if (unchainedLink2 != null) needMonsterCount = 1;
        if (needMonsterCount == 2 && Bot.HasInExtra(CardId.UnchainedSoulLordOfYama)) return false;
        bool needAnguish = !Bot.HasInMonstersZone(CardId.UnchainedSoulOfAnguish) && !activatedCardIdList.Contains(CardId.UnchainedSoulOfAnguish)
            && Enemy.GetMonsters().Any(card => card.IsFaceup());
        if (needAnguish)
        {
            needAnguish = Bot.HasInExtra(CardId.UnchainedSoulOfRage);
            needAnguish |= Bot.HasInExtra(CardId.UnchainedAbomination);
            needAnguish |= Bot.HasInExtra(CardId.SPLittleKnight) && banSpSummonExceptFiendCount == 0;
        }
        Logger.DebugWriteLine("[Anguish summon] needAnguish = " + needAnguish.ToString());

        // check material
        if (needMonsterCount == 1)
        {
            List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(needAnguish, card => card == unchainedLink2);
            Logger.DebugWriteLine("[Anguish summon 1] material count = " + materialList.Count().ToString());
            if (materialList.Count() == 0) return false;
            List<ClientCard> selectMaterials = new List<ClientCard>{ unchainedLink2, materialList[0]};
            bool summonFlag = needAnguish;
            summonFlag |= CheckCanDirectAttack() && GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(selectMaterials) + 2400 >= Enemy.LifePoints;
            Logger.DebugWriteLine("[Anguish summon 1] summon flag " + summonFlag.ToString());
            if (summonFlag)
            {
                AI.SelectMaterials(selectMaterials);
                return true;
            }
        }
        if (needMonsterCount == 2)
        {
            List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(needAnguish, card => card == unchainedNonLink);
            Logger.DebugWriteLine("[Anguish summon 2] material count = " + materialList.Count().ToString());
            if (materialList.Count() >= 2)
            {
                List<ClientCard> selectMaterials = new List<ClientCard> { unchainedNonLink, materialList[0], materialList[1] };
                if (needAnguish || GetMaterialAttack(selectMaterials) < 2400)
                {
                    AI.SelectMaterials(selectMaterials);
                    return true;
                }
            }
        }

        return false;
    }

    public bool UnchainedSoulOfAnguishActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated()) return false;
            List<ClientCard> targetList = Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeMonsterTarget()).OrderByDescending(card => card.Attack).ToList();
            if (targetList.Count() > 0)
            {
                currentDestroyCardList.Add(targetList[0]);
                int summonId = 0;
                if (Bot.HasInExtra(CardId.UnchainedAbomination) && GetProblematicEnemyMonster(3000, ignoreCurrentDestroy:true) == null)
                    summonId = CardId.UnchainedAbomination;
                else if (banSpSummonExceptFiendCount == 0 && Bot.HasInExtra(CardId.SPLittleKnight) && GetProblematicEnemyCardList(true, false, CardType.Monster).Count() > 0)
                    summonId = CardId.SPLittleKnight;
                else if (Bot.HasInExtra(CardId.UnchainedSoulOfRage)) summonId = CardId.UnchainedSoulOfRage;
                if (summonId > 0)
                {
                    List<ClientCard> materialList = new List<ClientCard>(targetList){Card};
                    Logger.DebugWriteLine("*** Anguish select: " + summonId.ToString());

                    AI.SelectCard(targetList);
                    AI.SelectNextCard(summonId);
                    AI.SelectMaterials(materialList);
                    activatedCardIdList.Add(Card.Id);
                }
                return true;
            }
        }
        if (Card.Location == CardLocation.Grave)
        {
            return UnchainRecycleActivate();
        }

        return false;
    }

    public bool UnchainedSoulLordOfYamaSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false)) return false;
        if (Bot.HasInMonstersZone(CardId.UnchainedSoulLordOfYama) || activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama)) return false;

        bool need3Monster = Bot.HasInExtra(CardId.UnchainedSoulOfAnguish) && !Bot.HasInMonstersZone(CardId.UnchainedSoulOfAnguish)
            && !activatedCardIdList.Contains(CardId.UnchainedSoulOfAnguish) && GetProblematicEnemyMonster(canBeTarget:true, selfType: CardType.Monster) != null;
        need3Monster |= CheckAtAdvantage() && Duel.Phase == DuelPhase.Main2
            && Bot.HasInExtra(CardId.UnchainedSoulOfRage) && !Bot.HasInMonstersZone(CardId.UnchainedSoulOfRage);
        bool haveUnchainSoul = Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained));
        if (need3Monster)
        {
            need3Monster = Bot.HasInExtra(CardId.UnchainedSoulOfRage);
            need3Monster |= Bot.HasInExtra(CardId.UnchainedAbomination);
            need3Monster |= Bot.HasInExtra(CardId.SPLittleKnight) && banSpSummonExceptFiendCount == 0;
        }
        // check material
        List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(need3Monster,
                card => !card.HasRace(CardRace.Fiend) || (card.HasType(CardType.Link) && card.HasSetcode(SetcodeUnchained)));
        Logger.DebugWriteLine("[Yama Summon]need3Monster = " + need3Monster.ToString() + ", material count = " + materialList.Count());
        for (int index1 = 0; index1 < materialList.Count() - 1; ++ index1)
        {
            ClientCard material1 = materialList[index1];
            for (int index2 = index1 + 1; index2 < materialList.Count(); ++ index2)
            {
                ClientCard material2 = materialList[index2];
                List<ClientCard> selectMaterials = new List<ClientCard>{material1, material2};
                if (need3Monster && materialList.Count() == 2 && (activatedCardIdList.Contains(CardId.UnchainedSoulOfSharvara) || Bot.GetSpells().Count() == 0))
                {
                    // only for attack
                    if (GetProblematicEnemyMonster() != null || !CheckCanDirectAttack() || GetMaterialAttack(selectMaterials) >= 2000) return false;
                }
                bool summonFlag = need3Monster;
                summonFlag |= Enemy.GetMonsterCount() == 0 && GetMaterialAttack(selectMaterials) < 2000;
                summonFlag |= CheckAtAdvantage() && !haveUnchainSoul;
                if (summonFlag)
                {
                    AI.SelectMaterials(selectMaterials);
                    return true;
                }
            }
        }

        return false;
    }

    public bool UnchainedSoulLordOfYamaActivate()
    {
        if (Card.Location == CardLocation.MonsterZone && (ActivateDescription == Util.GetStringId(CardId.UnchainedSoulLordOfYama, 0) || ActivateDescription == -1))
        {
            // search
            if (CheckWhetherNegated()) return false;
            AI.SelectCard(CardId.UnchainedSoulOfSharvara, CardId.UnchainedAbomination, CardId.UnchainedSoulOfAnguish, CardId.UnchainedSoulOfRage);
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        else if (Card.Location == CardLocation.Grave)
        {
            // spsummon & destroy
            ClientCard chaosAngel = null;
            ClientCard abomination = null;
            ClientCard lady = null;
            ClientCard lovely = null;
            ClientCard arianna = null;
            ClientCard bestAttack = null;
            ClientCard rage = null;
            foreach (ClientCard grave in Bot.Graveyard)
            {
                if (grave.IsCode(CardId.ChaosAngel) && grave.ProcCompleted != 0 && !dimensionalBarrierAnnouced.Contains(HintMsg.SYNCHRO)) chaosAngel = grave;
                if (grave.IsCode(CardId.UnchainedSoulOfRage) && grave.ProcCompleted != 0) rage = grave;
                if (grave.IsCode(CardId.UnchainedAbomination) && grave.ProcCompleted != 0) abomination = grave;
                if (grave.IsCode(CardId.LadyLabrynthOfTheSilverCastle)) lady = grave;
                if (grave.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)) lovely = grave;
                if (grave.IsCode(CardId.AriannaTheLabrynthServant)) arianna = grave;
                if (Card != grave && grave.IsMonster() && grave.HasRace(CardRace.Fiend))
                {
                    if (!grave.IsCanRevive()) continue;
                    if (bestAttack == null || grave.Attack > bestAttack.Attack) bestAttack = grave;
                }
            }

            ClientCard select = null;
            bool destroyWelcome = false;
            if (chaosAngel != null && (GetProblematicEnemyCardList(selfType: CardType.Monster).Count() > 0 ||
                (Bot.GetMonsterCount() == 0 && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
            {
                select = chaosAngel;
            }
            if (select == null && abomination != null && (GetProblematicEnemyCardList(selfType: CardType.Monster).Count() > 0 ||
                (Bot.GetMonsterCount() == 0 && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
            {
                select = abomination;
                Logger.DebugWriteLine("[Yama] timing: " + CurrentTiming.ToString());
                if (Bot.HasInSpellZone(CardId.WelcomeLabrynth) && !(Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
                    && !activatedCardIdList.Contains(CardId.UnchainedAbomination))
                {
                    destroyWelcome = true;
                }
            }
            if (select == null && rage != null && (Duel.Player == 0 || (!activatedCardIdList.Contains(CardId.UnchainedSoulOfRage) && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)))
                && Bot.HasInExtra(new List<int> { CardId.UnchainedSoulOfAnguish, CardId.SPLittleKnight })) select = rage;
            if (select == null && arianna != null && Duel.Player == 0 && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch()) select = arianna;
            if (select == null && lovely != null && Duel.Player == 1 && Util.GetBestAttack(Enemy) < 2900) select = lovely;
            if (select == null && lady != null && Duel.Player == 1 && Util.GetBestAttack(Enemy) < 3000) select = lady;
            if (select == null && arianna != null && !activatedCardIdList.Contains(CardId.AriannaTheLabrynthServant)
                && DefaultCheckWhetherBotCanSearch()) select = arianna;
            if (select == null && bestAttack != null) select = bestAttack;

            if (select != null)
            {
                activatedCardIdList.Add(Card.Id + 1);
                AI.SelectCard(select);
                if (destroyWelcome)
                {
                    AI.SelectYesNo(true);
                    AI.SelectNextCard(CardId.WelcomeLabrynth);
                } else {
                    AI.SelectYesNo(false);
                }
                return true;
            }
        }

        return false;
    }

    public bool UnchainedSoulOfRageSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra, false) || CheckWhetherNegated(true, true, CardType.Monster | CardType.Link)) return false;
        if (Bot.HasInMonstersZone(CardId.UnchainedSoulOfRage)) return false;

        ClientCard unchained = Bot.GetMonsters().FirstOrDefault(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained)
            && !card.IsCode(CardId.UnchainedSoulOfAnguish, CardId.UnchainedAbomination));
        if (unchained == null) return false;

        bool summonFlag = CheckAtAdvantage() && Util.IsTurn1OrMain2();
        summonFlag |= !(Bot.HasInExtra(CardId.UnchainedSoulOfAnguish) && !activatedCardIdList.Contains(CardId.UnchainedSoulOfAnguish)) && Util.IsTurn1OrMain2();
        if (summonFlag)
        {
            summonFlag = Bot.HasInExtra(CardId.UnchainedSoulOfAnguish);
            summonFlag |= Bot.HasInExtra(CardId.SPLittleKnight) && banSpSummonExceptFiendCount == 0;
        }

        List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(Util.IsTurn1OrMain2(),
            card => !card.HasRace(CardRace.Fiend) || card == unchained);
        if (materialList.Count() > 0)
        {
            List<ClientCard> selectMaterials = new List<ClientCard>{unchained, materialList[0]};
            summonFlag |= Enemy.GetMonsterCount() == 0 && GetBotCurrentTotalAttack() < Enemy.LifePoints && GetBotCurrentTotalAttack(selectMaterials) + 1800 >= Enemy.LifePoints;
            if (summonFlag)
            {
                AI.SelectMaterials(selectMaterials);
                return true;
            }
        }

        return false;
    }

    public bool UnchainedSoulOfRageActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated()) return false;
            bool activateFlag = DefaultOnBecomeTarget() && !Util.ChainContainsCard(CardId.EscapeOfTheUnchained);
            ClientCard problemMonster = GetProblematicEnemyMonster(-1, true, true, CardType.Monster);
            List<ClientCard> targetList = Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeTarget()).OrderBy(card => card.Attack).ToList();
            if (problemMonster != null) targetList.Insert(0, problemMonster);

            activateFlag |= (CurrentTiming & hintTimingMainEnd) > 0 && Util.IsOneEnemyBetterThanValue(Card.Attack, true);
            activateFlag |= problemMonster != null;

            if (activateFlag && targetList.Count() > 0)
            {
                ClientCard target = targetList[0];
                int summonId = 0;
                if (Bot.HasInExtra(CardId.UnchainedAbomination) && GetProblematicEnemyMonster(3000) == null
                    && target.HasType(CardType.Link) && target.LinkCount == 2) summonId = CardId.UnchainedSoulOfAnguish;
                else if (banSpSummonExceptFiendCount == 0 && Bot.HasInExtra(CardId.SPLittleKnight)) summonId = CardId.SPLittleKnight;
                else if (Bot.HasInExtra(CardId.UnchainedSoulOfAnguish) && GetProblematicEnemyMonster(2400) == null) summonId = CardId.UnchainedSoulOfAnguish;
                List<ClientCard> materialList = new List<ClientCard>(targetList){Card};

                AI.SelectCard(targetList);
                AI.SelectNextCard(summonId);
                AI.SelectMaterials(materialList);
                activatedCardIdList.Add(Card.Id);
                escapeTargetList.Add(Card);
                currentDestroyCardList.Add(target);
                return true;
            }
        }
        if (Card.Location == CardLocation.Grave)
        {
            return UnchainRecycleActivate();
        }

        return false;
    }

    public bool UnchainRecycleActivate()
    {
        AI.SelectCard(CardId.UnchainedSoulOfSharvara, CardId.LovelyLabrynthOfTheSilverCastle, CardId.AriannaTheLabrynthServant,
            CardId.UnchainedAbomination, CardId.LabrynthStovieTorbie, CardId.LabrynthChandraglier, CardId.LabrynthCooclock,
            CardId.AriasTheLabrynthButler, CardId.ArianeTheLabrynthServant);
        activatedCardIdList.Add(Card.Id + 1);

        return true;
    }
}
