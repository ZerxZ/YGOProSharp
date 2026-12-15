namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool FoolishBurialFirst()
    {
        if (!Bot.HasInHand(CardId.RiteofAramesia) && !Bot.HasInHandOrInGraveyard(CardId.AquamancerOfTheSanctuary) && !Bot.HasInMonstersZone(CardId.BraveToken))
        {
            AI.SelectCard(CardId.AquamancerOfTheSanctuary);
            return true;
        }
        return false;
    }

    private bool FoolishBurialEffect()
    {
        if (FusionDestinyUsed)
            return false;

        if (!NeedMonster())
            return false;

        AI.SelectCard(new[] {
            CardId.MechaPhantomBeastOLion
        });
        return true;
    }

    private bool MonsterRebornEffect()
    {
        if (Bot.HasInGraveyard(CardId.BaronessDeFleur))
        {
            AI.SelectCard(CardId.BaronessDeFleur);
            return true;
        }
        else if (Bot.HasInGraveyard(CardId.WanderingGryphonRider))
        {
            AI.SelectCard(CardId.WanderingGryphonRider);
            return true;
        }
        else
        {
            if (!NeedMonster())
                return false;

            AI.SelectCard(new[] {
                CardId.Sangan,
                CardId.MechaPhantomBeastOLion,
                CardId.CrusadiaArboria,
                CardId.AshBlossomJoyousSpring
            });
            return true;
        }
    }
}
