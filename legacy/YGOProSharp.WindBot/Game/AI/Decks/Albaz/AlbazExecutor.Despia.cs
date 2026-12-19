namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public bool TriBrigadeMercourierActivate()
    {
        // negate
        if (Card.Location == CardLocation.Hand || Card.Location == CardLocation.MonsterZone)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster) || !CheckLastChainShouldNegated()) return false;
            if (Util.GetLastChainCard().Location == CardLocation.MonsterZone) currentNegateCardList.Add(Util.GetLastChainCard());
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        // search
        if (Card.Location == CardLocation.Removed)
        {
            return false;
        }
        return false;
    }

    public bool TriBrigadeMercourierActivateForSearch()
    {
        // negate
        if (Card.Location == CardLocation.Hand || Card.Location == CardLocation.MonsterZone)
        {
            return false;
        }
        // search
        if (Card.Location == CardLocation.Removed)
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }
        return false;
    }

    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (Util.GetLastChainCard().IsCode(_CardId.MaxxC)) return false;
        if (DefaultAshBlossomAndJoyousSpring())
        {
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard.Location == CardLocation.MonsterZone || lastChainCard.Location == CardLocation.SpellZone) currentNegateCardList.Add(Util.GetLastChainCard());
            return true;
        }
        return false;
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated(true) || Duel.LastChainPlayer == 0) return false;
        return DefaultMaxxC();
    }

    public bool DespianTragedyActivate()
    {
        // search
        if (ActivateDescription != Util.GetStringId(Card.Id, 1))
        {
            if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        // set
        else {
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
                {CardId.BrandedInHighSpirits, BrandedInHighSpiritsActivateCheck},
                {CardId.BrandedInRed, () => BrandedInRedActivateCheck() != null },
                {CardId.BrandedInWhite, BrandedInWhiteActivateCheck },
                {CardId.BrightestBlazingBrandedKing, () => Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(albazFusionMonster)) },
                {CardId.BrandedOpening, () => Bot.Hand.Count > 2 && !activatedCardIdList.Contains(CardId.BrandedOpening) }
            };
            foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
            {
                ClientCard target = Bot.Graveyard.FirstOrDefault(card => card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    activatedCardIdList.Add(Card.Id);
                    AI.SelectCard(target);
                    SelectSTPlace(target, true);
                    return true;
                }
            }
        }
        return false;
    }

    public bool DespianTragedySet()
    {
        if (Bot.Graveyard.Any(c => c != null && c.HasType(CardType.Spell | CardType.Trap) && c.HasSetcode(SetcodeBranded)))
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool NadirServantActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell) || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra)) return false;
        bool checkResult = NadirServantActivateCheck(null, false, out _);
        if (checkResult)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool NadirServantActivateCheck(IList<ClientCard> cards, bool force, out ClientCard target)
    {
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {CardId.AlbionTheBrandedDragon, () => !sendToGYThisTurn.Any(c => c.IsCode(CardId.AlbionTheBrandedDragon)) },
            {CardId.DespianLuluwalilith, () => Bot.HasInDeck(CardId.BlazingCartesiaTheVirtuous, CardId.GuidingQuemTheVirtuous) },
            {CardId.TitanikladTheAshDragon, () => Bot.HasInDeck(CardId.GuidingQuemTheVirtuous) },
            {CardId.SprindTheIrondashDragon, () => Bot.HasInDeck(CardId.SpringansKitt) },
            {CardId.RindbrummTheStrikingDragon, () => Bot.Graveyard.Any(c => c != null && c.IsOriginalCode(CardId.FallenOfAlbaz)) },
            {CardId.AlbaLenatusTheAbyssDragon, () => force && Bot.HasInDeck(CardId.FusionDeployment, CardId.BrandedFusion) },
            {CardId.GranguignolTheDuskDragon, () => force},
        };

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            if (cards == null)
            {
                if (Bot.HasInExtra(pair.Key) && pair.Value())
                {
                    target = null;
                    return true;
                }
            } else
            {
                ClientCard tg = cards.FirstOrDefault(c => c.IsOriginalCode(pair.Key));
                if (tg != null && pair.Value())
                {
                    target = tg;
                    return true;
                }
            }
        }

        target = null;
        return false;
    }

    public bool FusionDeploymentActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (FusionDeploymentSpSummonTarget() > 0 && !Bot.HasInHand(CardId.BrandedLost))
        {
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }

    public int FusionDeploymentSpSummonTarget()
    {
        if (Bot.HasInDeck(CardId.FallenOfAlbaz) && CheckAlbazFusion(Card) && GetProblematicEnemyMonster(0, false, false, CardType.Monster) != null)
        {
            return CardId.FallenOfAlbaz;
        }
        if (Bot.HasInDeck(CardId.BlazingCartesiaTheVirtuous) && Bot.HasInExtra(CardId.GranguignolTheDuskDragon))
        {
            if (Bot.Hand.Any(c => c.IsMonster() && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark))
                || Bot.GetMonsters().Any(c => c.IsMonster() && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark) && !c.IsCode(cannotBeFusionMaterialIdList)))
            {
                return CardId.BlazingCartesiaTheVirtuous;
            }
        }
        if (Bot.HasInDeck(CardId.FallenOfAlbaz) && CheckAlbazFusion(Card))
        {
            return CardId.FallenOfAlbaz;
        }
        return 0;
    }
}
