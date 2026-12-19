namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool IsRitualMonster(ClientCard card)
    {
        return card != null && card.IsCode(
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness);
    }

    private bool IsRitualRelatedCard(ClientCard card)
    {
        // Celtic Mystic's draw-three effect requires the hand to contain
        // a card whose text mentions Light and Darkness Ritual. This is
        // the complete set of such cards in this deck, not merely the
        // cards that can search or set the Ritual Spell.
        return card != null && card.IsCode(
            CardId.SkullArchfiendOfChaos,
            CardId.MindShuffle,
            CardId.LightAndDarknessRitual,
            CardId.MagicianOfDarkChaosBlackChaos,
            CardId.CelticMystic,
            CardId.BlackLusterSoldierSoldierOfLightAndDarkness,
            CardId.SpellShatteringSword,
            CardId.Griffoh,
            CardId.BlackSkullDragonTheArchfiendDragonOfUnity,
            CardId.BlackChaos);
    }

    private int GetRitualMonsterPriority(ClientCard card)
    {
        if (card.IsCode(CardId.MagicianOfDarkChaosBlackChaos))
            return 0;
        if (card.IsCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness))
            return 1;
        return 2;
    }

    private int GetRitualMaterialPriority(ClientCard card)
    {
        if (IsGraveCard(card))
        {
            if (HasKnownCardType(card, CardType.Fusion))
                return 30;
            if (card.IsCode(CardId.Griffoh))
                return 0;
            if (card.IsCode(CardId.BlackChaos))
                return 1;
            return 2;
        }

        if (card.IsCode(CardId.Griffoh))
            return 10;
        if (card.IsCode(CardId.BlackChaos))
            return 11;
        if (card.IsCode(CardId.CelticMystic))
            return 20;
        if (card.IsCode(CardId.FallenOfTheWhiteDragon))
            return 21;
        if (card.IsCode(CardId.AshBlossomJoyousSpring,
            CardId.MaxxC, CardId.DrollLockBird, CardId.MulcharmyPurulia))
            return 23;
        if (card.IsCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness))
            return 30;
        return 25;
    }

    private int GetRitualTributePriority(ClientCard card)
    {
        // Light and Darkness Ritual can banish monsters from the Graveyard
        // instead of releasing cards from the hand/field. Preserve those
        // resources by placing non-Fusion Graveyard monsters first.
        if (IsGraveCard(card))
        {
            if (HasKnownCardType(card, CardType.Fusion))
                return 30;
            if (card.IsCode(CardId.Griffoh))
                return 0;
            if (card.IsCode(CardId.BlackChaos))
                return 1;
            return 2;
        }

        // If the special one-card Kuriboh route was not legal, its normal
        // material value is still better than spending most hand cards.
        if (card.IsCode(CardId.Griffoh))
            return 10;
        if (card.IsCode(CardId.BlackChaos))
            return 11;
        if (card.IsCode(CardId.CelticMystic))
            return 20;
        if (card.IsCode(CardId.FallenOfTheWhiteDragon))
            return 21;
        if (card.IsCode(CardId.AshBlossomJoyousSpring,
            CardId.MaxxC, CardId.DrollLockBird, CardId.MulcharmyPurulia))
            return 23;
        return 25;
    }

    private bool IsGraveMonster(ClientCard card)
    {
        return card != null && HasKnownCardType(card, CardType.Monster) &&
            (((int)card.Location & (int)CardLocation.Grave) != 0);
    }

    private bool HasKnownCardType(ClientCard card, CardType type)
    {
        return card != null && (card.HasType(type) ||
            card.Data != null && card.Data.HasType(type));
    }

    private bool IsGraveCard(ClientCard card)
    {
        return card != null &&
            (((int)card.Location & (int)CardLocation.Grave) != 0);
    }

    private bool IsAllowedRitualMaterial(ClientCard card)
    {
        return card != null && !card.IsCode(CardId.SkullArchfiendOfChaos);
    }

    private bool IsPreferredGraveRitualMaterial(ClientCard card)
    {
        return IsAllowedRitualMaterial(card) && IsGraveCard(card) &&
            !HasKnownCardType(card, CardType.Fusion);
    }

    private bool CanUseOnlyGraveyardMaterials(IList<ClientCard> mandatoryCards)
    {
        return mandatoryCards == null || mandatoryCards.All(IsGraveCard);
    }

    private IList<ClientCard> SelectGraveyardRitualSumSelection(
        IList<ClientCard> cards, IList<ClientCard> mandatoryCards, int sum,
        int min, int max, bool exactEqual)
    {
        if (!CanUseOnlyGraveyardMaterials(mandatoryCards))
            return null;

        List<ClientCard> graveCards = cards
            .Where(IsPreferredGraveRitualMaterial)
            .OrderBy(GetRitualMaterialPriority).ToList();
        if (graveCards.Count == 0)
            return null;

        return AI.FindSumSelection(graveCards, mandatoryCards, sum, min, max,
            exactEqual);
    }

    private IList<ClientCard> SelectGraveyardRitualTribute(
        IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> graveCards = cards
            .Where(IsPreferredGraveRitualMaterial)
            .OrderBy(GetRitualTributePriority).ToList();
        if (graveCards.Count == 0)
            return null;

        return AI.FindTributeSelection(graveCards, min, max);
    }

    private IList<ClientCard> SelectGriffohAsFullRitualMaterial(
        IList<ClientCard> cards, int min, int max)
    {
        ClientCard griffoh = cards.FirstOrDefault(c => c != null &&
            c.IsCode(CardId.Griffoh) && IsGraveCard(c));
        if (griffoh == null)
            return null;

        // SelectTribute encodes the ordinary one-card value in OpParam1
        // and the replacement value in OpParam2. Kuriboh Guardian can
        // represent both values, so keep both branches available to the
        // local validator. The response only contains the candidate
        // index; the server still applies the card script's real value.
        griffoh.OpParam1 = 1;
        griffoh.OpParam2 = 8;
        return new List<ClientCard> { griffoh };
    }

    private IList<ClientCard> SelectGriffohAsFullRitualMaterial(
        IList<ClientCard> cards, IList<ClientCard> mandatoryCards, int sum,
        int min, int max)
    {
        if (min > 1 || max < 1)
            return null;

        // Depending on the script/core combination, the same replacement
        // may arrive as a sum of 8 or as the ordinary one-card value 1.
        // Both are valid representations of Kuriboh Guardian here.
        if (sum != 0 && sum != 1 && sum != 8)
            return null;

        ClientCard mandatoryGriffoh = mandatoryCards == null ? null :
            mandatoryCards.FirstOrDefault(c => c != null &&
                c.IsCode(CardId.Griffoh) && IsGraveCard(c));
        if (mandatoryGriffoh != null)
        {
            mandatoryGriffoh.OpParam1 = 1;
            mandatoryGriffoh.OpParam2 = 8;
            return new List<ClientCard>();
        }

        if (mandatoryCards != null && mandatoryCards.Count > 0)
            return null;

        ClientCard griffoh = cards.FirstOrDefault(c => c != null &&
            c.IsCode(CardId.Griffoh) && IsGraveCard(c));
        if (griffoh == null)
            return null;

        griffoh.OpParam1 = 1;
        griffoh.OpParam2 = 8;
        return new List<ClientCard> { griffoh };
    }

    private bool IsExtraDeckMonster(int cardId)
    {
        NamedCard card = CardDatabase.Get(cardId);
        return card != null && card.IsExtraCard();
    }
}
