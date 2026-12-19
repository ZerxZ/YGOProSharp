namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private IList<ClientCard> SelectMarineEidolonTargets(ChainInfo chain,
        IList<ClientCard> cards, int min, int max)
    {
        ClientCard enemyTarget = GetMarineEidolonEnemyTarget(cards);
        ClientCard ownTarget = GetMarineEidolonOwnTarget(cards);
        bool enemyTargetAlreadySelected = chain != null && chain.Targets.Any(c =>
            c != null && c.Controller == 1 && c.IsMonster() && c.IsFaceup() &&
            c.Attack >= 2000);

        // The card script can request the two targets separately. Select the
        // opponent target first, then the face-up Radiant Typhoon target in
        // the next request. If both are in one candidate list, preserve the
        // same order in a single response.
        if (!enemyTargetAlreadySelected && enemyTarget != null)
        {
            if (ownTarget != null && min <= 2 && max >= 2)
            {
                return new List<ClientCard> { enemyTarget, ownTarget };
            }
            return SelectCount(new List<ClientCard> { enemyTarget }, cards, min, max, 1);
        }

        if (ownTarget != null)
        {
            return SelectCount(new List<ClientCard> { ownTarget }, cards, min, max, 1);
        }
        return null;
    }

    private ClientCard GetMarineEidolonOwnTarget(IEnumerable<ClientCard> source)
    {
        return source.Where(c => c != null && c.Controller == 0 && IsRadiantMonster(c))
            .Where(c => !c.IsShouldNotBeTarget())
            .OrderBy(GetMarineEidolonOwnTargetPriority)
            .ThenBy(GetMaterialPriority)
            .FirstOrDefault();
    }

    private ClientCard GetMarineEidolonEnemyTarget(IEnumerable<ClientCard> source)
    {
        return source.Where(c => c != null && c.Controller == 1 && c.IsMonster() && c.IsFaceup() &&
                c.Attack >= 2000 && !c.IsShouldNotBeTarget())
            .OrderByDescending(c => c.Attack)
            .ThenByDescending(c => c.Defense)
            .FirstOrDefault();
    }

    private int GetMarineEidolonOwnTargetPriority(ClientCard card)
    {
        if (card == null)
        {
            return 100;
        }
        if (card.IsCode(CardId.RadiantTyphoonDachs))
        {
            return 0;
        }
        if (card.IsCode(CardId.RadiantTyphoonSwen))
        {
            return 1;
        }
        if (card.IsCode(CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            return 2;
        }
        if (card.IsCode(CardId.RadiantTyphoonKrosea))
        {
            return 3;
        }
        if (card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            return 4;
        }
        return 5;
    }

    private bool IsOpponentMonsterEffectChain(ChainInfo chain)
    {
        return chain != null && chain.ActivatePlayer == 1 &&
            (chain.ActivateType & (int)CardType.Monster) != 0 &&
            chain.HasLocation(CardLocation.MonsterZone);
    }

    private ClientCard GetChainSourceCard(ChainInfo chain)
    {
        if (!IsOpponentMonsterEffectChain(chain))
        {
            return null;
        }

        ClientCard source = Enemy.GetMonsters().FirstOrDefault(c => c != null &&
            c.Location == chain.ActivateLocation && c.Sequence == chain.ActivateSequence);
        if (source != null)
        {
            return source;
        }
        return Enemy.GetMonsters().FirstOrDefault(c => c == chain.RelatedCard);
    }

    private ClientCard GetResolvingOpponentMonsterEffectSource()
    {
        int end = Duel.CurrentChainInfo.Count;
        if (Duel.SolvingChainIndex > 0)
        {
            end = Math.Min(end, Duel.SolvingChainIndex - 1);
        }

        for (int i = end - 1; i >= 0; --i)
        {
            ClientCard source = GetChainSourceCard(Duel.CurrentChainInfo[i]);
            if (source != null)
            {
                return source;
            }
        }
        return null;
    }

    private ClientCard FindMatchingCard(IList<ClientCard> cards, ClientCard source)
    {
        if (source == null)
        {
            return null;
        }
        ClientCard exact = cards.FirstOrDefault(c => c == source);
        if (exact != null)
        {
            return exact;
        }
        return cards.FirstOrDefault(c => c != null && c.Controller == source.Controller &&
            c.Location == source.Location && c.Sequence == source.Sequence);
    }
}
