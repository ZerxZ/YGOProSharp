namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        List<ClientCard> cards = Bot.ExtraDeck.Where(card => card != null && card.Id == CardId.PredaplantDragostapelia).ToList();
        if (dragostapeliaCard == null && cards.Count > 0) dragostapeliaCard = cards.FirstOrDefault();
        if (!shufflePriorities.Contains(disruptionTargets[0])) shufflePriorities.AddRange(disruptionTargets);
        if (!banishPriorities.Contains(disruptionTargets[0])) banishPriorities.AddRange(disruptionTargets);
        if (dragostapeliaCard != null && (dragostapeliaCard.Location != CardLocation.MonsterZone || dragostapeliaCard.IsFacedown()))
            dragostapeliaTargets.Clear();
        List<ClientCard> temp = new List<ClientCard>(dragostapeliaTargets);
        foreach (var card in temp)
        {
            if (card == null || card.Location != CardLocation.MonsterZone || card.IsFacedown()) dragostapeliaTargets.Remove(card);
        }
        activate_TearlamentsScheiren_1 = false;
        activate_TearlamentsScheiren_2 = false;
        activate_TearlamentsReinoheart_1 = false;
        activate_TearlamentsReinoheart_2 = false;
        activate_TearlamentsHavnis_1 = false;
        activate_TearlamentsHavnis_2 = false;
        activate_TearlamentsMerrli_1 = false;
        activate_TearlamentsMerrli_2 = false;
        activate_PrimevalPlanetPerlereino_1 = false;
        activate_PrimevalPlanetPerlereino_2 = false;

        activate_TearlamentsKitkallos_1 = false;
        activate_TearlamentsKitkallos_2 = false;
        activate_TearlamentsKitkallos_3 = false;
        activate_TearlamentsScream_1 = false;
        activate_TearlamentsScream_2 = false;
        activate_TearlamentsSulliek_2 = false;
        activate_TearlamentsKaleidoHeart_1 = false;
        activate_TearlamentsKaleidoHeart_2 = false;
        activate_AgidotheAncientSentinel_2 = false;
        activate_KelbektheAncientVanguard_2 = false;
        activate_Eva = false;
        activate_DivineroftheHerald = false;
        summoned = false;
        specialSummonedUnderWinda = false;
        summon_SprightElf = false;
        summonedKitkallos = false;
        base.OnNewTurn();
    }

    public override void OnSelectChain(IList<ClientCard> cards)
    {
        if (chainCandidates.Count <= 0 && cards.Count > 0)
        {
            chainCandidates = new List<ClientCard>(cards);
        }
        base.OnSelectChain(cards);
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (!fusionChainStarted)
        {
            remainCards.Clear();
            BeginFusionChain();
        }
        base.OnChaining(player, card);
    }

    private void BeginFusionChain()
    {
        fusionChainStarted = true;
        fusionExtra = Bot.ExtraDeck.Where(fcard => fcard != null).ToList();
        fusionMaterial = GetZoneCards(CardLocation.MonsterZone, Bot).Where(mcard => mcard != null && mcard.IsFaceup()).ToList();
        fusionMaterial.AddRange(GetZoneCards(CardLocation.Hand | CardLocation.Grave, Bot));
    }

    public override void OnChainEnd()
    {
        remainCards.Clear();
        fusionExtra.Clear();
        fusionMaterial.Clear();
        chainCandidates.Clear();
        tgcard = null;
        reservedMillTarget = null;
        foreach (var plan in fusionPlans) plan.Reset();
        fusionChainStarted = false;
        base.OnChainEnd();
    }
}
