namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectFallenTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> ordered = GetOrderedFallenTargets(
            cards.Where(c => c.Controller == 1));
        IEnumerable<ClientCard> fallback = cards.Where(c => c != null &&
            c.Controller == 1 && c.IsFaceup() && !ordered.Contains(c))
            .OrderByDescending(GetFallenTargetPriority)
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense));
        return SelectNonOverlappingTarget(cards, min, max,
            ordered.Concat(fallback));
    }

    private IList<ClientCard> SelectSpatialTrunadeTargets(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> enemyCards = cards.Where(c => c.Controller == 1 &&
                !IsOpponentTargetReserved(c))
            .OrderByDescending(GetSpatialTrunadePriority)
            .ThenByDescending(c => c.GetDefensePower()).ToList();
        if (enemyCards.Count > 0)
            return SelectCount(enemyCards, cards, min, max, Math.Min(2, max));
        return null;
    }

    private int GetSpatialTrunadePriority(ClientCard card)
    {
        if (card == null || card.Controller != 1)
            return -1;

        ClientCard problematic = Util.GetProblematicEnemyCard(0, false);
        if (card == problematic)
            return 300;
        if (card.IsExtraCard())
            return 200;
        if (card.IsFacedown())
            return 100;
        return 0;
    }

    private IList<ClientCard> SelectEffectTarget(IList<ClientCard> cards,
        int min, int max, bool allowOwnFallback, bool targeted = true)
    {
        ClientCard problematic = Util.GetProblematicEnemyCard(0, true);
        List<ClientCard> enemyCards = cards.Where(c => c != null &&
                c.Controller == 1)
            .OrderByDescending(c => GetGeneralRemovalPriority(c,
                problematic, targeted))
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense)).ToList();
        if (enemyCards.Count > 0)
        {
            IList<ClientCard> enemySelection =
                SelectNonOverlappingTarget(cards, min, max, enemyCards);
            if (enemySelection != null)
                return enemySelection;
        }

        if (!allowOwnFallback)
            return null;

        return SelectCount(cards.Where(c => c != null && c.Controller == 0)
            .OrderBy(c => c.GetDefensePower()), cards, min, max, 1);
    }

    private int GetGeneralRemovalPriority(ClientCard card,
        ClientCard problematic, bool targeted)
    {
        if (card == null || card.Controller != 1)
            return -1;

        int priority = card == problematic ? 1200 : 0;
        if (card.IsMonster())
        {
            if (card.IsFloodgate())
                priority = Math.Max(priority, 1100);
            else if (card.IsMonsterDangerous())
                priority = Math.Max(priority, 1050);
            else if (card.IsMonsterShouldBeDisabledBeforeItUseEffect())
                priority = Math.Max(priority, 1000);
            else if (IsValuableFallenExtraDeckMonster(card))
                priority = Math.Max(priority, 850);
            else if (card.IsFaceup())
                priority = Math.Max(priority, 500);

            if (card.IsDisabled())
                priority -= 300;
            if (targeted && CanLikelyEscapeFallenTarget(card))
                priority -= 450;
            return priority;
        }

        if (card.IsFloodgate())
            priority = Math.Max(priority, 1100);
        else if (card.IsFacedown())
            priority = Math.Max(priority, 800);
        else if (card.HasType(CardType.Field))
            priority = Math.Max(priority, 750);
        else if (card.HasType(CardType.Continuous))
            priority = Math.Max(priority, 700);
        else
            priority = Math.Max(priority, 400);
        return priority;
    }

    private IList<ClientCard> SelectEcclesiaAndTheDarkDragonTarget(
        IList<ClientCard> cards, int min, int max)
    {
        // Dark Ecclesia's Graveyard effect is intended to recycle only by
        // returning an opponent's card. Never use the generic target
        // helper's own-card fallback here.
        List<ClientCard> enemyCards = cards.Where(c => c != null &&
            c.Controller == 1 && c.IsOnField()).ToList();
        if (enemyCards.Count == 0)
            return null;

        ClientCard problematic = Util.GetProblematicEnemyCard(0, true);
        List<ClientCard> ordered = enemyCards
            .OrderBy(GetEcclesiaTargetPriority)
            .ThenByDescending(c => c.GetDefensePower())
            .ToList();

        // Keep the common threat detector as the first tie-breaker, but
        // only when that card is one of the server-provided legal targets.
        if (problematic != null && ordered.Contains(problematic))
        {
            ordered.Remove(problematic);
            ordered.Insert(0, problematic);
        }

        return SelectNonOverlappingTarget(cards, min, max, ordered);
    }

    private int GetEcclesiaTargetPriority(ClientCard card)
    {
        if (card == null)
            return 99;

        if (card.IsFloodgate() || card.IsMonsterDangerous() ||
            card.IsMonsterInvincible() ||
            card.IsMonsterShouldBeDisabledBeforeItUseEffect())
            return 0;

        if ((card.IsSpell() || card.IsTrap()) && card.IsFacedown())
            return 1;

        if (card.IsMonster())
            return 2;

        if (card.IsSpell() || card.IsTrap())
            return 3;

        return 4;
    }

    private IList<ClientCard> SelectNonOverlappingTarget(IList<ClientCard> cards,
        int min, int max, IEnumerable<ClientCard> preferred)
    {
        List<ClientCard> legal = preferred.Where(c => c != null &&
            cards.Contains(c)).Distinct().ToList();
        if (legal.Count == 0)
            return null;

        // Only targets committed by our own effects are reserved. Opponent
        // effects targeting their own cards must not make those cards look
        // unavailable to our interaction.
        List<ClientCard> unused = legal.Where(c => !IsOpponentTargetReserved(c))
            .ToList();
        if (unused.Count < min)
            return null;
        return SelectCount(unused, cards, min, max, 1);
    }

    private bool IsOpponentTargetSelectionHint(int hint)
    {
        return hint == HintMsg.Target || hint == HintMsg.Destroy ||
            hint == HintMsg.Remove || hint == HintMsg.ReturnToHand ||
            hint == HintMsg.Disable;
    }

    private bool IsValidTargetSelection(IList<ClientCard> selected,
        IList<ClientCard> cards, int min, int max)
    {
        return selected != null && selected.Count >= min && selected.Count <= max &&
            selected.Distinct().Count() == selected.Count &&
            selected.All(c => c != null && cards.Contains(c));
    }

    private void ReserveOpponentTargets(IList<ClientCard> selected)
    {
        foreach (ClientCard card in selected)
        {
            if (card != null && card.Controller == 1)
                _reservedOpponentTargets.Add(card);
        }
    }

    private bool IsOpponentTargetReserved(ClientCard card)
    {
        if (card == null)
            return false;
        if (_reservedOpponentTargets.Contains(card))
            return true;

        return Duel.CurrentChainInfo != null &&
            Duel.CurrentChainInfo.Any(chain => chain != null &&
                chain.ActivatePlayer == 0 && chain.Targets != null &&
                chain.Targets.Contains(card));
    }
}
