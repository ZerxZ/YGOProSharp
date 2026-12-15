namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private bool Stallio_summon()
    {
        if (!wasStallioActivated)
        {
            AI.SelectMaterials(CardId.Spinny);
            return true;
        }
        return false;
    }

    private bool Stallio_activate()
    {
        if (Card.Location != CardLocation.MonsterZone)
        {
            var target = Util.GetBestEnemyMonster(canBeTarget: true);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        wasStallioActivated = true;
        if (!wasGazelleSummonedThisTurn)
        {
            AI.SelectCard(CardId.Gazelle, CardId.Spinny);
            AI.SelectNextCard(CardId.Gazelle);
            return true;
        }

        AI.SelectCard(CardId.Gazelle);
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.JackJaguar))
            AI.SelectNextCard(CardId.JackJaguar);
        else if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Falco) && FalcoToGY(true))
            AI.SelectNextCard(CardId.Falco);
        return true;
    }
}
