namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    public override IList<ClientCard> OnSelectFusionMaterial(IList<ClientCard> cards, int min, int max)
    {
        if (_favoriteHEROFusionTargetId == CardId.FavoriteHEROShiningFlareWingman)
        {
            List<ClientCard> priority = cards.Where(CanUseAsExtraDeckMaterial)
                .OrderBy(c => c.IsCode(CardId.FavoriteHEROFlameWingman) ? 0 :
                    c.HasType(CardType.Fusion) ? 1 : 2)
                .ThenBy(GetMaterialPriority).ToList();
            return SelectCount(priority, cards, min, max, min);
        }
        return SelectExtraDeckMaterialsWithoutMeghala(cards, min, max);
    }

    public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max)
    {
        if (sum == 0)
            return SelectExtraDeckMaterialsWithoutMeghala(cards, min, max);

        List<ClientCard> materials = cards.Where(CanUseAsExtraDeckMaterial)
            .OrderBy(GetMaterialPriority).ToList();
        return AI.FindSumSelection(materials, mandatoryCards, sum, min, max, true); // null on failure, use default at that case
    }

    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {
        return SelectExtraDeckMaterialsWithoutMeghala(cards, min, max);
    }

    public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
    {
        return SelectLinkMaterials(cards, min, max);
    }

    public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max,
        int hint, bool cancelable)
    {
        if (!_selectingGallantThiefTributes)
        {
            return null;
        }

        _selectingGallantThiefTributes = false;
        List<ClientCard> enemyTributes = cards.Where(c => c.Controller == 1)
            .OrderByDescending(IsSuitableGallantThiefTribute)
            .ThenByDescending(c => c.IsFacedown() ? 2500 : c.Attack).ToList();
        if (enemyTributes.Count < 2 && enemyTributes.Count(IsSuitableGallantThiefTribute) == 0 && cancelable)
        {
            Logger.DebugWriteLine("No suitable Gallant Thief tribute candidates; skipping summon this turn.");
            _skipGallantThiefSummonThisTurn = true;
            return new List<ClientCard>();
        }

        if (enemyTributes.Count >= max)
        {
            return enemyTributes.Take(max).ToList();
        }

        List<ClientCard> ownTributes = cards.Where(c => c.Controller == 0)
            .OrderByDescending(c => c.IsCode(CardId.TheWorldsGreatestGallantThief))
            .ThenBy(c => c.Attack).ToList();
        enemyTributes.AddRange(ownTributes);

        IList<ClientCard> selected = AI.FindTributeSelection(enemyTributes, min, max, false);
        if (selected != null)
        {
            if (selected.All(c => c.Controller == 0))
                Logger.WriteErrorLine("Failed to select enemy monsters for Gallant Thief tribute, and can't cancel summon, please check.");
            return selected;
        }

        // something went wrong
        Logger.WriteErrorLine("Failed to select ANY monster for Gallant Thief tribute, please check.");
        if (cancelable)
        {
            _skipGallantThiefSummonThisTurn = true;
            return new List<ClientCard>();
        }
        return null;
    }

    private bool CanSummonSeaSpiritNow()
    {
        if (_seaSpiritSummoned || HasEstablishedMandate() ||
            !Bot.HasInExtra(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            return false;
        }
        return Bot.GetMonsters().Count(c => IsRadiantMonster(c) && CanUseAsLinkMaterial(c) &&
            !ShouldWaitForRadiantTrigger(c)) >= 2;
    }

    private bool ShouldPrioritizeKroseaTributeOverSeaSpirit()
    {
        if (Duel.Player != 0 || Enemy.GetSpellCount() != 0 || HasRadiantSpellInHand() ||
            HasRadiantQuickPlayAvailable() ||
            _enemyDrollResolved || !Bot.HasInHand(CardId.RadiantTyphoonKrosea) ||
            WasRadiantEffectUsedThisTurn(CardId.RadiantTyphoonKrosea))
        {
            return false;
        }

        int linkableRadiantCount = Bot.GetMonsters().Count(c => IsRadiantMonster(c) &&
            CanUseAsLinkMaterial(c) && !ShouldWaitForRadiantTrigger(c));
        return linkableRadiantCount == 2 && CanUsePreferredKroseaTribute();
    }

    private bool CanUseAsExtraDeckMaterial(ClientCard card)
    {
        return card != null && !card.IsCode(CardId.RadiantTyphoonMeghala);
    }

    private bool CanUseAsLinkMaterial(ClientCard card)
    {
        if (!CanUseAsExtraDeckMaterial(card) ||
            card.IsCode(CardId.HraesvelgrTheDesperateDoomEagle, CardId.Greatfly))
        {
            return false;
        }
        if (!card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            return true;
        }

        // Preserve Marine until the deck has secured the intended Mandate
        // payoff. Once secured, do not lock it out of material use on later
        // turns merely because the turn-scoped trigger flag was reset.
        return _marineTrapPlacementResolvedThisTurn ||
            _marineMandatePayoffSecured || HasEstablishedMandate();
    }

    private IList<ClientCard> SelectExtraDeckMaterialsWithoutMeghala(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> materials = cards.Where(CanUseAsExtraDeckMaterial)
            .OrderBy(GetMaterialPriority).Take(min).ToList();
        if (materials.Count < min)
        {
            return null;
        }
        return materials;
    }

    private IList<ClientCard> SelectLinkMaterials(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> materials = cards.Where(CanUseAsLinkMaterial)
            .OrderBy(GetMaterialPriority).Take(min).ToList();
        if (materials.Count < min)
        {
            return null;
        }
        return materials;
    }

    private bool IsValuableDisruptionMonster(ClientCard card)
    {
        return card != null && card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex,
            CardId.RadiantTyphoonFonixTheGreatFlame,
            CardId.ShiinaTwinTempestsOfCelestialThunder,
            CardId.TotemBird);
    }

    private int GetMaterialPriority(ClientCard card)
    {
        if (card == null)
        {
            return 100;
        }
        if (card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            return 1000;
        }
        if (card.IsDisabled())
        {
            return 0;
        }
        if (card.IsCode(CardId.RadiantTyphoonSwen) && _usedSwenSearch)
        {
            return 1;
        }
        if (card.IsCode(CardId.RadiantTyphoonDachs) && _usedDachsSearch)
        {
            return 2;
        }
        if (card.IsCode(CardId.RadiantTyphoonKrosea) && _usedKroseaSearch)
        {
            return 3;
        }
        if (card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            bool canStillDisrupt = Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                c.Attack >= 2000);
            if (canStillDisrupt)
            {
                return 30;
            }
            if (_marineMandatePayoffSecured || HasEstablishedMandate())
            {
                return 5;
            }
        }
        if (card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex,
            CardId.RadiantTyphoonFonixTheGreatFlame,
            CardId.ShiinaTwinTempestsOfCelestialThunder,
            CardId.TotemBird))
        {
            return 30;
        }
        return 10 + Math.Max(card.Attack, card.Defense) / 1000;
    }
}
