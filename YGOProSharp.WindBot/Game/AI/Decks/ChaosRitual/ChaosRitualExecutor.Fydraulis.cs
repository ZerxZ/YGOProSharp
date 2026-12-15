namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectFydraulisCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        return hint switch
        {
            HintMsg.Confirm => SelectFydraulisReveal(prompt),
            HintMsg.ToGrave => SelectFydraulisSynchroToGrave(cards, min, max),
            HintMsg.Destroy or HintMsg.Target => SelectFydraulisTarget(prompt),
            _ => null
        };
    }

    private IList<ClientCard> SelectFydraulisReveal(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> candidates = cards.Where(c => c != null &&
            c.HasType(CardType.Synchro)).ToList();
        _pendingFydraulisSynchroToGraveId =
            GetPreferredFydraulisSynchroToGraveId(candidates);

        List<ClientCard> synchros = new List<ClientCard>();
        if (_pendingFydraulisSynchroToGraveId != 0)
        {
            ClientCard payload = candidates.FirstOrDefault(c =>
                c.IsCode(_pendingFydraulisSynchroToGraveId));
            if (payload != null)
                synchros.Add(payload);
        }
        synchros.AddRange(candidates.Where(c => !synchros.Contains(c))
            .OrderBy(c => c.Attack));
        synchros = synchros.Take(Math.Min(5, max)).ToList();
        if (synchros.Count >= min)
            return Util.CheckSelectCount(synchros, cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectFydraulisTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> ordered = GetOrderedFydraulisTargets(
            cards.Where(c => c.Controller == 1 && c.IsMonster()));
        IEnumerable<ClientCard> fallback = cards.Where(c => c != null &&
            c.Controller == 1 && c.IsMonster() && !ordered.Contains(c))
            .OrderByDescending(GetFydraulisTargetPriority)
            .ThenByDescending(c => c.GetDefensePower());

        // Our own strategic reservation remains selectable here.
        // Reservations made by The Fallen or another interaction are
        // still excluded. If the original monster left the field,
        // fall back to the best currently legal unreserved monster.
        List<ClientCard> candidates = new List<ClientCard>();
        if (_pendingFydraulisDestructionTarget != null &&
            cards.Contains(_pendingFydraulisDestructionTarget))
        {
            candidates.Add(_pendingFydraulisDestructionTarget);
        }
        candidates.AddRange(ordered.Concat(fallback).Where(c =>
            c != _pendingFydraulisDestructionTarget &&
            !IsOpponentTargetReserved(c)));
        return SelectCount(candidates, cards, min, max, 1);
    }

    private bool FydraulisHarmoniaActivate()
    {
        if (ShouldWaitForGallantThief() || Card.Location != CardLocation.Hand ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // Use the activation snapshot instead of the mutable live card.
        // The opponent's monster may already have left the field as cost,
        // while its effect was still legally activated from the field.
        ChainInfo latest = GetLatestChainInfo();
        if (!IsOpponentMonsterEffectChain(latest))
            return false;

        ClientCard source = GetChainSourceCard(latest);
        if (source != null && source.IsDisabled())
            return false;

        List<ClientCard> synchros = Bot.ExtraDeck.Where(c => c != null &&
            c.HasType(CardType.Synchro)).ToList();
        if (synchros.Count >= 5)
        {
            // Executor conditions may be queried more than once for the
            // same response. Reuse the first accepted reservation instead
            // of moving it to the next monster on every query.
            if (_pendingFydraulisDestructionTarget != null &&
                Enemy.GetMonsters().Contains(_pendingFydraulisDestructionTarget))
                return true;

            ClientCard target = GetOrderedFydraulisTargets(Enemy.GetMonsters())
                .FirstOrDefault(c => !IsOpponentTargetReserved(c));
            if (target == null)
                return false;

            _pendingFydraulisDestructionTarget = target;
            _reservedOpponentTargets.Add(target);
            return true;
        }

        // Three revealed Synchros still unlock the send-to-Graveyard
        // payload. Spend the card only when that payload has an immediate
        // strategic purpose; with one or two Synchros, reserve it for an
        // emergency body on an otherwise empty field.
        if (synchros.Count >= 3)
            return GetPreferredFydraulisSynchroToGraveId(synchros) != 0;
        return synchros.Count > 0 && Bot.GetMonsterCount() == 0 &&
            Enemy.GetMonsterCount() > 0;
    }

    private IList<ClientCard> SelectFydraulisSynchroToGrave(IList<ClientCard> cards,
        int min, int max)
    {
        int preferredId = _pendingFydraulisSynchroToGraveId;
        if (preferredId == 0 || !cards.Any(c => c != null &&
            c.IsCode(preferredId)))
        {
            preferredId = GetPreferredFydraulisSynchroToGraveId(cards);
        }

        _pendingFydraulisSynchroToGraveId = 0;
        if (preferredId != 0)
        {
            IList<ClientCard> selected = SelectPreferredIds(cards, min, max,
                preferredId);
            if (selected != null)
                return selected;
        }
        return SelectCount(cards.Where(c => c != null && c.HasType(CardType.Synchro))
            .OrderBy(c => c.Attack), cards, min, max, 1);
    }

    private int GetPreferredFydraulisSynchroToGraveId(
        IEnumerable<ClientCard> available)
    {
        List<ClientCard> candidates = available.Where(c => c != null &&
            c.HasType(CardType.Synchro)).ToList();
        List<int> preferredIds = new List<int>();
        int enemyMonsterCount = Enemy.GetMonsterCount();
        if (enemyMonsterCount >= 2 &&
            (HasDuplicateCardInHand() || !CanActivatePurulia()))
        {
            preferredIds.Add(CardId.EnigmasterPackbit);
        }
        if (enemyMonsterCount >= 2)
            preferredIds.Add(CardId.GoldenCloudBeastMalong);
        if (_ownMonsterReleasedToGraveThisTurn)
            preferredIds.Add(CardId.StardustDragonVictimSanctuary);
        if (!Bot.Hand.Any(IsRitualMonster))
            preferredIds.Add(CardId.HeraldOfTheArcLight);
        if (enemyMonsterCount == 1)
            preferredIds.Add(CardId.WindPegasusIgnister);

        return preferredIds.FirstOrDefault(id =>
            candidates.Any(c => c.IsCode(id)));
    }
}
