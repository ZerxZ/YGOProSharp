namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectForOpponent(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, _, hint, _) = prompt;
        if (currentSolvingChain != null && currentSolvingChain.ActivatePlayer == 1)
        {
            if (currentSolvingChain.IsActivateCode(CardId.AmeNoMurakumoNoMitsurugi)
                && cards != null && cards.Count > 0 && (hint == HintMsg.Discard || hint == HintMsg.ToGrave)
                && cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand))
            {
                HashSet<int> protect = new HashSet<int>();

                ClientCard discard = cards.OrderBy(c => DiscardScore(c, protect)).FirstOrDefault(c => DiscardScore(c, protect) < 9999);

                if (discard != null)
                {
                    Logger.DebugWriteLine($"[MURAKUMO] Sacred Beast discard => " + $"{discard.Name}({discard.Id})");
                    return new List<ClientCard> { discard };
                }
            }

            if (currentSolvingChain.IsActivateCode(CardId.DogmatikaMaximus) && hint == HintMsg.ToGrave)
            {
                List<ClientCard> sendCards = cards.Where(c => c != null).OrderBy(c => ExtraDeckSendScore(c)).Take(min).ToList();
                Logger.DebugWriteLine($"[DogmatikaMaximus] Sacred Beast send to grave => " + string.Join(", ", sendCards.Select(c => $"{c.Name}({c.Id})")));
                return sendCards;
            }
        }
        return null;
    }

    private IList<ClientCard> SelectFieldCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToField
            && min <= 1 && max == 1
            && cards.Any(c => c != null && c.Location == CardLocation.Deck && (c.IsCode(CardId.DivineAbyssOfTheSacredBeast) || c.IsCode(CardId.FallenParadiseOfTheSacredBeasts) || c.IsCode(CardId.SkyfireOfTheSacredBeast))))
        {
            int target = 0;

            if (Duel.Player == 1)
            {
                if (!Bot.HasInSpellZone(CardId.DivineAbyssOfTheSacredBeast)
                    && Bot.HasInDeck(CardId.DivineAbyssOfTheSacredBeast))
                {
                    target = CardId.DivineAbyssOfTheSacredBeast;
                }
            }

            if (target == 0 && Duel.Player == 0)
            {
                if (Bot.HasInDeck(CardId.SkyfireOfTheSacredBeast))
                    target = CardId.SkyfireOfTheSacredBeast;
            }

            ClientCard pick = cards.FirstOrDefault(c =>
                c != null
                && c.Location == CardLocation.Deck
                && c.IsCode(target));

            if (pick != null)
            {
                Logger.DebugWriteLine("Martyr place pick: " + pick.Id);
                return new List<ClientCard> { pick };
            }
        }
        return null;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        return SelectForOpponent(prompt, currentSolvingChain)
            ?? SelectChantFusion(prompt, currentSolvingChain)
            ?? SelectRocketMaterial(prompt)
            ?? SelectRankTenMaterial(prompt)
            ?? SelectFieldCard(prompt)
            ?? SelectHeavyFusion(prompt, currentSolvingChain)
            ?? SelectKnightMaterial(prompt)
            ?? SelectRavielTribute(prompt, currentChainCard)
            ?? SelectColossusMaterial(prompt)
            ?? SelectUnleashing(prompt, currentSolvingChain)
            ?? SelectParadise(prompt, currentSolvingChain)
            ?? SelectChant(prompt, currentSolvingChain)
            ?? SelectAbyss(prompt, currentSolvingChain, currentChainCard)
            ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
