namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool WanderingGryphonRiderCounter()
    {
        if (Card.Location == CardLocation.Hand)
            return false;
        return Duel.LastChainPlayer == 1;
    }

    private static readonly int[] CrossoutTargets =
    [
        CardId.AquamancerOfTheSanctuary,
        CardId.Sangan,
        CardId.AshBlossomJoyousSpring,
        CardId.MaxxC,
        CardId.EffectVeiler,
        CardId.RiteofAramesia,
        CardId.HarpiesFeatherDuster,
        CardId.FusionDestiny,
        CardId.FoolishBurial,
        CardId.MonsterReborn,
        CardId.CalledByTheGrave,
        CardId.CrossoutDesignator,
        CardId.InfiniteImpermanence
    ];

    private bool CrossoutDesignatorEffect()
    {
        if (Duel.LastChainPlayer != 1 || Util.GetLastChainCard() is not { } last)
            return false;
        int id = CrossoutTargets.FirstOrDefault(code => last.IsCode(code) && Bot.HasInDeck(code));
        if (id == 0)
            return false;
        AI.SelectAnnounceID(id);
        return true;
    }

    private bool TrapSet()
    {
        AI.SelectPlace(Zones.z0 + Zones.z1 + Zones.z3 + Zones.z4);
        return true;
    }

    private bool SetForCelestial()
    {
        return !FusionDestinyUsed && Bot.HasInGraveyard(CardId.DestinyHeroCelestial) && Bot.HasInGraveyard(CardId.DestinyHeroDasher) && TrapSet();
    }

    private bool MonsterRepos()
    {
        if (Card.IsFacedown())
            return true;
        return DefaultMonsterRepos();
    }
}
