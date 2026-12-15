namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private IList<ClientCard> SelectDropletCost(IList<ClientCard> cards, int min, int max)
    {
        ClientCard problem = Util.GetProblematicEnemyMonster(0, false);
        List<ClientCard> enemyTargets = GetDropletTargetMonsters();
        int targetCount = enemyTargets.Count(c => c == problem || c.Attack >= 2500);
        bool twoCardBreakthrough = CanUseTwoCardDropletBreakthrough();
        int desired = twoCardBreakthrough ? 2 :
            Math.Min(max, Math.Max(min, Math.Min(2, Math.Max(1, targetCount))));
        List<ClientCard> chainCosts = cards.Where(IsCurrentDropletChainCard)
            .OrderBy(GetDropletCostPriority).ToList();
        List<ClientCard> costs = twoCardBreakthrough ? chainCosts
            .Concat(cards.Where(IsDropletCostCandidate)
                .Where(c => !chainCosts.Contains(c))
                .OrderBy(GetDropletCostPriority))
            .ToList() : cards.Where(IsDropletCostCandidate)
                .OrderBy(GetDropletCostPriority).ToList();
        // If a chained card was negated and left the field before the
        // selection request, it is no longer a legal cost. Prefer the
        // remaining eligible cards instead of retaining a stale object.
        if (twoCardBreakthrough && chainCosts.Count < 2)
        {
            desired = Math.Min(max, Math.Max(min, 2));
        }
        desired = Math.Min(desired, costs.Count);
        if (desired < min)
        {
            return null;
        }
        IList<ClientCard> selected = SelectCount(costs, cards, min, max, desired);
        _dropletCostCount = selected == null ? 0 : selected.Count;
        return selected;
    }

    private bool ForbiddenDropletActivate()
    {
        List<ClientCard> enemyTargets = GetDropletTargetMonsters();
        if (enemyTargets.Count == 0)
        {
            return false;
        }

        ChainInfo lastChain = Duel.CurrentChainInfo.LastOrDefault();
        ClientCard respondingMonster = GetChainSourceCard(lastChain);
        bool respondingToEnemyFieldMonster = respondingMonster != null &&
            respondingMonster.IsFaceup() && respondingMonster.HasType(CardType.Effect) &&
            !respondingMonster.IsDisabled();
        bool respondingToOwnFieldSpell = lastChain != null && lastChain.ActivatePlayer == 0 &&
            (lastChain.ActivateType & (int)CardType.Spell) != 0 &&
            lastChain.HasLocation(CardLocation.SpellZone | CardLocation.FieldZone);
        bool respondingToOwnQuickPlay = lastChain != null && lastChain.ActivatePlayer == 0 &&
            lastChain.HasType(CardType.QuickPlay);
        bool respondingToOwnSmallRadiant = lastChain != null && lastChain.ActivatePlayer == 0 &&
            lastChain.HasType(CardType.Monster) &&
            lastChain.IsActivateCode(CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs, CardId.RadiantTyphoonMeghala);
        if (Duel.Player == 0 && !respondingToOwnQuickPlay && !respondingToOwnSmallRadiant)
        {
            return false;
        }
        if (!respondingToEnemyFieldMonster && !respondingToOwnFieldSpell && !respondingToOwnQuickPlay &&
            !respondingToOwnSmallRadiant)
        {
            return false;
        }

        if (Duel.Player == 0 && !Enemy.GetMonsters().Any(c => c.IsFaceup() &&
            (c.IsExtraCard() || c.Attack >= 2500)))
        {
            return false;
        }

        if (CanUseTwoCardDropletBreakthrough() && enemyTargets.Count < 2)
        {
            return false;
        }

        return Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.GetSpells())
            .Any(IsDropletCostCandidate);
    }

    private bool TwoCardDropletBreakthroughActivate()
    {
        return CanUseTwoCardDropletBreakthrough() && ForbiddenDropletActivate();
    }

    private bool CanUseTwoCardDropletBreakthrough()
    {
        return IsGoingSecondBreakthroughTurn() &&
            GetOwnDropletChainCards().Count >= 2 &&
            GetDropletTargetMonsters().Count >= 2;
    }

    private bool ShouldContinueTwoCardDropletChain()
    {
        return IsGoingSecondBreakthroughTurn() && Bot.HasInHand(CardId.ForbiddenDroplet) &&
            GetOwnDropletChainCards().Count == 1 &&
            GetDropletTargetMonsters().Count >= 2 &&
            Card != null && !Duel.CurrentChain.Contains(Card);
    }

    private bool IsTwoCardDropletChainComplete()
    {
        return IsGoingSecondBreakthroughTurn() &&
            GetOwnDropletChainCards().Count >= 2 &&
            GetDropletTargetMonsters().Count >= 2;
    }

    private bool IsGoingSecondBreakthroughTurn()
    {
        return !Duel.IsFirst && Duel.Player == 0 && Duel.Turn > 1 && IsMainPhase();
    }

    private List<ClientCard> GetDropletTargetMonsters()
    {
        return GetOrderedDropletTargets(Enemy.GetMonsters());
    }

    private List<ClientCard> GetOrderedDropletTargets(IEnumerable<ClientCard> cards)
    {
        ClientCard problem = Util.GetProblematicEnemyMonster(0, false);
        return cards.Where(c => c != null && c.Controller == 1 && c.IsFaceup() &&
                c.HasType(CardType.Effect) && !c.IsDisabled())
            .OrderByDescending(c => c == problem)
            .ThenByDescending(c => c.IsFloodgate() || c.IsMonsterDangerous() ||
                c.IsMonsterInvincible() || c.IsMonsterShouldBeDisabledBeforeItUseEffect())
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense))
            .ToList();
    }

    private List<ClientCard> GetOwnDropletChainCards()
    {
        return Duel.CurrentChain.Where(IsDropletChainCostCandidate).Distinct().ToList();
    }

    private bool IsCurrentDropletChainCard(ClientCard card)
    {
        if (!IsDropletCostCandidate(card))
        {
            return false;
        }

        return Duel.CurrentChain.Any(chainCard =>
            IsDropletChainCostCandidate(chainCard) && AreSameVisibleCard(chainCard, card));
    }

    private bool IsDropletChainCostCandidate(ClientCard card)
    {
        return card != null && card.Controller == 0 &&
            !card.IsCode(CardId.ForbiddenDroplet, CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonMandate) && !card.IsFacedown() &&
            (card.Location == CardLocation.Hand || card.IsOnField());
    }

    private bool AreSameVisibleCard(ClientCard first, ClientCard second) => first.MatchesSnapshot(second);
}
