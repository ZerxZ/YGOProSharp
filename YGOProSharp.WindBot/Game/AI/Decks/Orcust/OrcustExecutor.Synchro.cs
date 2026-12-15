namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool NeedlefiberSummonFirst()
    {
        if (!Bot.HasInExtra(CardId.BorreloadSavageDragon))
            return false;
        if (!Bot.HasInHand(CardId.JetSynchron) && !Bot.HasInDeck(CardId.JetSynchron))
            return false;

        int[] matids = new[] {
            CardId.DestrudoTheLostDragonsFrisson,
            CardId.AshBlossomJoyousSpring,
            CardId.GhostBelleHauntedMansion,
            CardId.SkyStrikerMechaHornetDronesToken,
            CardId.TrickstarCarobein,
            CardId.SkyStrikerAceKagari,
            CardId.ScrapRecycler,
            CardId.ArmageddonKnight,
            CardId.TrickstarCandina,
            CardId.OrcustHarpHorror,
            CardId.OrcustCymbalSkeleton,
            CardId.ThePhantomKnightsofAncientCloak,
            CardId.ThePhantomKnightsofSilentBoots
        };
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(matids)) >= 2)
        {
            AI.SelectMaterials(matids);
            return true;
        }
        return false;
    }

    private bool NeedlefiberSummonSecond()
    {
        var tuner = Bot.MonsterZone.GetFirstMatchingFaceupCard(card => card.IsCode(
            CardId.DestrudoTheLostDragonsFrisson, CardId.AshBlossomJoyousSpring,
            CardId.GhostBelleHauntedMansion, CardId.JetSynchron));
        if (tuner == null) return false;

        int[] priority = new[] {
            CardId.SkyStrikerMechaHornetDronesToken,
            CardId.ThePhantomKnightsofShadeBrigandine,
            CardId.SkyStrikerAceKagari,
            CardId.ScrapRecycler,
            CardId.ArmageddonKnight,
            CardId.OrcustHarpHorror,
            CardId.OrcustCymbalSkeleton,
            CardId.ThePhantomKnightsofAncientCloak,
            CardId.ThePhantomKnightsofSilentBoots
        };
        return SelectLinkPair(tuner, priority, card => card.Attack <= 1700);
    }

    private bool SelectLinkPair(ClientCard first, int[] priority, Func<ClientCard, bool> eligible)
    {
        List<ClientCard> selected = [];
        if (first != null) selected.Add(first);
        var candidates = Bot.MonsterZone.GetMatchingCards(eligible);
        foreach (int id in priority)
        {
            var next = candidates.GetFirstMatchingFaceupCard(c => c.IsCode(id));
            if (next == null || selected.Contains(next)) continue;
            selected.Add(next);
            if (selected.Count < 2) continue;
            if (Util.GetBotAvailZonesFromExtraDeck(selected) != 0)
            {
                AI.SelectMaterials(selected);
                return true;
            }
            selected.Remove(next);
        }
        return false;
    }

    private bool NeedlefiberEffect()
    {
        AI.SelectCard(CardId.JetSynchron);
        return true;
    }

    private bool ShootingRiserDragonEffect()
    {
        if (ActivateDescription != -1 && ActivateDescription != Util.GetStringId(CardId.ShootingRiserDragon, 0))
            return Duel.LastChainPlayer != 0;

        bool HasPartner(int level) => Bot.MonsterZone.IsExistingMatchingCard(
            card => card.Level == level && card.IsFaceup() && !card.IsTuner());

        if (HasPartner(3) && Bot.HasInDeck(CardId.MaxxC))
            AI.SelectCard(CardId.MaxxC);
        else if (HasPartner(4))
            AI.SelectCard(CardId.ThePhantomKnightsofAncientCloak, CardId.ThePhantomKnightsofSilentBoots,
                CardId.ScrapRecycler, CardId.OrcustCymbalSkeleton, CardId.AshBlossomJoyousSpring, CardId.GhostBelleHauntedMansion);
        else if (HasPartner(5))
            AI.SelectCard(CardId.OrcustHarpHorror, CardId.ArmageddonKnight, CardId.TrickstarCandina);
        else
            return FoolishBurialEffect();
        return true;
    }

    private bool BorreloadSavageDragonEffect()
    {
        if (Duel.CurrentChain.Count == 0) AI.SelectCard(CardId.KnightmarePhoenix, CardId.CrystronNeedlefiber);
        return true;
    }
}
