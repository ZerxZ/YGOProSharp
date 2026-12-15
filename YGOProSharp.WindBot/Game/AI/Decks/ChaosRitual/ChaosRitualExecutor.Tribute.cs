namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectRitualRelease(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (!_selectingLightAndDarknessRitualMaterials
            && !(chain?.ActivatePlayer == 0 && chain.IsActivateCode(CardId.LightAndDarknessRitual))
            && !cards.Any(IsGraveCard))
            return null;

        _selectingLightAndDarknessRitualMaterials = true;
        // 逐张选材时，min 为零表示先前的材料已经满足要求。
        if (min == 0) return [];

        var selected = SelectGriffohAsFullRitualMaterial(cards, min, max);
        if (selected == null)
        {
            var graveMaterials = cards.Where(IsPreferredGraveRitualMaterial)
                .OrderBy(GetRitualTributePriority).ToList();
            if (graveMaterials.Count >= min)
                selected = Util.CheckSelectCount(graveMaterials, cards, min, max);
        }
        if (selected != null) TrackReleaseSelection(selected);
        return selected;
    }

    public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards,
        int min, int max, int hint, bool cancelable)
    {
        // 有些服务端以解放询问替代仪式求和，只能从墓地候选识别这条路线。
        var selected = SelectGriffohAsFullRitualMaterial(cards, min, max);
        if (selected == null && cards.Any(IsGraveCard))
        {
            selected = SelectGraveyardRitualTribute(cards, min, max)
                ?? AI.FindTributeSelection(cards.Where(IsAllowedRitualMaterial)
                    .OrderBy(GetRitualTributePriority).ToList(), min, max);
        }

        if (selected == null && _selectingGallantThiefTributes)
            selected = SelectGallantThiefTributes(cards, min, max, cancelable);
        if (selected != null)
            TrackReleaseSelection(selected);
        return selected;
    }

    public override IList<ClientCard> OnSelectRitualTribute(IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max, bool exactEqual)
    {
        // Kuriboh Guardian is a special Level 1 exception: when the
        // server presents it as a legal Level 8 ritual material, it can
        // satisfy the ritual by itself. The local selector normally only
        // sees its printed Level 1 operation value, so normalize the
        // selected candidate to the requested ritual sum before GameAI
        // validates the response.
        IList<ClientCard> griffohSelection =
            SelectGriffohAsFullRitualMaterial(cards, mandatoryCards, sum, min, max);
        if (griffohSelection != null)
        {
            TrackReleaseSelection(griffohSelection);
            return griffohSelection;
        }

        IList<ClientCard> selected = SelectGraveyardRitualSumSelection(
            cards, mandatoryCards, sum, min, max, exactEqual);
        if (selected == null)
        {
            List<ClientCard> ordered = cards.Where(IsAllowedRitualMaterial)
                .OrderBy(GetRitualMaterialPriority).ToList();
            selected = AI.FindSumSelection(ordered, mandatoryCards,
                sum, min, max, exactEqual);
        }
        TrackReleaseSelection(selected);
        return selected;
    }

    public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max, int hint,
        bool exactEqual)
    {
        // Some protocol/script combinations reach OnSelectSum directly
        // without subsequently dispatching to OnSelectRitualTribute.
        // Handle the one-card Graveyard Kuriboh Guardian route here too,
        // so it cannot fall back to the generic level-1 calculation.
        // A few server versions do not preserve HINTMSG_RELEASE on this
        // packet. The presence of a Graveyard monster is the reliable
        // signature for this card's special ritual-material route.
        bool hasGraveMaterial = (cards != null && cards.Any(IsGraveCard)) ||
            (mandatoryCards != null && mandatoryCards.Any(IsGraveCard));
        if (hint == HintMsg.Release || hasGraveMaterial)
        {
            IList<ClientCard> griffohSelection =
                SelectGriffohAsFullRitualMaterial(cards, mandatoryCards, sum, min, max);
            if (griffohSelection != null)
            {
                TrackReleaseSelection(griffohSelection);
                return griffohSelection;
            }

            IList<ClientCard> selected = SelectGraveyardRitualSumSelection(
                cards, mandatoryCards, sum, min, max, exactEqual);
            if (selected == null)
            {
                List<ClientCard> ordered = cards.Where(IsAllowedRitualMaterial)
                    .OrderBy(GetRitualMaterialPriority).ToList();
                selected = AI.FindSumSelection(ordered, mandatoryCards,
                    sum, min, max, exactEqual);
            }
            TrackReleaseSelection(selected);
            return selected;
        }

        return null;
    }

    private void TrackReleaseSelection(IList<ClientCard> selected)
    {
        if (selected == null)
            return;
        foreach (ClientCard card in selected)
        {
            // A material selected from the Graveyard is banished by the
            // ritual spell; it is not a monster released to the Graveyard.
            if (card != null && card.Controller == 0 && card.IsMonster() &&
                !IsGraveMonster(card))
                _pendingReleaseCards.Add(card);
        }
    }
}
