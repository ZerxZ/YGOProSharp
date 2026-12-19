namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool TearlamentsScheirenEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return FusionEffect(CardId.TearlamentsScheiren);
        }
        else
        {
            if (AllActivated() && (!Bot.GetMonsters().Any(card => card != null && card.IsFaceup() && card.Level == 4) || !Bot.HasInExtra(CardId.AbyssDweller))) return false;
            activate_TearlamentsScheiren_1 = true;
            SetSpSummon();
            return true;
        }
    }

    private bool TearlamentsMerrliEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (AllActivated()) return false;
            activate_TearlamentsMerrli_1 = true;
            return true;
        }
        else
        {
            return FusionEffect(CardId.TearlamentsMerrli);
        }
    }

    private bool TearlamentsHavnisEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (AllActivated()) return false;
            activate_TearlamentsHavnis_1 = true;
            return true;
        }
        else
        {
            return FusionEffect(CardId.TearlamentsHavnis);
        }
    }

    private bool TearlamentsReinoheartEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            List<ClientCard> cards = Bot.Hand.Where(card => card != null && card.HasSetcode(TearlamentsSetcode)).ToList();
            List<ClientCard> temp = new List<ClientCard>(cards);
            foreach (var card in temp)
            {
                if ((card.Id == CardId.TearlamentsScheiren && !activate_TearlamentsScheiren_1)
                    || (card.Id == CardId.TearlamentsMerrli && !summoned && !activate_TearlamentsMerrli_1)
                    || (card.Id == CardId.TearlamentsHavnis && cards.Count(ccard => ccard != null && ccard.Id == CardId.TearlamentsHavnis) > 1))
                    cards.Remove(card);
            }
            if (cards.Count() <= 0) return false;
            activate_TearlamentsReinoheart_2 = true;
            SetSpSummon();
            return true;
        }
        else
        {
            if (AllActivated()) return false;
            activate_TearlamentsReinoheart_1 = true;
            return true;
        }
    }
}
