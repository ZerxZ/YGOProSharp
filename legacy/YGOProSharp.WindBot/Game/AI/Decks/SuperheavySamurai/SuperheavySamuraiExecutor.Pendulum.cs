namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    public override IList<ClientCard> OnSelectPendulumSummon(IList<ClientCard> cards, int min, int max)
    {
        var samurai = cards.Where(card => card != null && card.HasSetcode(SamuraiSetcode)).ToList();
        var levelFour = samurai.Where(card => card.Level == 4).ToList();
        return Util.CheckSelectCount(levelFour.Count >= 2 ? levelFour : samurai, cards, min, max);
    }

    private bool Psummon()
    {
        if (Card.Location != CardLocation.SpellZone || !Bot.Hand.Any(IsPendulumCandidate)) return false;
        turn.PendulumSummoned = true;
        return true;
    }

    private bool WakaushiFunction() =>
        Card.Location == CardLocation.Hand && !Bot.HasInMonstersZone(CardId.Wakaushi) && HasFreeScale();

    private bool HasFreeScale()
    {
        var left = Util.GetPZone(0, 0);
        var right = Util.GetPZone(0, 1);
        if (left == null) return right == null || right.RScale != Card.LScale;
        return right == null && left.LScale != Card.RScale;
    }

    private bool WakaushiEffectFunction()
    {
        if (Card.Location == CardLocation.SpellZone)
        {
            AI.SelectCard(CardId.Benkei);
            turn.WakaushiUsed = true;
            return true;
        }
        return false;
    }

    private bool BenkeiFunction() =>
        Card.Location == CardLocation.Hand && !Bot.HasInSpellZone(CardId.Benkei)
        && (Bot.Hand.Count(card => card?.Id == CardId.Benkei) >= 2 || Bot.HasInGraveyardOrInBanished(CardId.Benkei)
            || Bot.HasInExtra(CardId.Benkei));

    private bool BenkeiEffectFunction()
    {
        if (Card.Location != CardLocation.SpellZone) return false;
        bool needSoulpiercer = !Bot.HasInHandOrInSpellZone(CardId.Soulpiercer)
            && !Bot.HasInMonstersZone(CardId.Soulpiercer)
            && (!Bot.HasInMonstersZone(CardId.Scarecrow) || turn.SoulpeacemakerUsed);
        SelectEquipment(needSoulpiercer);
        turn.BenkeiUsed = true;
        return true;
    }

    private bool WakaushiReturnPFunction() =>
        (Card.Location is CardLocation.Extra or CardLocation.Removed) && HasFreeScale();
}
