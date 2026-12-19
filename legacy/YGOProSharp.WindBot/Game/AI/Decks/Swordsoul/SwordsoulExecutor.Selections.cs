namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        // Geomathmech Final Sigma always place on extra monster zone
        if (cardId == CardId.GeomathmechFinalSigma && location == CardLocation.MonsterZone)
        {
            if ((Zones.z5 & available) > 0) return Zones.z5;
            if ((Zones.z6 & available) > 0) return Zones.z6;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (cardData.Id == CardId.PsychicEndPunisher)
            {
                return CardPosition.FaceUpAttack;
            }
            if (Util.IsTurn1OrMain2())
            {
                bool turnDefense = false;
                if (!cardData.HasType(CardType.Synchro) || cardData.Attack <= cardData.Defense)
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
                if (!cardData.HasType(CardType.Synchro) || cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            else if (cardData.HasType(CardType.Synchro))
            {
                return CardPosition.FaceUpAttack;
            }
            int bestBotAttack = Math.Max(Util.GetBestAttack(Bot), cardData.Attack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        return SelectEvenlyMatched(prompt, CardType.Synchro) ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
