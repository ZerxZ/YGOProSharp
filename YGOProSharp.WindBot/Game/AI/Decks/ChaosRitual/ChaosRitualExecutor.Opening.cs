namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool HasChaosRitualStarterInHand()
    {
        return GetHandStarterOrder().Any(IsHandStarterAvailable);
    }

    private IList<int> GetHandStarterOrder()
    {
        return new List<int>
        {
            CardId.RaggedRecordsOfRites,
            CardId.IncredibleEcclesiaTheVirtuous,
            CardId.FallenOfTheWhiteDragon,
            CardId.BlackChaos,
            CardId.Griffoh
        };
    }

    private bool ShouldDelayForHigherPriorityHandStarter(int cardId)
    {
        // The order is intended for selecting the next main-phase action.
        // An opponent chain must not suppress a valid hand response.
        if (Duel.CurrentChain.Count != 0)
            return false;

        IList<int> order = GetHandStarterOrder();
        int currentIndex = order.IndexOf(cardId);
        if (currentIndex < 0)
            return false;

        for (int i = 0; i < currentIndex; ++i)
        {
            if (IsHandStarterAvailable(order[i]))
                return true;
        }
        return false;
    }

    private bool ShouldSuppressWhiteDragonRouteAfterMaxxC()
    {
        if (Duel.Player != 0 || !_enemyMaxxCResolved)
            return false;

        // Once the opponent's Maxx "C" has resolved on our turn, keep
        // White Dragon and Ecclesia in reserve when another recognized
        // starter is already in hand. This is intentionally based on the
        // cards being present in hand; the server still decides whether a
        // specific effect is legally activatable.
        return Bot.Hand.Any(c => c != null && c.IsCode(
            CardId.BlackChaos,
            CardId.RaggedRecordsOfRites,
            CardId.Griffoh,
            CardId.CelticMystic));
    }

    private bool ShouldSummonCelticMysticFirst()
    {
        return Duel.CurrentChain.Count == 0 &&
            Duel.MainPhase.SummonableCards.Any(c => c != null &&
                c.IsCode(CardId.CelticMystic) &&
                !DefaultCheckWhetherCardIsNegated(c) &&
                (Bot.Hand.Any(handCard => handCard != null && handCard != c &&
                     IsRitualRelatedCard(handCard)) ||
                 Bot.Hand.Any(IsRitualMonster)));
    }

    private bool IsHandStarterAvailable(int cardId)
    {
        ClientCard card = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(cardId));
        if (card == null || DefaultCheckWhetherCardIsNegated(card))
            return false;

        if (cardId == CardId.RaggedRecordsOfRites)
            return HasRitualMonsterSearchTarget();

        if (cardId == CardId.IncredibleEcclesiaTheVirtuous)
        {
            return Enemy.GetMonsterCount() > Bot.GetMonsterCount() &&
                Duel.Phase < DuelPhase.End;
        }

        if (cardId == CardId.FallenOfTheWhiteDragon)
        {
            return HasFallenExtraDeckCost();
        }

        if (cardId == CardId.Griffoh)
            return CanSetGriffohSupportCard() || CanReceiveDamage();

        if (cardId == CardId.BlackChaos)
            return CanSearchBlackChaosSupportCard();

        return false;
    }
}
