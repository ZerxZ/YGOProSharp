namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of Potterie
    public bool PotterieActivate()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;

        // Holiday check
        if (!ActivatedCards.Contains(CardId.Holiday) && Bot.HasInGraveyard(CardId.Holiday))
        {
            if (Bot.HasInGraveyard(important_witchcraft))
            {
                AI.SelectCard(CardId.Holiday);
                ActivatedCards.Add(CardId.Potterie);
                return true;
            }
        }

        // safe check
        if (CheckProblematicCards() == null)
        {
            int[] checklist = { CardId.Patronus, CardId.GolemAruru };
            foreach (int cardid in checklist)
            {
                if (Bot.HasInGraveyard(cardid))
                {
                    AI.SelectCard(cardid);
                    ActivatedCards.Add(CardId.Potterie);
                    return true;
                }
            }
        }
        return false;
    }

    // activate of Genni
    public bool GenniActivate()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;

        // Holiday check
        int HolidayCount = Bot.Graveyard.GetMatchingCardsCount(card => card.Id == CardId.Holiday);
        int SS_id = HolidayCheck(Card);
        if (HolidayCount > 0 && SS_id > 0 && !CheckShouldNoMoreSpSummon(CardLocation.Grave))
        {
            AI.SelectCard(CardId.Holiday);
            AI.SelectNextCard(SS_id);
            ActivatedCards.Add(CardId.Genni);
            return true;
        }

        // Draping check
        if (Bot.HasInGraveyard(CardId.Draping))
        {
            if (Enemy.GetMonsterCount() == 0 && Duel.Phase == DuelPhase.Main1)
            {
                int total_attack = 0;
                foreach (ClientCard card in Bot.GetMonsters())
                {
                    total_attack += card.Attack;
                }
                // otk confirm
                if (total_attack >= Enemy.LifePoints)
                {
                    int bot_count = Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode));
                    IList<ClientCard> enemy_cards = Enemy.GetSpells();
                    if (bot_count >= enemy_cards.Count())
                    {
                        AI.SelectCard(CardId.Draping);
                        AI.SelectNextCard(enemy_cards);
                        ActivatedCards.Add(CardId.Genni);
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
