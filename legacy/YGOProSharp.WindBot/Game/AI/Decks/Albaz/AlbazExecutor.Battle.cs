namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (attackers.Count() > 0 && defenders.Count() > 0)
        {
            List<ClientCard> sortedAttacker = attackers.OrderBy(card => card.GetAttackPower()).ToList();
            ClientCard abyssDragon = attackers.FirstOrDefault(c => c.IsCode(CardId.AlbaLenatusTheAbyssDragon) && !c.IsDisabled());
            if (abyssDragon != null)
            {
                sortedAttacker.Remove(abyssDragon);
                sortedAttacker.Insert(0, abyssDragon);
            }
            for (int k = 0; k < sortedAttacker.Count; ++k)
            {
                ClientCard attacker = sortedAttacker[k];
                attacker.IsLastAttacker = k == sortedAttacker.Count - 1;
                BattlePhaseAction result = OnSelectAttackTarget(attacker, defenders);
                if (result != null)
                    return result;
            }
        }

        return base.OnBattle(attackers, defenders);
    }

    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    /// <summary>
    /// Select spell/trap's place randomly to avoid InfiniteImpermanence and so on.
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
    {
        if (card == null) card = Card;
        List<int> list = new List<int>();
        for (int seq = 0; seq < 5; ++seq)
        {
            if (Bot.SpellZone[seq] == null)
            {
                if (card != null && card.Location == CardLocation.Hand && avoidImpermanence && infiniteImpermanenceList.Contains(seq)) continue;
                if (avoidList != null && avoidList.Contains(seq)) continue;
                list.Add(seq);
            }
        }
        Util.ShuffleListInPlace(list);
        if (avoidImpermanence && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled()))
        {
            foreach (int seq in list)
            {
                ClientCard enemySpell = Enemy.SpellZone[4 - seq];
                if (enemySpell != null && enemySpell.IsFacedown()) continue;
                int zone = (int)System.Math.Pow(2, seq);
                AI.SelectPlace(zone);
                return;
            }
        }
        foreach (int seq in list)
        {
            int zone = (int)System.Math.Pow(2, seq);
            AI.SelectPlace(zone);
            return;
        }
        AI.SelectPlace(0);
    }

    public bool DespianLuluwalilithActivate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            if (Bot.HasInDeck(CardId.GuidingQuemTheVirtuous, CardId.BlazingCartesiaTheVirtuous))
            {
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        }
        return false;
    }

    public bool SetForChimera()
    {
        if (Card.Level <= 4) return false;
        if (Bot.GetMonsterCount() > 0 || !Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) || !Bot.HasInExtra(CardId.GuardianChimera)) return false;
        if (DefaultCheckWhetherCardIdIsNegated(CardId.GuardianChimera) || CheckWhetherNegated(true, true, CardType.Monster)) return false;
        if (Enemy.MonsterZone.All(c => c == null) && Enemy.SpellZone.All(c => c == null)) return false;

        for (int handIndex1 = 0; handIndex1 < Bot.Hand.Count - 1; ++ handIndex1)
        {
            ClientCard hand1 = Bot.Hand[handIndex1];
            if (!hand1.IsMonster() || hand1.IsCode(Card.Id) || Card.IsCode(hand1.Id)) continue;
            for (int handIndex2 = handIndex1 + 1; handIndex2 < Bot.Hand.Count; ++ handIndex2)
            {
                ClientCard hand2 = Bot.Hand[handIndex2];
                if (!hand2.IsMonster()) continue;
                if (hand2.IsCode(Card.Id) || Card.IsCode(hand2.Id) || hand2.IsCode(hand1.Id) || hand1.IsCode(hand2.Id)) continue;
                bool checkFlag = Card.HasRace(CardRace.Dragon) || hand1.HasRace(CardRace.Dragon) || hand2.HasRace(CardRace.Dragon);
                if (checkFlag)
                {
                    summoned = true;
                    return true;
                }
            }
        }

        return false;
    }

    public bool AdvanceSummon()
    {
        if (Card.Level < 5) return false;

        List<ClientCard> releaseGoal = Bot.MonsterZone.Where(c => c != null && c.IsFaceup() && !c.IsDisabled() && c.IsCode(10158145)).ToList();
        if (releaseGoal.Count > 0)
        {
            if (Card.Level <= 6)
            {
                AI.SelectMaterials(releaseGoal);
                summoned = true;
                return true;
            }

            if (Card.Level >= 7)
            {
                if (releaseGoal.Count < 2)
                {
                    ClientCard anotherMaterial = Bot.MonsterZone.Where(c => c != null && !releaseGoal.Contains(c)).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    if (anotherMaterial.GetDefensePower() > Card.Attack) return false;
                    releaseGoal.Add(anotherMaterial);
                }
                if (releaseGoal.Count >= 2)
                {
                    AI.SelectMaterials(releaseGoal);
                    summoned = true;
                    return true;
                }
            }
        }
        return false;
    }

    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        switch (Card.Id)
        {
            case CardId.BrandedInHighSpirits:
                {
                    bool checkFlag = (Bot.HasInMonstersZone(CardId.GuidingQuemTheVirtuous)
                        || (Bot.HasInDeck(CardId.GuidingQuemTheVirtuous) && sendToGYThisTurn.Any(c => c.IsCode(CardId.TitanikladTheAshDragon))));
                    if (!checkFlag) return false;
                }
                break;
            case CardId.BrandedOpening:
                {
                    bool checkFlag = Bot.HasInDeck(CardId.AluberTheJesterOfDespia, CardId.GuidingQuemTheVirtuous);
                    if (!checkFlag) return false;
                }
                break;
            case CardId.BrightestBlazingBrandedKing:
                {
                    bool checkFlag = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(albazFusionMonster));
                    if (!checkFlag) return false;
                }
                break;
            case CardId.BrandedBeast:
                {
                    bool checkFlag = Bot.HasInGraveyard(CardId.BrandedLost) || Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeBystial));
                    checkFlag |= Bot.HasInHand(CardId.BystialSaronir) && (Enemy.Graveyard.Any(c => CheckBystialCanBanish(c)) || Bot.Graveyard.Any(c => CheckBystialCanBanish(c)));
                    if (!checkFlag) return false;
                }
                break;
            case CardId.BrandedRetribution:
                {
                    bool checkFlag = Bot.Graveyard.Where(c => c.IsCode(albazFusionMonster)).Count() > 1;
                    checkFlag |= Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(albazFusionMonster));
                    if (!checkFlag) return false;
                }
                break;
            default:
                break;
        }

        // select place
        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {
            List<int> avoid_list = new List<int>();
            int setForInfiniteImpermanence = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    setForInfiniteImpermanence += (int)System.Math.Pow(2, 4 - i);
                }
            }
            if (Bot.HasInHand(_CardId.InfiniteImpermanence))
            {
                if (Card.IsCode(_CardId.InfiniteImpermanence))
                {
                    AI.SelectPlace(setForInfiniteImpermanence);
                    return true;
                }
                else
                {
                    SelectSTPlace(Card, false, avoid_list);
                    return true;
                }
            }
            else
            {
                SelectSTPlace();
            }
            return true;
        }

        else if (Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true) || Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true))
        {
            if (Card.IsSpell() && !Bot.HasInSpellZone(Card.Id))
            {
                SelectSTPlace();
                return true;
            }
        }

        return false;
    }

    protected override bool DefaultSetForDiabellze()
    {
        if (base.DefaultSetForDiabellze())
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    // for Sanctifire Dragon spsummoned monster
    public bool FloogateActivate()
    {
        if (Card.Owner != 1 && !Card.IsFloodgate()) return false;
        if (CheckWhetherNegated()) return false;
        if (Executors.Any(e => e != null && e.Type == ExecutorType.Activate && Card.IsOriginalCode(e.CardId))) return false;
        if (Duel.LastChainPlayer == 1)
        {
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard != null && lastChainCard.IsFaceup() && CheckCanBeTargeted(lastChainCard, true, CardType.Monster)
                && (lastChainCard.Location == CardLocation.MonsterZone || lastChainCard.Location == CardLocation.SpellZone))
            {
                AI.SelectCard(lastChainCard);
            }
        }

        return Duel.LastChainPlayer == 1;
    }
}
