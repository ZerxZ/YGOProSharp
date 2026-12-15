namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private IList<ClientCard> SelectEnemyGraveOrBanished(IList<ClientCard> cards, int min, int max)
    {
        int count = Math.Min(max, Math.Max(min, 3));
        List<ClientCard> ranked = cards.Where(c => c != null && c.Controller == 1)
            .OrderByDescending(EnemyGraveResourceScore)
            .ThenByDescending(c => c.Attack)
            .ToList();
        List<ClientCard> selected = ranked.Take(count).ToList();

        if (selected.Count < min)
        {
            foreach (ClientCard card in cards.Where(c => c != null && !selected.Contains(c)))
            {
                selected.Add(card);
                if (selected.Count >= min)
                    break;
            }
        }
        return selected;
    }

    private int EnemyGraveResourceScore(ClientCard card)
    {
        if (card == null || card.Id == 0)
            return Int32.MinValue;

        int score = GetEnemyGraveBehaviorScore(card.Id);
        int lastActivityTurn;
        if (enemyGraveLastActivityTurn.TryGetValue(card.Id, out lastActivityTurn))
        {
            int age = Math.Max(0, Duel.Turn - lastActivityTurn);
            if (age == 0)
                score += 55;
            else if (age <= 2)
                score += 25;
        }

        bool monster = card.HasType(CardType.Monster);
        bool extraDeckMonster = card.HasType(CardType.Fusion)
            || card.HasType(CardType.Synchro)
            || card.HasType(CardType.Xyz)
            || card.HasType(CardType.Link);

        if ((card.Location & CardLocation.Removed) != 0)
        {
            score += card.IsFacedown() ? -120 : 65;
        }
        else if ((card.Location & CardLocation.Grave) != 0)
        {
            score += 40;
        }

        if (monster)
        {
            score += 55;
            score += extraDeckMonster ? 15 : 45;

            if (!extraDeckMonster && card.Attack >= 0 && card.Attack <= 2000)
                score += 15;
        }
        else
        {

            score += card.HasType(CardType.Trap) ? 42 : 36;
        }

        return score;
    }

    private void TrackEnemyGraveBehavior(ClientCard card, int previousControler,
        int previousLocation, int currentControler, int currentLocation)
    {
        if (card == null || card.Id == 0)
            return;

        bool wasEnemyCard = previousControler == 1 || currentControler == 1;
        if (!wasEnemyCard)
            return;

        bool fromGrave = (previousLocation & (int)CardLocation.Grave) != 0;
        bool fromRemoved = (previousLocation & (int)CardLocation.Removed) != 0;
        bool toGrave = (currentLocation & (int)CardLocation.Grave) != 0;
        bool toRemoved = (currentLocation & (int)CardLocation.Removed) != 0;

        if (fromGrave || fromRemoved)
        {
            int score = 35;
            if (currentControler == 1)
            {
                if ((currentLocation & (int)(CardLocation.Hand
                    | CardLocation.MonsterZone | CardLocation.SpellZone)) != 0)
                {
                    score = 190;
                }
                else if (fromGrave && toRemoved)
                {

                    score = 165;
                }
                else if ((currentLocation & (int)(CardLocation.Deck
                    | CardLocation.Extra)) != 0)
                {
                    score = 95;
                }
            }

            AddEnemyGraveBehaviorScore(card.Id, score);
        }
        else if (previousControler == 1
            && (previousLocation & (int)CardLocation.Deck) != 0
            && (toGrave || toRemoved))
        {

            AddEnemyGraveBehaviorScore(card.Id, 45);
        }
        else if (previousControler == 1 && (toGrave || toRemoved))
        {

            AddEnemyGraveBehaviorScore(card.Id, 18);
        }
    }

    private void AddEnemyGraveBehaviorScore(int cardId, int amount)
    {
        if (cardId == 0 || amount <= 0)
            return;

        int current;
        enemyGraveBehaviorScores.TryGetValue(cardId, out current);
        enemyGraveBehaviorScores[cardId] = Math.Min(700, current + amount);
        enemyGraveLastActivityTurn[cardId] = Duel.Turn;
    }

    private int GetEnemyGraveBehaviorScore(int cardId)
    {
        int score;
        return enemyGraveBehaviorScores.TryGetValue(cardId, out score) ? score : 0;
    }
}
