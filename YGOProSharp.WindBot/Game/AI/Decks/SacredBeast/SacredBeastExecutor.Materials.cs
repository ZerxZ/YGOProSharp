namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectKnightMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (resolvingSPLittleKnightSummon
            && hint == HintMsg.LinkMaterial
            && min <= 1 && max == 1)
        {
            ClientCard pick = spLittleKnightMaterialPlan
                .FirstOrDefault(c => c != null && cards.Contains(c));

            if (pick == null)
            {
                pick = cards
                    .Where(c => c != null
                        && c.Controller == 0
                        && c.Location == CardLocation.MonsterZone)
                    .OrderBy(c => SPLittleKnightMaterialScore(c))
                    .FirstOrDefault(c => SPLittleKnightMaterialScore(c) < 9999);
            }

            if (pick != null)
            {
                Logger.DebugWriteLine("S:P material pick: " + pick.Id);

                spLittleKnightMaterialPlan.Remove(pick);

                if (spLittleKnightMaterialPlan.Count == 0)
                    resolvingSPLittleKnightSummon = false;

                return new List<ClientCard> { pick };
            }

            Logger.DebugWriteLine("S:P material no safe pick.");
            resolvingSPLittleKnightSummon = false;
            spLittleKnightMaterialPlan.Clear();
        }
        return null;
    }

    private IList<ClientCard> SelectRavielTribute(CardSelectionPrompt prompt, ClientCard currentChainCard)
    {
        var (cards, min, max, hint, _) = prompt;
        if (currentChainCard != null
            && currentChainCard.Controller == 0
            && currentChainCard.IsCode(CardId.RavielSacredBeastOfEndlessEternity)
            && hint == HintMsg.Release)
        {
            List<ClientCard> martyrs = cards
                .Where(c => c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup()
                    && c.IsCode(CardId.MartyrOfTheSacredBeasts))
                .Take(max)
                .ToList();

            if (martyrs.Count >= min)
            {
                Logger.DebugWriteLine("Raviel board wipe cost pick: "
                    + string.Join(", ", martyrs.Select(c => c.Id)));

                return martyrs.Take(max).ToList();
            }
        }
        return null;
    }

    private IList<ClientCard> SelectColossusMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (resolvingColossusSummon
            && hint == HintMsg.Release
            && min <= 1 && max == 1)
        {
            ClientCard orchest = cards.FirstOrDefault(c =>
                c != null
                && c.IsFaceup()
                && c.IsCode(CardId.TheOrchestratorOfTheSacredBeasts)
                && c.Location == CardLocation.MonsterZone);

            if (orchest != null)
            {
                Logger.DebugWriteLine("Colossus material pick: Orchestrator");
                resolvingColossusSummon = false;
                return new List<ClientCard> { orchest };
            }
            resolvingColossusSummon = false;
        }
        return null;
    }
}
