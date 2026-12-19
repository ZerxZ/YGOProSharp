namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    /// <summary>
    /// Select spell cost for Witchcraft.
    /// </summary>
    public void SelectDiscardSpell()
    {
        int streets = Bot.SpellZone.GetMatchingCardsCount(c => c.IsFaceup() && c.Id == CardId.WitchcrafterBystreet);
        if (Bot.HasInHand(CardId.MagiciansRestage) && Bot.GetCardCountInDeck(new[] { CardId.MagiciansLeftHand, CardId.MagicianRightHand }) > 0)
            AI.SelectCard(CardId.MagiciansRestage);
        else if (Bot.HasInHand(CardId.MetalfoesFusion))
            AI.SelectCard(CardId.MetalfoesFusion);
        else if (!ActivatedCards.Contains(CardId.Scroll) && Bot.SpellZone.GetCardCount(CardId.Scroll) > 0)
            UseContinuousSpellAsCost(CardId.Scroll);
        else if (!ActivatedCards.Contains(CardId.WitchcrafterBystreet) && streets >= 2)
            UseContinuousSpellAsCost(CardId.WitchcrafterBystreet);
        else if (Bot.Hand.GetMatchingCardsCount(c => c.IsSpell() && c.HasSetcode(Witchcraft_setcode)) > 0)
            SelectWitchcrafterSpellCost();
        else if (Bot.HasInHand(CardId.PotofExtravagance) && Bot.ExtraDeck.Count < 6)
            AI.SelectCard(CardId.PotofExtravagance);
        else if (streets >= 1)
            UseContinuousSpellAsCost(CardId.WitchcrafterBystreet);
        else
            AI.SelectCard(CardId.ThatGrassLooksGreener, _CardId.LightningStorm, CardId.PotofExtravagance,
                CardId.MagiciansLeftHand, CardId.MagicianRightHand, _CardId.CrossoutDesignator, _CardId.CalledByTheGrave);
    }

    private void UseContinuousSpellAsCost(int id)
    {
        AI.SelectCard(Bot.SpellZone.GetFirstMatchingFaceupCard(c => c.Id == id));
        ActivatedCards.Add(id);
    }

    private void SelectWitchcrafterSpellCost()
    {
        int[] costs = [CardId.Scroll, CardId.WitchcrafterBystreet, CardId.Collaboration, CardId.Unveiling, CardId.Draping,
            Duel.Player == 1 ? CardId.Creation : CardId.Holiday, Duel.Player == 1 ? CardId.Holiday : CardId.Creation];
        foreach (int id in costs)
        {
            var targets = Bot.Hand.GetMatchingCards(c => c.Id == id);
            if (targets.Count == 0) continue;
            AI.SelectCard(targets);
            return;
        }
        AI.SelectCard(CardId.Scroll, CardId.WitchcrafterBystreet);
    }

    /// <summary>
    /// For normal spells activate
    /// </summary>
    public bool SpellsActivate()
    {
        if (SpellNegatable()) return false;
        if (CheckDiscardableSpellCount() <= 1) return false;
        if ((Card.Id == CardId.ThatGrassLooksGreener || Card.Id == CardId.Reasoning)
            && (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) || DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck))) return false;
        if (Card.Id == CardId.Reasoning && CheckShouldNoMoreSpSummon(CardLocation.Deck)) return false;
        if (Card.Id == CardId.MagiciansLeftHand || Card.Id == CardId.MagicianRightHand)
        {
            if (Bot.MonsterZone.GetFirstMatchingCard(card => card.HasRace(CardRace.SpellCaster)) == null
                && (summoned || Bot.Hand.GetFirstMatchingCard(card => card.HasRace(CardRace.SpellCaster) && card.Level <= 4) == null))
            {
                return false;
            }
        }
        SelectSTPlace(Card, true);
        return true;
    }

    /// <summary>
    /// For normal spells activate without cost
    /// </summary>
    public bool SpellsActivateNoCost()
    {
        if (SpellNegatable()) return false;
        if ((Card.Id == CardId.ThatGrassLooksGreener || Card.Id == CardId.Reasoning)
            && (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) || DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck))) return false;
        if (Card.Id == CardId.Reasoning && CheckShouldNoMoreSpSummon(CardLocation.Deck)) return false;
        if (Card.Id == CardId.MagiciansLeftHand || Card.Id == CardId.MagicianRightHand)
        {
            if (Bot.MonsterZone.GetFirstMatchingCard(card => card.HasRace(CardRace.SpellCaster)) == null
                && (summoned || Bot.Hand.GetFirstMatchingCard(card => card.HasRace(CardRace.SpellCaster) && card.Level <= 4) == null))
            {
                return false;
            }
        }
        SelectSTPlace(Card, true);
        return true;
    }

    /// <summary>
    /// Check wheter have enough counter to care for important spells. if not, delay it.
    /// </summary>
    public bool SpellsActivatewithCounter()
    {
        if (SpellNegatable()) return false;
        if ((Card.Id == CardId.ThatGrassLooksGreener || Card.Id == CardId.Reasoning)
            && (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck) || DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck))) return false;
        if (Card.Id == CardId.Reasoning && CheckShouldNoMoreSpSummon(CardLocation.Deck)) return false;
        int[] counter_cards = { CardId.PSYGamma, _CardId.CalledByTheGrave, _CardId.CrossoutDesignator };
        int count = Bot.Hand.GetMatchingCardsCount(card => counter_cards.Contains(card.Id));
        count += Bot.SpellZone.GetMatchingCardsCount(card => counter_cards.Contains(card.Id));
        if (count > 0 || Bot.Hand.GetCardCount(Card.Id) >= 2)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return WindBotRuntime.Random.Next(2) > 0;
    }
}
