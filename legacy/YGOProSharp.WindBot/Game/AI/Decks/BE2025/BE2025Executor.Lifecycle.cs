namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    public override void OnNewTurn()
    {
        if (Duel.Player == 0)
        {
            myTurnCount++;
        }
        // reset
        normalSummon = 0;

        useDeepEyes = false;
        useMaidenSearch = false;
        useWishes = false;
        needBE = false;
        nsSage = false;
        ActivateSpiritWithEyesOfBlue = false;
        SSMaiden = false;
        maidenRebornThisTurn = false;

        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        enemyPlaceThisTurn.Clear();

        base.OnNewTurn();
    }

    public override bool OnSelectHand() => true;

    public override void OnChainEnd()
    {
        // 这些目标只是本连锁的预选记录，发动被无效后也要释放。
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        base.OnChainEnd();
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.AmeNoMurakumoNoMitsurugi, 3))
        {
            bool shouldDiscard = Bot.Hand.Count >= 2;
            Logger.DebugWriteLine($"[MURAKUMO] BE2025 choose discard={shouldDiscard}, hand={Bot.Hand.Count}");
            return shouldDiscard;
        }

        return base.OnSelectYesNo(desc);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
        Logger.DebugWriteLine(
            $"OnSelectCard count={cards?.Count ?? 0}, " +
            $"min={min}, max={max}, hint={hint}");

        if (solving != null && solving.ActivatePlayer == 1 && solving.IsActivateCode(CardId.AmeNoMurakumoNoMitsurugi)
            && cards != null && cards.Count > 0 && (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
            && cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand))
        {
            List<ClientCard> discardOrder = cards.OrderBy(ScoreMurakumoDiscard).ToList();

            ClientCard pick = discardOrder.FirstOrDefault();

            return Util.CheckSelectCount(discardOrder, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override void OnSpSummoned()
    {
        // not special summoned by chain
        if (Duel.GetCurrentSolvingChainInfo() == null)
        {
            /*foreach (ClientCard card in Duel.LastSummonedCards)
            {
                if (card.Controller == 0 && card.IsCode(CardId.AlternativeWhiteDragon))
                {
                    AlternativeWhiteDragonSummoned = true;????
                }
            }*/
        }
        base.OnSpSummoned();
    }
}
