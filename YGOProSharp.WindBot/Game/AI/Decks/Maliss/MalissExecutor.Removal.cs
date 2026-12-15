namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool IsPreferredRemovalTiming()
    {
        if (Duel.Player != 1) return false;
        if (_prefWindowTTL > 0) return true;
        if (_oppJustActivatedPersistentSpell || _oppJustSummoned || _oppJustSet) return true;

        return false;
    }

    private void ConsumePreferredWindow()
    {
        _prefWindowTTL = 0;
        _oppJustActivatedPersistentSpell = false;
        _oppJustSummoned = false;
        _oppJustSet = false;
    }

    private void RefreshNoChainWindows()
    {
        bool oppMain = (Duel.Player == 1) && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);

        int curMon = Enemy.GetMonsterCount();
        if (curMon > _enemyMonsterCountSnap)
        {
            _oppJustSummoned = true;
            if (oppMain) _prefWindowTTL = Math.Max(_prefWindowTTL, 2);
        }
        _enemyMonsterCountSnap = curMon;

        int curFD = Enemy.SpellZone.Count(c => c != null && c.IsFacedown());
        if (curFD > _enemyFacedownSTSnap)
        {
            _oppJustSet = true;
            if (oppMain) _prefWindowTTL = Math.Max(_prefWindowTTL, 2);
        }
        _enemyFacedownSTSnap = curFD;

        if (oppMain)
        {
            if (_prefWindowTTL > 0) _prefWindowTTL--;
            if (_prefWindowTTL == 0)
            {
                _oppJustActivatedPersistentSpell = false;
                _oppJustSummoned = false;
                _oppJustSet = false;
            }
        }
        else
        {
            _prefWindowTTL = 0;
            _oppJustActivatedPersistentSpell = false;
            _oppJustSummoned = false;
            _oppJustSet = false;
        }
    }

    private bool FirewallBounce_OnOppSummon()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (ActivateDescription != Util.GetStringId(CardId.FirewallDragon, 0))
            return false;

        if (Duel.LastSummonPlayer != 1)
            return false;

        var picks = new List<ClientCard>();

        var negateList = GetMonsterListForTargetNegate();
        if (negateList != null)
        {
            foreach (var c in negateList)
            {
                if (c == null) continue;
                if (c.Controller != 1) continue;
                if (!c.IsMonster()) continue;
                if (!c.IsFaceup()) continue;
                if (!picks.Contains(c))
                    picks.Add(c);
            }
        }
        foreach (var m in Enemy.GetMonsters().OrderByDescending(x => x.Attack))
        {
            if (m == null) continue;
            if (!m.IsMonster()) continue;
            if (!m.IsFaceup()) continue;
            if (!picks.Contains(m))
                picks.Add(m);
        }

        if (picks.Count == 0)
            return false;

        AI.SelectCard(picks);
        return true;
    }

    private bool Accesscode_OnSummon_AtkUp()
    {
        var list = new List<ClientCard>();
        int[] prefer = {
                            CardId.MalissQ_HeartsCrypter,
                            CardId.MalissQ_WhiteBinder,
                            CardId.MalissQ_RedRansom,
                            CardId.TranscodeTalker
                        };
        foreach (var id in prefer)
        {
            var hit = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(id));
            if (hit != null) list.Add(hit);
        }

        AI.SelectCard(list);
        return true;
    }

    private bool Accesscode_Destroy_Ignition()
    {
        if (ActivateDescription != Util.GetStringId(CardId.AccesscodeTalker, 1))
            return false;

        if (Enemy.GetFieldCount() == 0)
            return false;

        IEnumerable<ClientCard> costPool =
            (Bot.GetGraveyardMonsters() ?? Enumerable.Empty<ClientCard>())
                .Where(c => c.HasType(CardType.Link))
            .Concat((Bot.GetMonsters() ?? Enumerable.Empty<ClientCard>())
                .Where(c => c.HasType(CardType.Link) && c != Card));

        var costList = costPool
            .OrderBy(c => c.Location != CardLocation.Grave)
            .ThenBy(c => c.LinkCount)
            .ThenBy(c => c.Attack)
            .ToList();

        if (costList.Count == 0)
            return false;

        var targets = new List<ClientCard>();

        targets.AddRange(Enemy.GetSpells()
            .Where(s => s != null && s.IsFacedown()));
        targets.AddRange(Enemy.GetSpells()
            .Where(s => s != null && !s.IsFacedown()));
        targets.AddRange(Enemy.GetMonsters()
            .OrderByDescending(m => m.Attack));

        if (targets.Count == 0)
            return false;

        AI.SelectCard(costList);
        AI.SelectNextCard(targets);

        return true;
    }
}
