namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectChantFusion(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, hint, _) = prompt;
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.DestructionChantOfTheSacredBeast)
            && currentSolvingChain.HasLocation(CardLocation.Grave)
            && min <= 1 && max == 1)
        {
            if (hint == HintMsg.SpSummon)
            {
                ClientCard fusion = cards.FirstOrDefault(c =>
                    c != null
                    && c.Location == CardLocation.Extra
                    && c.IsCode(CardId.PhantasmalSacredBeastsOfChaos));

                if (fusion != null)
                {
                    Logger.DebugWriteLine("Chant GY fusion target: " + fusion.Id);
                    return new List<ClientCard> { fusion };
                }
            }

            if (hint == HintMsg.FusionMaterial)
            {
                ClientCard material = cards
                    .Where(c => c != null && IsPhantasmalChaosMaterial(c))
                    // เอาจากมือก่อน เพื่อรักษาบอร์ด ถ้า core อนุญาต
                    .OrderBy(c => c.Location == CardLocation.Hand ? 0 : 10)
                    .ThenBy(c => ChantFusionMaterialScore(c))
                    .FirstOrDefault();

                if (material != null)
                {
                    Logger.DebugWriteLine("Chant GY fusion material pick: " + material.Id);
                    return new List<ClientCard> { material };
                }
            }
        }
        return null;
    }

    private IList<ClientCard> SelectHeavyFusion(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, hint, _) = prompt;
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.HeavyPolymerization)
            && min <= 1 && max == 1)
        {
            if (hint == HintMsg.SpSummon)
            {
                ClientCard fusion = cards.FirstOrDefault(c =>
                    c != null
                    && c.Location == CardLocation.Extra
                    && c.IsCode(CardId.PhantasmalSacredBeastsOfChaos));

                if (fusion != null)
                {
                    Logger.DebugWriteLine("Heavy Poly fusion target: " + fusion.Id);
                    return new List<ClientCard> { fusion };
                }
            }

            // เลือก material
            if (hint == HintMsg.FusionMaterial)
            {
                ClientCard material = cards
                    .Where(c => c != null
                        && !c.IsCode(CardId.PhantasmalSacredBeastsOfChaos)
                        && (c.Location == CardLocation.Extra
                            && c.IsCode(CardId.SuperVehicroidMobileBase, CardId.SaintAzamina)
                            || IsPhantasmalChaosMaterial(c)))
                    .OrderBy(c => c.Location == CardLocation.Extra ? 0 : 10)
                    .ThenBy(c => HeavyPolyOwnMaterialScore(c))
                    .FirstOrDefault();

                if (material != null)
                {
                    Logger.DebugWriteLine("Heavy Poly material pick: " + material.Id);
                    return new List<ClientCard> { material };
                }

                Logger.DebugWriteLine("Heavy Poly no safe material.");
            }
        }
        return null;
    }
}
