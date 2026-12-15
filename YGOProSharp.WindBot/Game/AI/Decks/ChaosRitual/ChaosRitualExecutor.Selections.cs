namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectWithoutChain(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        // 无连锁的特殊召唤只能消费一次已登记的回卡请求。
        if (hint == HintMsg.ToDeck && _selectingBlackChaosSpecialSummonReturn)
        {
            var selected = SelectBlackChaosSpecialSummonReturn(cards, min, max);
            _selectingBlackChaosSpecialSummonReturn = false;
            if (selected != null) return selected;
        }

        // 部分服务端在第二次选对象时仅提供结算卡片。
        var solvingCard = Duel.GetCurrentSolvingChainCard();
        if (solvingCard?.Controller == 0 && solvingCard.IsCode(CardId.EcclesiaAndTheDarkDragon)
            && hint is HintMsg.Target or HintMsg.ToDeck)
            return SelectEcclesiaAndTheDarkDragonTarget(cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectActivationCost(CardSelectionPrompt prompt)
    {
        // 组连锁阶段可能尚未收到发动快照，此时仍可用当前连锁卡判断额外卡组代价。
        if (prompt.Hint != HintMsg.ToGrave) return null;
        var current = Duel.GetCurrentChainCard();
        return current?.Controller == 0 && current.IsCode(CardId.FallenOfTheWhiteDragon, CardId.TheFallenTheVirtuous)
            ? SelectFallenExtraDeckCost(prompt.Cards, prompt.Min, prompt.Max)
            : null;
    }

    private void TrackSelection(ChainInfo chain, CardSelectionPrompt prompt, IList<ClientCard> selected)
    {
        var (cards, min, max, hint, _) = prompt;
        if (chain != null && chain.ActivatePlayer == 0 &&
            IsDeckSearchSelectionHint(hint))
            ReservePendingDeckSearch(selected);

        if (selected != null && chain != null &&
            chain.ActivatePlayer == 0 &&
            chain.IsActivateCode(CardId.LightAndDarknessRitual) &&
            chain.HasLocation(CardLocation.Grave) &&
            hint == HintMsg.AddToHand)
        {
            foreach (ClientCard card in selected)
            {
                if (card != null && card.IsCode(CardId.SkullArchfiendOfChaos))
                    _pendingLightAndDarknessReturnCards.Add(card);
            }
        }

        if (IsOpponentTargetSelectionHint(hint) && IsValidTargetSelection(
            selected, cards, min, max))
            ReserveOpponentTargets(selected);

        if (hint == HintMsg.Release)
            TrackReleaseSelection(selected);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location,
        int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone &&
            IsExtraDeckMonster(cardId))
        {
            // Prefer an Extra Monster Zone for every Extra Deck monster;
            // use the first available one deterministically.
            if ((available & Zones.z5) != 0)
                return Zones.z5;
            if ((available & Zones.z6) != 0)
                return Zones.z6;
        }

        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards,
        int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var chain = Duel.GetCurrentSolvingChainInfo() ?? GetCurrentActivationChainInfo();
        if (chain == null && SelectWithoutChain(prompt) is { } direct)
            return direct;
        if (hint == HintMsg.Release && SelectRitualRelease(chain, prompt) is { } materials)
            return materials;

        var selected = chain?.ActivatePlayer == 0 ? SelectResolutionCard(chain, prompt) : null;
        selected ??= SelectActivationCost(prompt) ?? base.OnSelectCard(cards, min, max, hint, cancelable);
        TrackSelection(chain, prompt, selected);
        return selected;
    }

    public override int OnSelectOption(IList<int> options)
    {
        int selected;

        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null &&
            solvingChain.IsActivateCode(CardId.AlbionTheBrandedDragon))
        {
            // Albion's options are Set (1153) and Add to hand (1190).
            // Prefer Set whenever the server offers it, then fall back
            // to Add to hand if Set is unavailable.
            selected = options.IndexOf(1153);
            if (selected >= 0)
                return selected;
            selected = options.IndexOf(1190);
            if (selected >= 0)
                return selected;
        }

        // The destruction branch is the primary use of The Fallen in this
        // deck; the revival branch is deliberately not selected here.
        selected = GetOptionIndex(options, CardId.TheFallenTheVirtuous, 1);
        if (selected >= 0 && GetOptionIndex(options, CardId.TheFallenTheVirtuous, 2) >= 0)
            return selected;

        selected = GetOptionIndex(options, CardId.Griffoh, 2);
        if (selected >= 0 && CanSetGriffohSupportCard())
            return selected;
        selected = GetOptionIndex(options, CardId.Griffoh, 1);
        if (selected >= 0 && CanReceiveDamage())
            return selected;

        selected = GetOptionIndex(options, CardId.SpellShatteringSword, 1);
        if (selected >= 0 && CanUseSpellShatteringSwordSpellDestroy())
        {
            _pendingSpellShatteringSwordMonsterTarget = null;
            return selected;
        }
        selected = GetOptionIndex(options, CardId.SpellShatteringSword, 2);
        if (selected >= 0 && CanUseSpellShatteringSwordMonsterNegate())
            return selected;

        return base.OnSelectOption(options);
    }

    private IList<ClientCard> SelectPreferredIds(IList<ClientCard> cards,
        int min, int max, params int[] ids)
    {
        List<ClientCard> ordered = new List<ClientCard>();
        foreach (int id in ids)
            ordered.AddRange(cards.Where(c => c != null && c.IsCode(id) &&
                !IsPendingDeckSearch(c) &&
                !ordered.Contains(c)));
        if (ordered.Count == 0)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private IList<ClientCard> SelectPreferredIdPreferGrave(
        IList<ClientCard> cards, int min, int max, int id)
    {
        List<ClientCard> ordered = cards.Where(c => c != null &&
                c.IsCode(id) && !IsPendingDeckSearch(c))
            .OrderBy(c => IsGraveCard(c) ? 0 : 1)
            .ToList();
        if (ordered.Count == 0)
            return null;

        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private IList<ClientCard> SelectFallenExtraDeckCost(IList<ClientCard> cards,
        int min, int max)
    {
        // Both White Dragon and The Fallen send one Extra Deck card as
        // cost. Keep the same explicit order for both effects so the
        // activation-stage selector cannot fall back to an unrelated
        // Extra Deck card.
        return SelectPreferredIds(cards, min, max,
            CardId.AlbionTheBrandedDragon,
            CardId.EcclesiaAndTheDarkDragon,
            CardId.TitanikladTheAshDragon,
            CardId.AlbaLenatusTheAbyssDragon);
    }

    private IList<ClientCard> SelectBlackChaosSpecialSummonReturn(
        IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> graveCards = cards.Where(c => c != null &&
            IsGraveCard(c)).ToList();
        List<ClientCard> handCards = cards.Where(c => c != null &&
            (((int)c.Location & (int)CardLocation.Hand) != 0)).ToList();

        List<ClientCard> ordered = graveCards.Concat(handCards).ToList();
        if (ordered.Count < min)
            return null;

        return Util.CheckSelectCount(ordered, cards, min, max);
    }

    private IList<ClientCard> SelectCount(IEnumerable<ClientCard> preferred,
        IList<ClientCard> cards, int min, int max, int desired)
    {
        List<ClientCard> ordered = preferred.Where(c => c != null && cards.Contains(c))
            .Distinct().Take(Math.Min(max, desired)).ToList();
        if (ordered.Count < min)
            return null;
        return Util.CheckSelectCount(ordered, cards, min, max);
    }
}
