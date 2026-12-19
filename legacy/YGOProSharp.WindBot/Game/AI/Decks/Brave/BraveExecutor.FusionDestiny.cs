namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool PhoenixNotAvail()
    {
        return Bot.LifePoints <= 2000 || !Bot.HasInDeck(CardId.FusionDestiny) || Bot.HasInHand(CardId.FusionDestiny)
            || !Bot.HasInExtra(CardId.PredaplantVerteAnaconda) || !Bot.HasInExtra(CardId.DestinyHeroDestroyPhoenixEnforcer)
            || (!Bot.HasInDeck(CardId.DestinyHeroCelestial) && !Bot.HasInHand(CardId.DestinyHeroCelestial))
            || (!Bot.HasInDeck(CardId.DestinyHeroDasher) && !Bot.HasInHand(CardId.DestinyHeroDasher));
    }

    private bool PredaplantVerteAnacondaSummon()
    {
        if (PhoenixNotAvail())
            return false;

        List<int> materials = new List<int>{
            _CardId.GamecieltheSeaTurtleKaiju,
            CardId.AquamancerOfTheSanctuary,
            CardId.Sangan,
            CardId.SalamangreatAlmiraj,
            CardId.LinkSpider,
            CardId.NemesesCorridor,
            CardId.DestinyHeroCelestial,
            CardId.DestinyHeroDasher,
            CardId.CrusadiaArboria,
            CardId.AshBlossomJoyousSpring,
            CardId.MechaPhantomBeastOLion,
            CardId.MaxxC,
            CardId.JetSynchron,
            CardId.EffectVeiler,
            CardId.CrystronHalqifibrax,
            CardId.TGHyperLibrarian
        };
        if (!Bot.HasInMonstersZone(CardId.BraveToken) || !Bot.HasInMonstersZone(CardId.WanderingGryphonRider))
        {
            materials.Add(CardId.WanderingGryphonRider);
        }
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials)) >= 2)
        {
            AI.SelectMaterials(materials);
            return true;
        }
        return false;
    }

    private bool PredaplantVerteAnacondaEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.PredaplantVerteAnaconda, 0))
            return false;
        if (Bot.LifePoints <= 2000) return false;
        FusionDestinyUsed = true;
        AI.SelectCard(CardId.FusionDestiny);
        AI.SelectMaterials(CardLocation.Deck);
        return true;
    }

    private bool FusionDestinyEffect()
    {
        FusionDestinyUsed = true;
        return true;
    }

    private bool DestinyHeroDasherEffect()
    {
        return Bot.Hand.Count(card => card.IsMonster()) > 1;
    }

    private bool DestinyHeroCelestialEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (!Bot.HasInGraveyard(CardId.DestinyHeroDasher))
            return false;
        AI.SelectCard(CardId.DestinyHeroDasher);
        return true;
    }
}
