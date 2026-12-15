namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    // 狐狸与刺猬互相配合时，保留刺猬支付墓地效果的代价。
    private bool HasOtherStarterInHand() => Bot.Hand.Any(c => c.Id is CardId.JackJaguar or CardId.Fowl
        or CardId.Falco or CardId.Circle or CardId.Gazelle or CardId.FoolishBurial);

    private static readonly int[] ComboPieces =
    {
        CardId.Gazelle,
        CardId.Spinny,
        CardId.JackJaguar,
        CardId.Foxy,
        CardId.Circle,
        CardId.Falco
    };

    private bool Gazelle_activate()
    {
        wasGazelleSummonedThisTurn = true;
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Spinny))
            AI.SelectCard(CardId.Spinny);
        else if (!Bot.HasInSpellZoneOrInGraveyard(CardId.SalamangreatRoar))
            AI.SelectCard(CardId.SalamangreatRoar);
        else if (!Bot.HasInSpellZoneOrInGraveyard(CardId.SalamangreatRage))
            AI.SelectCard(CardId.SalamangreatRage);
        else if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.JackJaguar))
            AI.SelectCard(CardId.JackJaguar);
        else if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Foxy))
            AI.SelectCard(CardId.Foxy);
        else if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Falco))
            AI.SelectCard(CardId.Falco);
        return true;
    }

    private bool Foxy_activate()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (!HasOtherStarterInHand() && Bot.HasInHand(CardId.Spinny)) return false;
            AI.SelectCard(ComboPieces);
        }
        else if (!ReviveFoxy()) return false;

        foxyActivatedThisTurn = true;
        return true;
    }

    private bool ReviveFoxy()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInHand(CardId.Spinny) && !Bot.HasInGraveyard(CardId.Spinny))
            AI.SelectCard(CardId.Spinny);
        else if (FalcoToGY(false))
            AI.SelectCard(CardId.Falco);
        else
            return false;

        var target = Util.GetBestEnemySpell(onlyFaceup: true);
        foxyPopEnemySpell = target != null;
        if (target != null) AI.SelectNextCard(target);
        return true;
    }

    private int PreferredStarter()
    {
        if (!Bot.HasInHand(CardId.Gazelle)) return CardId.Gazelle;
        if (!Bot.HasInHandOrInGraveyard(CardId.Spinny)) return CardId.Spinny;
        if (!Bot.HasInHand(CardId.Foxy)) return CardId.Foxy;
        return 0;
    }

    private bool Fadydebug_activate()
    {
        int starter = PreferredStarter();
        if (starter != 0) AI.SelectCard(starter);
        return true;
    }

    private bool Circle_activate()
    {
        if (ActivateDescription != 0 && ActivateDescription != Util.GetStringId(CardId.Circle, 0)) return false;

        int target = PreferredStarter();
        if (target == 0)
            target = new[] { CardId.Fowl, CardId.JackJaguar, CardId.Falco }.FirstOrDefault(id => !Bot.HasInHand(id));
        if (target == 0) return false;
        AI.SelectOption(0);
        AI.SelectCard(target);
        return true;
    }

    private bool FoolishBurial_activate()
    {
        if (FalcoToGY(true) && Bot.HasInHandOrInGraveyard(CardId.Spinny))
        {
            AI.SelectCard(CardId.Falco);
            return true;
        }
        AI.SelectCard(CardId.Spinny, CardId.JackJaguar, CardId.Foxy);
        return true;
    }

    private bool Sanctuary_activate() => Card.Location == CardLocation.Hand;
}
