namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private List<ClientCard> GetOrderedEnemyCards(IEnumerable<ClientCard> source)
    {
        ClientCard problem = Util.GetProblematicEnemyCard(0, true);
        return source.Where(c => c != null).Distinct()
            .OrderByDescending(c => c == problem)
            .ThenByDescending(c => c.IsFaceup())
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense))
            .ToList();
    }

    private List<ClientCard> GetOrderedFallenTargets(IEnumerable<ClientCard> source)
    {
        ClientCard activeSource = GetLatestOpponentFieldCardForChain();
        List<ClientCard> candidates = source.Where(c => !IsAlreadyHandledByMysticalSpaceTyphoon(c))
            .Where(IsWorthwhileFallenTarget)
            .Distinct().ToList();

        return candidates
            .OrderByDescending(c => AreSameVisibleCard(c, activeSource))
            .ThenByDescending(c => c.IsMonster() && c.IsExtraCard())
            .ThenByDescending(c => c.IsMonster() &&
                (c.IsFloodgate() || c.IsMonsterDangerous() ||
                    c.IsMonsterShouldBeDisabledBeforeItUseEffect()))
            .ThenByDescending(c => c.HasType(CardType.Field | CardType.Continuous))
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense))
            .ToList();
    }

    private bool IsAlreadyHandledByMysticalSpaceTyphoon(ClientCard card)
    {
        if (card == null || _mysticalSpaceTyphoonTarget == null ||
            !AreSameVisibleCard(card, _mysticalSpaceTyphoonTarget) ||
            !_mysticalSpaceTyphoonTarget.IsOnField())
        {
            return false;
        }

        for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
        {
            ChainInfo chain = Duel.CurrentChainInfo[i];
            if (chain.ActivatePlayer == 0 && chain.IsActivateCode(CardId.MysticalSpaceTyphoon) &&
                !Duel.NegatedChainIndexList.Contains(i + 1))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsWorthwhileFallenTarget(ClientCard card)
    {
        if (card == null || card.Controller != 1 || !card.IsFaceup() ||
            card.IsShouldNotBeTarget() || card.IsDisabled())
        {
            return false;
        }

        if (card.IsMonster())
        {
            return !card.IsShouldNotBeMonsterTarget() &&
                (card.IsExtraCard() || card.IsFloodgate() || card.IsMonsterDangerous() ||
                    card.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
                    (card.Attack + card.Defense >= 2700 &&
                        (card.Attack >= 1800 || card.Defense >= 2100)));
        }

        // Destroying a normal/Quick-Play Spell or a normal Trap after it
        // has been activated usually does not negate its effect. Keep The
        // Fallen for persistent field cards that retain value on the field.
        return !card.IsShouldNotBeSpellTrapTarget() &&
            card.HasType(CardType.Field | CardType.Continuous);
    }

    private bool IsEcclesiaFusionTarget(ClientCard card)
    {
        return card != null && card.Controller == 0 &&
            (card.Location == CardLocation.Grave || card.Location == CardLocation.Removed) &&
            card.Level == 8 && card.HasType(CardType.Fusion) &&
            !card.IsShouldNotBeTarget();
    }

    private bool IsEcclesiaFieldTarget(ClientCard card)
    {
        if (card == null || !card.IsOnField() || card.IsShouldNotBeTarget())
        {
            return false;
        }

        if (IsEcclesiaMonsterCard(card))
        {
            return !card.IsShouldNotBeMonsterTarget();
        }
        return !card.IsShouldNotBeSpellTrapTarget();
    }

    private bool IsEcclesiaMonsterCard(ClientCard card)
    {
        // A facedown monster may have Type == 0, but its monster-zone
        // location is still public protocol information.
        return card != null && (card.IsMonster() || card.Location == CardLocation.MonsterZone);
    }

    private bool IsEcclesiaThreateningExtraMonster(ClientCard card)
    {
        if (!IsEcclesiaFieldTarget(card) || card.Controller != 1 ||
            !card.IsMonster() || !card.IsFaceup() ||
            !card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
        {
            return false;
        }

        ClientCard problem = Util.GetProblematicEnemyMonster(0, true);
        return card == problem || card.IsMonsterDangerous() || card.IsMonsterInvincible() ||
            card.IsFloodgate() || card.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
            card.Attack >= 2500;
    }

    private List<ClientCard> GetOrderedEcclesiaFieldTargets(IEnumerable<ClientCard> source)
    {
        List<ClientCard> candidates = source.Where(IsEcclesiaFieldTarget).Distinct().ToList();
        List<ClientCard> result = new List<ClientCard>();

        result.AddRange(candidates.Where(IsEcclesiaThreateningExtraMonster)
            .OrderByDescending(c => Math.Max(c.Attack, c.Defense)));
        result.AddRange(candidates.Where(c => c.Controller == 1 && !IsEcclesiaMonsterCard(c) && c.IsFacedown()));
        result.AddRange(candidates.Where(c => c.Controller == 1 && IsEcclesiaMonsterCard(c) &&
            !IsEcclesiaThreateningExtraMonster(c))
            .OrderByDescending(c => Math.Max(c.Attack, c.Defense)));
        result.AddRange(candidates.Where(c => c.Controller == 1 && !IsEcclesiaMonsterCard(c) && !c.IsFacedown())
            .OrderByDescending(c => Math.Max(c.Attack, c.Defense)));
        result.AddRange(candidates.Where(c => c.Controller == 0)
            .OrderBy(GetMaterialPriority));
        return result.Distinct().ToList();
    }
}
