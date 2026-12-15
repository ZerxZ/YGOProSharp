namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool AluberTheJesterOfDespiaSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster) || !DefaultCheckWhetherBotCanSearch() || activatedCardIdList.Contains(Card.Id)) return false;
        summoned = true;
        return true;
    }

    public bool AluberTheJesterOfDespiaActivate()
    {
        // search
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        // spsummon
        else
        {
            List<ClientCard> targetCardList = GetMonsterListForTargetNegate(true, CardType.Monster);
            ClientCard lastChainCard = Util.GetLastChainCard();
            // chain to protect
            if (lastChainCard != null && lastChainCard.Controller == 0)
            {
                AI.SelectCard(targetCardList);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            AI.SelectCard(targetCardList);
            activatedCardIdList.Add(Card.Id);
            return true;
        }
    }

    public bool FallenOfAlbazSummon()
    {
        if (CheckAlbazFusion(Card))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool FallenOfAlbazSet()
    {
        if (FallenOfAlbazSetCheck())
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool FallenOfAlbazSetCheck()
    {
        if (!Bot.HasInExtra(CardId.AlbaLenatusTheAbyssDragon) || nadirActivated) return false;
        // check dangerous dragon
        if (!Bot.HasInSpellZone(CardId.BrandedLost, true, true) || Bot.GetHandCount() < 2)
        {
            foreach (int dangerId in dangerousDragonIdList)
            {
                if (Enemy.HasInMonstersZone(dangerId, true, false, true))
                {
                    return true;
                }
            }
        }
        // check dragon count
        int dragonCount = Enemy.GetMonsters().Where(c => c != null && c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasRace(CardRace.Dragon)).Count();
        if (dragonCount > 1)
        {
            return true;
        }
        return false;
    }

    /// <summary>
    /// Check whether should call albaz.
    /// </summary>
    /// <param name=""></param>
    /// <returns></returns>
    public bool CheckAlbazFusion(ClientCard exceptCost = null) {
        return CheckAlbazFusion(exceptCost, out _);
    }

    public bool CheckAlbazFusion(ClientCard exceptCost, out List<ClientCard> enemyMonsterList)
    {
        enemyMonsterList = null;
        int costHandCount = Bot.Hand.Where(c => c != exceptCost).Count();
        if (costHandCount <= 0 || Enemy.GetMonsterCount() == 0) return false;
        if (CheckWhetherNegated(true, true, CardType.Monster) || activatedCardIdList.Contains(CardId.FallenOfAlbaz) || nadirActivated) return false;
        if (!Bot.HasInMonstersZone(CardId.MirrorjadeTheIcebladeDragon, faceUp: true) && !Bot.HasInSpellZone(CardId.MirrorjadeTheIcebladeDragon)
            && Bot.HasInExtra(CardId.MirrorjadeTheIcebladeDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.AlbaLenatusTheAbyssDragon))
        {
            List<ClientCard> targetList = Enemy.GetMonsters().Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasRace(CardRace.Dragon))
                .OrderByDescending(c => c.GetDefensePower()).ToList();
            if (targetList.Count > 0)
            {
                enemyMonsterList = targetList;
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.AlbionTheBrandedDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.AlbionTheSanctifireDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.SpellCaster))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.LubellionTheSearingDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasAttribute(CardAttribute.Dark))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (costHandCount >= 2 && target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.BorreloadFuriousDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasRace(CardRace.Dragon) && c.HasAttribute(CardAttribute.Dark))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.TitanikladTheAshDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.Attack >= 2500)
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.RindbrummTheStrikingDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && c.HasRace(CardRace.Beast | CardRace.BeastWarrior | CardRace.WindBeast))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }
        if (Bot.HasInExtra(CardId.SprindTheIrondashDragon))
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c != null && c.IsFaceup() && !c.IsCode(cannotBeFusionMaterialIdList) && enemyPlaceThisTurn.Contains(c) && c.IsSpecialSummoned
                && c.GetDefensePower() >= Util.GetBestPower(Bot))
                .OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();
            if (target != null)
            {
                enemyMonsterList = new List<ClientCard> { target };
                return true;
            }
        }

        return false;
    }

    public bool FallenOfAlbazActivate()
    {
        if (Bot.HasInExtra(CardId.AlbaLenatusTheAbyssDragon) && Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(dangerousDragonIdList))) return false;
        if (CheckAlbazFusion())
        {
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Search priority shared by Aluber and Springans Kitt.
    /// </summary>
    public Dictionary<int, Func<bool>> GetAluberKittSearchCheckDict(IList<ClientCard> cards)
    {
        return new Dictionary<int, Func<bool>> {
            {CardId.BrandedFusion, () => BrandedFusionActivateCheck()},
            {CardId.BrandedLost, () => {
                if (Duel.Player == 0 && Duel.Phase >= DuelPhase.End) return false;
                if (Bot.HasInHandOrInSpellZone(CardId.BrandedFusion) && BrandedFusionActivateCheck()) return true;
                if (Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) && BrandedInWhiteActivateCheck()) return true;
                if (Bot.HasInHandOrInSpellZone(CardId.BrandedInRed) && BrandedInRedActivateCheck() != null) return true;
                if (!summoned && Bot.HasInHand(CardId.FallenOfAlbaz) && CheckAlbazFusion()) return true;
                if ((Bot.HasInMonstersZone(CardId.BlazingCartesiaTheVirtuous) || (!summoned && Bot.HasInHand(CardId.BlazingCartesiaTheVirtuous)))) return true;
                return false;
            }
            },
            {CardId.BrandedInHighSpirits, BrandedInHighSpiritsActivateCheck},
            {CardId.BrandedInRed, () => (Duel.Phase == DuelPhase.End && nadirActivated) || BrandedInRedActivateCheck() != null },
            {CardId.BrandedInWhite, BrandedInWhiteActivateCheck },
            {CardId.BrandedRetribution, () => {
                if (cards != null)
                    return cards.Any(c => c.IsCode(CardId.BrandedRetribution) && c.Location == CardLocation.Removed && c.IsFaceup());
                return Bot.Banished.Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.BrandedRetribution));
            } },
            {CardId.BrightestBlazingBrandedKing, () => Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(albazFusionMonster)) },
            {CardId.BrandedOpening, () => Bot.Hand.Count > 2 }
        };
    }

    /// <summary>
    /// Kitt can add from grave or face-up banished. Face-down banished cards cannot be added.
    /// </summary>
    public bool CheckSpringansKittCanAddFromGraveOrBanished(int cardId)
    {
        if (Bot.HasInGraveyard(cardId)) return true;
        return Bot.Banished.Any(c => c != null && c.IsFaceup() && c.IsCode(cardId));
    }

    /// <summary>
    /// Get the first Kitt add target that does not need searching the deck.
    /// Aluber can only add from deck, so this check is Kitt-only.
    /// </summary>
    public int GetSpringansKittPreferredAddIdWithoutSearch()
    {
        foreach (KeyValuePair<int, Func<bool>> pair in GetAluberKittSearchCheckDict(null))
        {
            if (!pair.Value()) continue;
            if (CheckSpringansKittCanAddFromGraveOrBanished(pair.Key))
                return pair.Key;
        }
        return 0;
    }

    public bool SpringansKittSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster) || activatedCardIdList.Contains(Card.Id + 1)) return false;
        if (!DefaultCheckWhetherBotCanSearch() && GetSpringansKittPreferredAddIdWithoutSearch() == 0) return false;
        summoned = true;
        return true;
    }

    public bool SpringansKittActivate()
    {
        // spsummon
        if (Card.Location == CardLocation.Hand)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            if (CheckShouldNoMoreSpSummon(CardLocation.Hand))
            {
                bool skipFlag = !summoned;
                skipFlag |= activatedCardIdList.Contains(CardId.BrandedFusion);
                skipFlag |= Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
                if (skipFlag)
                {
                    return false;
                }
            }
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        // search
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Pick Guiding Quem the Virtuous's deck-to-GY target by the same priority as OnSelectCard.
    /// Pass candidate cards while the effect is resolving; omit them to check Bot's deck before activating.
    /// Skips a dump that would be banished instead of going to the GY.
    /// </summary>
    /// <param name="target">The matching selectable card when <paramref name="cards"/> is provided; otherwise null.</param>
    /// <param name="cards">Selectable cards during effect processing. Null means search the deck.</param>
    /// <returns>Preferred card id, or 0 if none.</returns>
    public int GetQuemSendToGraveTargetId(out ClientCard target, IList<ClientCard> cards = null)
    {
        target = null;
        Dictionary<int, Func<bool>> quemCheckDict = new Dictionary<int, Func<bool>>
        {
            {CardId.BlazingCartesiaTheVirtuous, () => sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)) && Bot.HasInDeck(CardId.BrandedInHighSpirits) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) },
            {CardId.BrandedFusion, () => Bot.HasInGraveyard(CardId.BrandedRetribution) && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck) },
            {CardId.FallenOfAlbaz, () => !Bot.HasInGraveyard(CardId.FallenOfAlbaz) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) },
            {CardId.TriBrigadeMercourier, () => Bot.HasInHandOrInSpellZone(CardId.BrandedInWhite) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) },
            {CardId.BrandedRetribution, () => !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, CardLocation.Deck) },
            {CardId.BrightestBlazingBrandedKing, () => !Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(albazFusionMonster) && fusionToGYFlag) && !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, CardLocation.Deck) },
            {CardId.BrandedInHighSpirits, () => fusionToGYFlag && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck) },
            {CardId.AlbionTheShroudedDragon, () => !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) },
        };

        foreach (KeyValuePair<int, Func<bool>> pair in quemCheckDict)
        {
            if (cards != null)
            {
                ClientCard selected = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                if (selected == null || !pair.Value())
                    continue;
                target = selected;
                return pair.Key;
            }
            if (!Bot.HasInDeck(pair.Key) || !pair.Value())
                continue;
            return pair.Key;
        }
        return 0;
    }

    public bool GuidingQuemTheVirtuousSummon()
    {
        ClientCard quemDumpCard;
        if (CheckWhetherNegated(true, true, CardType.Monster) || GetQuemSendToGraveTargetId(out quemDumpCard) == 0) return false;
        if (activatedCardIdList.Contains(Card.Id)) return false;
        summoned = true;
        return true;
    }

    public bool GuidingQuemTheVirtuousSummonForSearch()
    {
        ClientCard quemDumpCard;
        if (CheckWhetherNegated(true, true, CardType.Monster) || GetQuemSendToGraveTargetId(out quemDumpCard) == 0) return false;
        if (activatedCardIdList.Contains(Card.Id)) return false;
        if (Bot.HasInGraveyard(CardId.BrandedRetribution) && Bot.HasInDeck(CardId.BrandedFusion, CardId.BrandedLost, CardId.BrandedInWhite, CardId.BrandedInRed))
        {
            summoned = true;
            return true;
        }
        if (Bot.HasInGraveyard(new[] { CardId.BrandedFusion, CardId.BrandedLost, CardId.BrandedBeast }) && Bot.HasInDeck(CardId.BrandedRetribution))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool GuidingQuemTheVirtuousActivate()
    {
        int desc = -1;
        if (ActivateDescription >= Util.GetStringId(CardId.GuidingQuemTheVirtuous, 0))
        {
            desc = ActivateDescription - Util.GetStringId(CardId.GuidingQuemTheVirtuous, 0);
        }
        Logger.DebugWriteLine("Guiding desc: " + desc.ToString());
        Logger.DebugWriteLine("Guiding timing: " + CurrentTiming.ToString());
        Logger.DebugWriteLine("Guiding flag: " + quemSummonFlag.ToString());

        // spsummon
        if ((ActivateDescription == -1 && quemSummonFlag == 0) || ActivateDescription == Util.GetStringId(CardId.GuidingQuemTheVirtuous, 1))
        {
            if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
            List<KeyValuePair<int, Func<ClientCard, bool>>> checkList = new List<KeyValuePair<int, Func<ClientCard, bool>>>
            {
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.AlbionTheSanctifireDragon, (c) => c.IsCanRevive() && !activatedCardIdList.Contains(CardId.AlbionTheSanctifireDragon) ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.MirrorjadeTheIcebladeDragon, (c) => c.IsCanRevive() ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.FallenOfAlbaz, (c) =>
                {
                    bool albazCanFusionFlag = CheckAlbazFusion(null, out List<ClientCard> materialList);
                    if (albazCanFusionFlag && !Util.ChainContainsCard(new[] {CardId.AlbionTheBrandedDragon, CardId.LubellionTheSearingDragon}) && !spSummoningAlbaz)
                    {
                        bool albazFlag = materialList.Count > 1;
                        if (materialList.Count > 0)
                        {
                            ClientCard material = materialList[0];
                            albazFlag |= material.HasType(CardType.Ritual | CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);
                            albazFlag |= material.IsFloodgate() || material.IsOneForXyz() || Util.GetWorstBotMonster().GetDefensePower() < material.Attack;
                        }
                        return albazFlag;
                    }
                    return false;
                } ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.AlbionTheBrandedDragon, (c) => c.IsCanRevive() && Bot.HasInSpellZone(CardId.BrandedBeast)
                    && Bot.MonsterZone.Any(oc => oc != null && oc.IsFaceup() && oc.HasSetcode(SetcodeBystial)) ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.BlazingCartesiaTheVirtuous, (c) => Duel.Player == 0 || !activatedCardIdList.Contains(CardId.BlazingCartesiaTheVirtuous + 1) ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.TriBrigadeMercourier, (c) => Bot.MonsterZone.Any(oc => oc != null && oc.IsFaceup() && oc.IsCode(albazFusionMonster)) ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.AlbionTheSanctifireDragon, (c) => c.IsCanRevive() ),
                new KeyValuePair<int, Func<ClientCard, bool>>(CardId.SpringansKitt, (c) => true )
            };
            foreach (KeyValuePair<int, Func<ClientCard, bool>> pair in checkList)
            {
                ClientCard target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsOriginalCode(pair.Key) && pair.Value(c));
                if (target != null)
                {
                    if (target.IsOriginalCode(CardId.FallenOfAlbaz))
                    {
                        spSummoningAlbaz = true;
                    }
                    AI.SelectCard(target);
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }
        }
        // send to GY
        if ((ActivateDescription == -1 && quemSummonFlag > 0) || ActivateDescription == Util.GetStringId(CardId.GuidingQuemTheVirtuous, 0))
        {
            ClientCard quemDumpCard;
            if (CheckWhetherNegated(true, true, CardType.Monster) || GetQuemSendToGraveTargetId(out quemDumpCard) == 0) return false;
            quemSummonFlag = 0;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }
}
