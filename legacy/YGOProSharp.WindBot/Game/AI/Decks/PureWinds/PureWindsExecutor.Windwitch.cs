namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool WindwitchIceBelleff()
    {
        if (Enemy.HasInMonstersZone(CardId.ElShaddollWinda)) return false;
        if (glassBellUsed && !Bot.HasInHand(CardId.WindwitchSnowBell)) return false;

        if (Bot.HasInDeck(CardId.WindwitchGlassBell))
        {
            AI.SelectCard(CardId.WindwitchGlassBell);
        }
        else if (Bot.HasInHand(CardId.WindwitchGlassBell))
        {
            AI.SelectCard(CardId.WindwitchSnowBell);
        }
        AI.GetSelectedPosition();
        if (Card.Location == CardLocation.Hand)
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            AI.SelectPosition(CardPosition.FaceUpDefence);
        }
        return true;
    }

    private bool WindwitchGlassBelleff()
    {
        bool needSnowBell = !Bot.HasInHand(CardId.WindwitchSnowBell) &&
            (Bot.HasInHandOrHasInMonstersZone(CardId.WindwitchIceBell) ||
             Bot.HasInHandOrHasInMonstersZone(CardId.SpeedroidTaketomborg) ||
             Bot.HasInMonstersZone(CardId.PilicaDescendantOfGusto));
        AI.SelectCard(needSnowBell ? CardId.WindwitchSnowBell : CardId.WindwitchIceBell);
        glassBellUsed = true;
        return true;
    }

    private bool WindwitchSnowBellsp()
    {
        if ((Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon) ||
            Bot.HasInMonstersZone(CardId.DaigustoSphreez) ||
            Bot.HasInMonstersZone(CardId.MistWurm)) &&
            (Util.GetBotAvailZonesFromExtraDeck() == 0))
            return false;
        if (Bot.HasInMonstersZone(LevelThreeMonsters) &&
            Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
            Bot.HasInMonstersZone(LevelOneTuners))
            return false;
        if ((Bot.HasInMonstersZone(CardId.ClearWingSynchroDragon) ||
            Bot.HasInMonstersZone(CardId.WindwitchWinterBell)) &&
            Bot.HasInMonstersZone(CardId.WindwitchSnowBell) &&
            (Util.GetBotAvailZonesFromExtraDeck() == 0))
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool WindwitchGlassBellsummonfirst()
    {
        if (Bot.HasInHand(CardId.PilicaDescendantOfGusto) &&
            (Bot.HasInGraveyard(CardId.GustoGulldo) ||
            Bot.HasInGraveyard(CardId.GustoEgul) ||
            Bot.HasInGraveyard(CardId.WindwitchGlassBell) ||
            Bot.HasInGraveyard(CardId.SpeedroidRedEyedDice)))
        {
            return false;
        }
        return PlanNormalSummon(!Bot.HasInMonstersZone(CardId.DaigustoSphreez) && !Bot.HasInHand(CardId.WindwitchIceBell));
    }

    private bool WindwitchGlassBellsummon()
    {
        if (!crystalWingSummonedWithSnowBell && Bot.HasInGraveyard(CardId.WindwitchGlassBell))
            return false;
        return PlanNormalSummon(Bot.HasInMonstersZone(CardId.WindwitchIceBell) && !Bot.HasInMonstersZone(CardId.WindwitchGlassBell));
    }
}
