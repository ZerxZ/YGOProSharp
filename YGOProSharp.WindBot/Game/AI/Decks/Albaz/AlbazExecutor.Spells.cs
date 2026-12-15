namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool BrandedFusionActivate()
    {
        if (BrandedFusionActivateCheck())
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool BrandedFusionActivateCheck(bool endPhaseCheck = true)
    {
        if (CheckWhetherNegated(true, true, CardType.Spell) || activatedCardIdList.Contains(CardId.BrandedFusion)) return false;
        if (!Bot.HasInHandOrHasInMonstersZone(CardId.FallenOfAlbaz) && !Bot.HasInDeck(CardId.FallenOfAlbaz)) return false;
        if (endPhaseCheck && Duel.Phase >= DuelPhase.End) return false;
        return true;
    }

    public bool GoldSarcophagusActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (GoldSarcophagusTarget(null, out _) > 0)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public int GoldSarcophagusTarget(IList<ClientCard> cards, out ClientCard target)
    {
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.DespianTragedy, () => !activatedCardIdList.Contains(CardId.DespianTragedy) && !DefaultCheckWhetherCardIdIsNegated(CardId.DespianTragedy) },
            {CardId.TriBrigadeMercourier, () => !activatedCardIdList.Contains(CardId.TriBrigadeMercourier + 1) && !DefaultCheckWhetherCardIdIsNegated(CardId.TriBrigadeMercourier) }
        };
        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            int cardId = pair.Key;
            if (pair.Value())
            {
                if (cards != null)
                {
                    target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                    if (target != null && pair.Value())
                    {
                        return cardId;
                    }
                }
                else if (Bot.HasInDeck(cardId))
                {
                    target = null;
                    return cardId;
                }
            }
        }

        target = null;
        return 0;
    }

    public bool FoolishBurialActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell) || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
        if (FoolishBurialTarget(null, out _) > 0)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public int FoolishBurialTarget(IList<ClientCard> cards, out ClientCard target)
    {
        // tragedy
        if (!activatedCardIdList.Contains(CardId.DespianTragedy) && !DefaultCheckWhetherCardIdIsNegated(CardId.DespianTragedy))
        {
            if (cards != null)
            {
                target = cards.FirstOrDefault(c => c.IsCode(CardId.DespianTragedy));
                if (target != null)
                {
                    return CardId.DespianTragedy;
                }
            } else
            {
                if (Bot.HasInDeck(CardId.DespianTragedy))
                {
                    target = null;
                    return CardId.DespianTragedy;
                }
            }
        }

        if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
        {
            // For Tri Brigade Mercourier
            if (!activatedCardIdList.Contains(CardId.TriBrigadeMercourier + 1) && !DefaultCheckWhetherCardIdIsNegated(CardId.TriBrigadeMercourier))
            {
                if (cards != null)
                {
                    target = cards.FirstOrDefault(c => c.IsCode(CardId.TriBrigadeMercourier));
                    if (target != null)
                    {
                        return CardId.TriBrigadeMercourier;
                    }
                } else
                {
                    if (Bot.HasInDeck(CardId.TriBrigadeMercourier))
                    {
                        target = null;
                        return CardId.TriBrigadeMercourier;
                    }
                }
            }

            // otherwise return null since monster will be banished
            target = null;
            return 0;
        }

        // send to GY check
        bool sendToGYFlag = Bot.HasInDeck(CardId.BrandedRetribution);
        sendToGYFlag |= Bot.HasInGraveyard(CardId.BrandedRetribution) && Bot.HasInDeck(CardId.BrandedFusion);
        if (sendToGYFlag)
        {
            Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
            {
                {CardId.BystialSaronir, () => !activatedCardIdList.Contains(CardId.BystialSaronir + 1) && !DefaultCheckWhetherCardIdIsNegated(CardId.BystialSaronir) },
                {CardId.AlbionTheShroudedDragon, () => !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon) && !DefaultCheckWhetherCardIdIsNegated(CardId.AlbionTheShroudedDragon) }
            };

            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                int cardId = pair.Key;
                if (pair.Value())
                {
                    if (cards != null)
                    {
                        target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                        if (target != null && pair.Value())
                        {
                            return cardId;
                        }
                    } else if (Bot.HasInDeck(cardId))
                    {
                        target = null;
                        return cardId;
                    }
                }
            }
        }

        // albaz
        if (!Bot.HasInGraveyard(CardId.FallenOfAlbaz))
        {
            bool albazCheckFlag = Bot.HasInHand(new List<int> { CardId.BrandedInRed, CardId.BrandedInWhite });
            albazCheckFlag |= Bot.HasInHand(CardId.BlazingCartesiaTheVirtuous) && Bot.MonsterZone.Count(c => c != null && c.Sequence < 5) < 5;
            if (albazCheckFlag)
            {
                int albazCountCheck = Bot.HasInHandOrInSpellZone(CardId.BrandedFusion) ? 2 : 1;
                if (cards != null)
                {
                    List<ClientCard> albazList = cards.Where(c => c.IsCode(CardId.FallenOfAlbaz)).ToList();
                    if (albazList.Count >= albazCountCheck)
                    {
                        target = albazList.First();
                        return CardId.FallenOfAlbaz;
                    }
                } else
                {
                    if (Bot.GetCardCountInDeck(CardId.FallenOfAlbaz) >= albazCountCheck)
                    {
                        target = null;
                        return CardId.FallenOfAlbaz;
                    }
                }
            }
        }

        target = null;
        return 0;
    }

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (CheckAtAdvantage() && Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC))
        {
            return false;
        }
        if (Duel.LastChainPlayer == 1)
        {
            // negate
            if (Util.GetLastChainCard().IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (code == 0) return false;
                if (DefaultCheckWhetherCardIdIsNegated(code)) return false;
                if (Util.GetLastChainCard().IsCode(_CardId.MaxxC) && CheckAtAdvantage())
                {
                    return false;
                }
                ClientCard graveTarget = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.GetOriginCode() == code);
                if (graveTarget != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(graveTarget);
                    currentDestroyCardList.Add(graveTarget);
                    return true;
                }
            }

            // banish target
            foreach (ClientCard graveCard in Enemy.Graveyard)
            {
                if (Duel.ChainTargets.Contains(graveCard) && graveCard.IsMonster())
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    int code = graveCard.Id;
                    AI.SelectCard(graveCard);
                    currentDestroyCardList.Add(graveCard);
                    return true;
                }
            }

            // become targets
            if (Duel.ChainTargets.Contains(Card))
            {
                List<ClientCard> enemyMonsters = Enemy.Graveyard.GetMatchingCards(card => card.IsMonster()).ToList();
                if (enemyMonsters.Count > 0)
                {
                    enemyMonsters.Sort(CardContainer.CompareCardAttack);
                    enemyMonsters.Reverse();
                    int code = enemyMonsters[0].Id;
                    AI.SelectCard(code);
                    currentDestroyCardList.Add(enemyMonsters[0]);
                    return true;
                }
            }
        }

        // avoid danger monster in grave
        if (Duel.LastChainPlayer == 1) return false;
        List<ClientCard> targets = GetDangerousCardinEnemyGrave(true);
        if (targets.Count > 0)
        {
            int code = targets[0].Id;
            if (!(Card.Location == CardLocation.SpellZone))
            {
                SelectSTPlace(null, true);
            }
            AI.SelectCard(code);
            currentDestroyCardList.Add(targets[0]);
            return true;
        }

        return false;
    }

    public bool BrandedInHighSpiritsActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated(true, false, CardType.Spell)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        } else
        {
            if (BrandedInHighSpiritsActivateCheck())
            {
                activatedCardIdList.Add(Card.Id);
                SelectSTPlace(Card, true);
                return true;
            }
        }
        return false;
    }

    public bool BrandedInHighSpiritsActivateCheck()
    {
        bool lubellionCheck = Bot.HasInHand(CardId.TheBystialLubellion) && Bot.HasInDeck(CardId.BystialSaronir) && !activatedCardIdList.Contains(CardId.TheBystialLubellion)
            && Duel.Player == 0 && (Duel.Phase <= DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra | CardLocation.Hand);

        if (CheckWhetherNegated(true, true, CardType.Spell) || activatedCardIdList.Contains(CardId.BrandedInHighSpirits) || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra | CardLocation.Hand)) return false;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.AlbionTheBrandedDragon, () => !sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)) && !lubellionCheck
                && Bot.Hand.Any(c => BrandedInHighSpiritDiscardDragonCheck(c) ) },
            {CardId.TitanikladTheAshDragon, () => !sendToGYThisTurn.Any(c => c.IsCode(CardId.TitanikladTheAshDragon)) && !lubellionCheck
                && Bot.Hand.Any(c => BrandedInHighSpiritDiscardDragonCheck(c) )
                && Bot.HasInDeck(CardId.GuidingQuemTheVirtuous, CardId.FallenOfAlbaz)},
            {CardId.GranguignolTheDuskDragon, () => Bot.Hand.Any(c => c.HasRace(CardRace.SpellCaster) && !(CheckWhetherCanSummon() && c.IsOriginalCode(CardId.GuidingQuemTheVirtuous))) },
            {CardId.RindbrummTheStrikingDragon, () => Bot.Hand.Any(c => c.HasRace(CardRace.WindBeast)
                && (!c.IsCode(CardId.TriBrigadeMercourier) || !Bot.MonsterZone.Any(c2 => c2 != null && c2.IsFaceup() && c2.IsCode(albazFusionMonster)))) }
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            if (Bot.HasInExtra(pair.Key) && pair.Value())
            {
                return true;
            }
        }
        return false;
    }

    public bool BrandedInHighSpiritDiscardDragonCheck(ClientCard card)
    {
        if (!card.HasRace(CardRace.Dragon)) return false;
        if (Duel.Player == 0 && (Duel.Phase <= DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2))
        {
            if (card.IsOriginalCode(CardId.AlbionTheShroudedDragon) && !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon)) return false;
            if (card.IsOriginalCode(CardId.TheBystialLubellion) && !activatedCardIdList.Contains(CardId.TheBystialLubellion) && Bot.HasInDeck(CardId.BystialSaronir)) return false;
        }

        return true;
    }

    public bool BrandedOpeningActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Duel.Player == 0)
        {
            if (Bot.HasInHand(CardId.AlbionTheShroudedDragon) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand) && !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon)) return false;
            bool canCallCartesia = Bot.HasInHand(CardId.BlazingCartesiaTheVirtuous) && !summoned;
            canCallCartesia |= !activatedCardIdList.Contains(CardId.FusionDeployment) && Bot.HasInHandOrInSpellZone(CardId.FusionDeployment)
                && !CheckShouldNoMoreSpSummon(CardLocation.Deck) && Bot.HasInExtra(CardId.GranguignolTheDuskDragon) && Bot.HasInDeck(CardId.BlazingCartesiaTheVirtuous);
            if (canCallCartesia) return false;
        }
        bool goal = Bot.HasInDeck(CardId.AluberTheJesterOfDespia) && !activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && DefaultCheckWhetherBotCanSearch();
        goal |= Bot.HasInDeck(CardId.GuidingQuemTheVirtuous);
        if (goal)
        {
            SelectSTPlace(Card, true);
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }

    public bool CrossoutDesignatorActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        // negate
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
        {
            int code = Util.GetLastChainCard().Id;
            int alias = Util.GetLastChainCard().Alias;
            if (alias != 0 && alias - code < 10) code = alias;
            if (code == 0) return false;
            if (DefaultCheckWhetherCardIdIsNegated(code)) return false;
            if (Bot.HasInDeck(code))
            {
                if (!(Card.Location == CardLocation.SpellZone))
                {
                    SelectSTPlace(null, true);
                }
                AI.SelectAnnounceID(code);
                return true;
            }
        }
        return false;
    }
}
