namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectUnleashingDiscard(IList<ClientCard> cards)
    {
        HashSet<int> protect =
        [
            CardId.RavielSacredBeastOfEndlessEternity,
            CardId.MartyrOfTheSacredBeasts,
            CardId.UriaSacredBeastOfCataclysmicFire
        ];
        List<ClientCard> discard = [];
        if (unleashingHamonLinePlan)
        {
            discard = PickCardsByIdPriority(cards, [CardId.TheOrchestratorOfTheSacredBeasts,
                CardId.HamonSacredBeastOfSinfulCatastrophe], 2);
        }
        else
        {
            protect.Add(CardId.HamonSacredBeastOfSinfulCatastrophe);
        }

        int Score(ClientCard c) => DiscardScore(c, protect, preferHamon: unleashingHamonLinePlan,
            preferOrchestrator: unleashingHamonLinePlan);
        discard.AddRange(cards.Where(c => c?.Location == CardLocation.Hand && !discard.Contains(c))
            .Where(c => Score(c) < 9999).OrderBy(Score).Take(2 - discard.Count));
        if (discard.Count < 2) return null;

        // 检索和弃牌分两次询问，只有完成弃牌或连锁结束时才清空路线。
        unleashingHamonLinePlan = false;
        return discard;
    }

    private IList<ClientCard> SelectUnleashing(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, _, _) = prompt;
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.UnleashingTheSacredBeasts)
            && !currentSolvingChain.HasLocation(CardLocation.Grave))
        {
            int[] searchIds = unleashingHamonLinePlan
                ? new[]
                {
                    CardId.RavielSacredBeastOfEndlessEternity,
                    CardId.MartyrOfTheSacredBeasts,
                    CardId.TheOrchestratorOfTheSacredBeasts
                }
                : new[]
                {
                    CardId.RavielSacredBeastOfEndlessEternity,
                    CardId.MartyrOfTheSacredBeasts,
                    CardId.HamonSacredBeastOfSinfulCatastrophe
                };

            bool looksLikeSearchPrompt = cards.Any(c =>
                c != null
                && c.Location == CardLocation.Deck
                && searchIds.Any(id => c.IsCode(id)));

            if (looksLikeSearchPrompt)
            {
                List<ClientCard> picked = PickCardsByIdPriority(cards, searchIds, Math.Min(3, max));

                if (picked.Count >= min)
                {
                    Logger.DebugWriteLine(
                        "Unleashing search pick: "
                        + string.Join(", ", picked.Select(c => c.Id))
                    );

                    return picked;
                }
            }
            if (min <= 2 && max >= 2 && cards.Any(c => c?.Location == CardLocation.Hand))
                return SelectUnleashingDiscard(cards);
        }
        return null;
    }
}
