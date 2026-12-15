namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool MetalfoesFusionEffect()
    {
        return Card.Location == CardLocation.Grave;
    }

    private bool SolarRechargeEffect()
    {
        if (!ShouldMillCards() || DefaultSpellWillBeNegated())
            return false;

        List<ClientCard> discards = GetDiscardPriority(true);
        if (discards.Count == 0) return false;
        AI.SelectCard(discards);
        return true;
    }

    private bool ChargeOfTheLightBrigadeEffect()
    {
        if (!ShouldMillCards() || DefaultSpellWillBeNegated())
            return false;

        List<int> priority = new List<int>();
        if (Enemy.GetSpellCount() > 0)
            priority.Add(CardId.Lyla);
        if (HasLuminaReviveTarget() &&
            Bot.Hand.Any(card => card != null && !card.Equals(Card)))
        {
            priority.Add(CardId.Lumina);
        }
        if (!Bot.HasInHandOrHasInMonstersZone(CardId.Raiden))
            priority.Add(CardId.Raiden);
        priority.Add(CardId.Lumina);
        priority.Add(CardId.Raiden);
        priority.Add(CardId.Lyla);
        priority.Add(CardId.Minerva);
        priority.Add(CardId.Garoth);
        priority.Add(CardId.Ryko);

        AI.SelectCard(priority);
        return true;
    }

    private bool ReinforcementOfTheArmyEffect()
    {
        if (DefaultSpellWillBeNegated())
            return false;
        if (HasGoblindberghTarget() && !Bot.HasInHand(CardId.Goblindbergh))
            AI.SelectCard(CardId.Goblindbergh, CardId.Raiden, CardId.Garoth);
        else
            AI.SelectCard(CardId.Raiden, CardId.Goblindbergh, CardId.Garoth);
        return true;
    }
}
