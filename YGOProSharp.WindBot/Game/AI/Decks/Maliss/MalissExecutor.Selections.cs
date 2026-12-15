namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.AmeNoMurakumoNoMitsurugi, 3))
        {
            bool shouldDiscard = Bot.Hand.Count >= 2;
            Logger.DebugWriteLine($"[MURAKUMO] Maliss choose discard={shouldDiscard}, hand={Bot.Hand.Count}");
            return shouldDiscard;
        }

        if (desc == Util.GetStringId(CardId.MalissQ_WhiteBinder, 0))
        {
            bool anyGY = (Bot.Graveyard.Count > 0) || (Enemy.Graveyard.Count > 0);
            return anyGY;
        }
        return base.OnSelectYesNo(desc);
    }

    private bool DontSelfNG() { return Duel.LastChainPlayer != 0; }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link != null && cards is { Count: > 0 })
        {
            var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
            if (link.ActivatePlayer == 1 && link.IsActivateCode(CardId.AmeNoMurakumoNoMitsurugi)
                && hint is HintMsg.Discard or HintMsg.ToGrave && prompt.AllFromOurHand)
                return Util.CheckSelectCount(cards.OrderBy(ScoreMalissMurakumoDiscard).ToList(), cards, min, max);

            if (link.IsActivateCode(CardId.MalissQ_RedRansom))
            {
                var target = ShouldSearchUnderground() ? cards.FirstOrDefault(c => c != null && c.IsCode(CardId.MalissInUnderground)) : null;
                target ??= cards.FirstOrDefault(c => c != null && c.IsCode(CardId.MalissInTheMirror));
                if (target != null) return Util.CheckSelectCount([target], cards, min, max);
            }

            if (hint == HintMsg.Set && link.IsActivateCode(CardId.MalissQ_WhiteBinder))
            {
                var target = cards.FirstOrDefault(c => c.Id == CardId.MalissC_GWC06 && c.Location == CardLocation.Deck)
                    ?? cards.FirstOrDefault(c => c.Id == CardId.MalissC_GWC06)
                    ?? cards.FirstOrDefault(c => c.Id == CardId.MalissC_MTP07);
                if (target != null)
                {
                    if (target.Id == CardId.MalissC_GWC06) gwc06SetThisTurn = true;
                    else mtp07SetThisTurn = true;
                    return Util.CheckSelectCount([target], cards, min, max);
                }
            }
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
