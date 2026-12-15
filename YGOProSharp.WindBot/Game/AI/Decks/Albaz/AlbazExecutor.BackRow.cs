namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool BrandedLostActivate()
    {
        // search
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
        {
            return true;
        }

        return false;
    }

    public bool BrandedLostCardActivate()
    {
        // search
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup()) return false;

        // activate
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (!summoned && Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion() && Bot.Hand.Count < 3) return false;
        SelectSTPlace(Card, true);
        return true;
    }

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;

        ClientCard LastChainCard = Util.GetLastChainCard();

        // negate spells
        if (Card.Location == CardLocation.SpellZone)
        {
            int this_seq = -1;
            int that_seq = -1;
            for (int i = 0; i < 5; ++i)
            {
                if (Bot.SpellZone[i] == Card) this_seq = i;
                if (LastChainCard != null
                    && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone && Enemy.SpellZone[i] == LastChainCard) that_seq = i;
                else if (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null
                    && Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFloodgate()) that_seq = i;
            }
            if ((this_seq * that_seq >= 0 && this_seq + that_seq == 4)
                || Util.IsChainTarget(Card)
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                ClientCard target = GetProblematicEnemyMonster(canBeTarget: true);
                if (target != null)
                {
                    AI.SelectCard(target);
                }
                else
                {
                    AI.SelectCard(Enemy.GetMonsters());
                }
                infiniteImpermanenceList.Add(this_seq);
                return true;
            }
        }

        // negate monster
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Trap);
        if (shouldNegateList.Count > 0)
        {
            ClientCard negateTarget = shouldNegateList[0];
            currentNegateCardList.Add(negateTarget);

            if (Card.Location == CardLocation.SpellZone)
            {
                for (int i = 0; i < 5; ++i)
                {
                    if (Bot.SpellZone[i] == Card)
                    {
                        infiniteImpermanenceList.Add(i);
                        break;
                    }
                }
            }
            if (Card.Location == CardLocation.Hand)
            {
                SelectSTPlace(Card, true);
            }
            AI.SelectCard(negateTarget);
            return true;
        }

        return false;
    }

    public bool BrightestBlazingBrandedKingActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Trap)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        if (Card.Location == CardLocation.SpellZone)
        {
            if (Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsFaceup() && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone)
                && !c.IsCode(albazFusionMonster)))
            {
                return false;
            }
            if (Duel.CurrentChain.Any(c => c.Controller == 1 && c.IsFaceup() && !currentNegateCardList.Contains(c) && !currentDestroyCardList.Contains(c)
                && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone)))
            {
                currentNegateCardList.AddRange(Enemy.MonsterZone.Where(c => c != null && c.IsFaceup()));
                currentNegateCardList.AddRange(Enemy.SpellZone.Where(c => c != null && c.IsFaceup()));
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        return false;
    }

    public bool BrandedBeastActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;

        int desc = -1;
        if (ActivateDescription >= Util.GetStringId(CardId.BrandedBeast, 0))
        {
            desc = ActivateDescription - Util.GetStringId(CardId.BrandedBeast, 0);
        }
        Logger.DebugWriteLine("Beast: " + desc.ToString());

        // destroy
        if (ActivateDescription == Util.GetStringId(Card.Id, 0))
        {
            ClientCard destroyTarget = null;
            ClientCard releaseMonster = null;
            List<ClientCard> dangerCardList = GetProblematicEnemyCardList(true, false, CardType.Trap);
            if (dangerCardList.Count > 0)
            {
                destroyTarget = dangerCardList[0];
            }
            if (destroyTarget == null)
            {
                if (Duel.Player == 1)
                {
                    if ((CurrentTiming & hintTimingMainEnd) > 0)
                    {
                        List<ClientCard> targetList = GetNormalEnemyTargetList(true, true, CardType.Trap);
                        if (targetList.Count > 0)
                        {
                            destroyTarget = targetList[0];
                        }
                    }
                }
                else
                {
                    destroyTarget = Util.GetOneEnemyBetterThanMyBest(true, true);
                }
            }

            bool forceActivateFlag = DefaultOnBecomeTarget();
            int bystialCount = Bot.MonsterZone.Count(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeBystial));
            forceActivateFlag |= bystialCount > 0 && Duel.ChainTargets.Count(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsFaceup() && c.HasSetcode(SetcodeBystial)) == bystialCount;
            forceActivateFlag |= Duel.CurrentChain.Any(c => c.Controller == 1 && c.Location == CardLocation.SpellZone && c.IsCode(_CardId.Raigeki));
            if (destroyTarget == null && forceActivateFlag)
            {
                releaseMonster = Duel.ChainTargets.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsFaceup() && c.HasSetcode(SetcodeBystial));
                if (releaseMonster == null)
                {
                    if (!activatedCardIdList.Contains(CardId.AlbionTheBrandedDragon + 1) && !sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)))
                    {
                        List<ClientCard> brandedDragonList = Bot.MonsterZone.Where(c => c != null && c.IsCode(CardId.AlbionTheBrandedDragon)).OrderBy(c => c.GetDefensePower()).ToList();
                        if (brandedDragonList.Count > 0)
                        {
                            releaseMonster = brandedDragonList[0];
                        }
                    }
                    if (releaseMonster == null)
                    {
                        releaseMonster = Bot.MonsterZone.Where(c => c != null && c.HasRace(CardRace.Dragon)
                            && !(c.IsOriginalCode(CardId.FallenOfAlbaz) && Util.ChainContainsCard(CardId.FallenOfAlbaz))).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                    }
                }

                List<ClientCard> targetList = GetNormalEnemyTargetList(true, true, CardType.Trap);
                if (targetList.Count > 0)
                {
                    destroyTarget = targetList[0];
                }
            }

            if (destroyTarget != null)
            {
                if (!activatedCardIdList.Contains(CardId.AlbionTheBrandedDragon + 1) && !sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)))
                {
                    List<ClientCard> brandedDragonList = Bot.MonsterZone.Where(c => c != null && c.IsCode(CardId.AlbionTheBrandedDragon)).OrderBy(c => c.GetDefensePower()).ToList();
                    if (brandedDragonList.Count > 0)
                    {
                        releaseMonster = brandedDragonList[0];
                    }
                }
                if (releaseMonster == null)
                {
                    releaseMonster = Bot.MonsterZone.Where(c => c != null && c.HasRace(CardRace.Dragon)
                        && !(c.IsOriginalCode(CardId.FallenOfAlbaz) && Util.ChainContainsCard(CardId.FallenOfAlbaz))).OrderBy(c => c.GetDefensePower()).FirstOrDefault();
                }
            }

            if (releaseMonster != null && destroyTarget != null)
            {
                activatedCardIdList.Add(Card.Id);
                AI.SelectCard(releaseMonster);
                AI.SelectNextCard(destroyTarget);
                currentDestroyCardList.Add(destroyTarget);
                return true;
            }
        }

        // place
        if (Duel.Phase == DuelPhase.End && Bot.HasInGraveyard(CardId.BrandedLost))
        {
            activatedCardIdList.Add(Card.Id + 1);
            AI.SelectCard(CardId.BrandedLost);
            return true;
        }

        return false;
    }

    public bool BrandedRetributionActivate()
    {
        if (Card.Location == CardLocation.SpellZone && Duel.LastChainPlayer == 1)
        {
            if (CheckWhetherNegated(true, true, CardType.Trap)) return false;
            bool checkFlag = Bot.Graveyard.Where(c => c != null && c.IsCode(albazFusionMonster)).Count() > 1;
            checkFlag |= Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(new[] { CardId.LubellionTheSearingDragon, CardId.SprindTheIrondashDragon, CardId.AlbaLenatusTheAbyssDragon }));
            if (checkFlag)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Trap)) return false;
            Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>{
                {CardId.BrandedFusion, () => BrandedFusionActivateCheck()},
                {CardId.BrandedLost, () => {
                    if (Duel.Player == 0 && Duel.Phase >= DuelPhase.End) return false;
                    if (Bot.HasInHandOrInSpellZone(CardId.BrandedFusion) && BrandedFusionActivateCheck()) return true;
                    if (Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) && BrandedInWhiteActivateCheck()) return true;
                    if (Bot.HasInHandOrInSpellZone(CardId.BrandedInRed) && BrandedInRedActivateCheck() != null) return true;
                    if (!summoned && Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion()) return true;
                    if ((Bot.HasInMonstersZone(CardId.BlazingCartesiaTheVirtuous) || (!summoned && Bot.HasInHand(CardId.BlazingCartesiaTheVirtuous)))) return true;
                    return false;
                } },
                {CardId.BrandedInHighSpirits, () => !(Duel.Player == 1 && (fusionToGYFlag || Duel.Phase != DuelPhase.End)) && BrandedInHighSpiritsActivateCheck()},
                {CardId.BrandedInRed, () => BrandedInRedActivateCheck() != null },
                {CardId.BrandedInWhite, BrandedInWhiteActivateCheck },
                {CardId.BrightestBlazingBrandedKing, () => !(Duel.Player == 1 && (fusionToGYFlag || Duel.Phase != DuelPhase.End)) && Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(albazFusionMonster)) },
                {CardId.BrandedOpening, () => Bot.Hand.Count > 2 && !activatedCardIdList.Contains(CardId.BrandedOpening) }
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                ClientCard target = Bot.Graveyard.FirstOrDefault(card => card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    activatedCardIdList.Add(Card.Id);
                    AI.SelectCard(target);
                    return true;
                }
            }
        }
        return false;
    }
}
