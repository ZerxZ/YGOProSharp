namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private IList<int> GetHandCost()
    {
        List<int> result = new List<int> { };
        if (Bot.HasInMonstersZone(CardId.BraveToken))
            result.Add(CardId.DracobackTheDragonSteed);
        void PreferDuplicates(params int[] codes)
        {
            result.AddRange(codes.Where(code => Bot.Hand.Count(c => c.IsCode(code)) >= 2));
        }

        PreferDuplicates(CardId.FusionDestiny, CardId.Sangan, CardId.RiteofAramesia, CardId.AquamancerOfTheSanctuary);
        if (Bot.HasInGraveyardOrInBanished(CardId.DestinyHeroCelestial) || !Bot.HasInExtra(CardId.DestinyHeroDestroyPhoenixEnforcer))
            result.Add(CardId.DestinyHeroDasher);
        if (Bot.HasInGraveyardOrInBanished(CardId.DestinyHeroDasher) || !Bot.HasInExtra(CardId.DestinyHeroDestroyPhoenixEnforcer))
            result.Add(CardId.DestinyHeroCelestial);
        PreferDuplicates(CardId.AshBlossomJoyousSpring, CardId.CrossoutDesignator);
        if (Bot.HasInHand(result))
            return result;
        result.AddRange(new int[]{
            CardId.HarpiesFeatherDuster,
            CardId.MechaPhantomBeastOLion,
            CardId.Sangan,
            CardId.AshBlossomJoyousSpring,
            CardId.MaxxC,
            CardId.EffectVeiler,
            CardId.CrossoutDesignator,
            CardId.CalledByTheGrave,
            CardId.RiteofAramesia,
            CardId.AquamancerOfTheSanctuary,
            CardId.InfiniteImpermanence,
            CardId.SolemnStrike
        });
        return result;
    }
}
