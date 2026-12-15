namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    public override void OnNewTurn()
    {
        if (Duel.Player == 0)
        {
            myTurnCount++;
        }
        // reset
        summonCount = 1;
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        enemyPlaceThisTurn.Clear();
        activatedCardIdList.Clear();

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

            Logger.DebugWriteLine($"[MURAKUMO] Archfiend choose discard={shouldDiscard}, " + $"hand={Bot.Hand.Count}");
            return shouldDiscard;
        }

        return base.OnSelectYesNo(desc);
    }
}
