namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private static readonly int[] JackJaguarTargets =
    {
        CardId.SunlightWolf,
        CardId.MirageStallio,
        CardId.HeatLeo
    };

    private static readonly int[] SalamangreatBackRow =
    {
        CardId.SalamangreatRoar,
        CardId.SalamangreatRage,
        CardId.Circle,
        CardId.Sanctuary
    };

    private bool JackJaguar_activate()
    {
        if (Card.Location != CardLocation.Grave) return false;

        if (Bot.HasInGraveyard(JackJaguarTargets))
            AI.SelectCard(JackJaguarTargets);
        else if (Bot.Graveyard.Count(c => c.IsCode(CardId.Veilynx)) >= 2)
            AI.SelectCard(CardId.Veilynx);
        else if (!Bot.HasInGraveyard(SalamangreatBackRow) && Bot.HasInMonstersZone(CardId.SunlightWolf)
            && Bot.HasInGraveyard(CardId.Gazelle) && !Bot.HasInHand(CardId.Gazelle))
            AI.SelectCard(CardId.Gazelle);
        else
            return false;

        jackJaguarActivatedThisTurn = true;
        return true;
    }

    private bool Fowl_activate() =>
        Card.Location == CardLocation.Hand && jackJaguarActivatedThisTurn && Bot.HasInMonstersZone(CardId.JackJaguar);

    private bool Spinny_activate()
    {
        if (Card.Location != CardLocation.Hand) return true;
        if (Bot.HasInGraveyard(CardId.Foxy) && !foxyActivatedThisTurn) return false;
        if (!HasOtherStarterInHand()) return false;
        if (!Bot.HasInMonstersZoneOrInGraveyard(CardId.Spinny) && Util.GetBestBotMonster(true) is { } target)
            AI.SelectCard(target);
        return true;
    }

    private bool Falco_activate()
    {
        if (falcoUsedReturnST || !falcoHitGY || !Bot.HasInGraveyard(SalamangreatBackRow)) return false;
        falcoUsedReturnST = true;
        AI.SelectCard(SalamangreatBackRow);
        return true;
    }

    private bool FalcoToGY(bool fromDeck) => Bot.HasInGraveyard(SalamangreatBackRow)
        && (fromDeck ? Bot.HasInDeck(CardId.Falco) : Bot.HasInHand(CardId.Falco));
}
