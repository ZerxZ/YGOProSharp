namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    public override int OnSelectOption(IList<int> options)
    {
        // override for iris
        List<int> checkOptionList = new List<int> { Util.GetStringId(CardId.ThesIrisSwordsoul, 4), Util.GetStringId(CardId.ThesIrisSwordsoul, 2) };
        foreach (int checkOption in checkOptionList)
        {
            for (int i = 0; i < options.Count(); ++i)
            {
                if (options[i] == checkOption) return i;
            }
        }
        return base.OnSelectOption(options);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)
            {
                bool turnDefense = false;
                if (cardData.Attack <= cardData.Defense)
                {
                    turnDefense = true;
                }
                if (turnDefense)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            if (Duel.Player == 1)
            {
                if (!cardData.HasType(CardType.Ritual) || cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            else if (cardData.HasType(CardType.Ritual))
            {
                return CardPosition.FaceUpAttack;
            }
            int cardAttack = cardData.Attack;
            if (cardId == CardId.DogmatikaFleurdelis && !activatedCardIdList.Contains(cardId + 1) && Duel.Player == 0) cardAttack += 500;
            int bestBotAttack = Math.Max(Util.GetBestAttack(Bot), cardAttack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }
}
