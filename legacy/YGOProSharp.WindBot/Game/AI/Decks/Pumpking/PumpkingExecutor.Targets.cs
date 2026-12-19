namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private List<ClientCard> GetEnemyFieldPriority(IEnumerable<ClientCard> source = null, bool targetableOnly = true)
    {
        List<ClientCard> pool = (source ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
            .Where(c => c != null && c.Controller == 1 && c.IsOnField())
            .ToList();

        if (targetableOnly)
            pool.RemoveAll(c => c.IsShouldNotBeTarget());

        List<ClientCard> result = new List<ClientCard>();
        ClientCard last = Util.GetLastChainCard();
        if (last != null && pool.Contains(last) && !last.IsDisabled())
            result.Add(last);

        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup() && !c.IsDisabled()
                && c.IsMonsterShouldBeDisabledBeforeItUseEffect())
            .OrderByDescending(c => c.GetDefensePower()));

        result.AddRange(pool.Where(c => c.IsSpell() || c.IsTrap())
            .Where(c => c.IsFaceup() && c.HasType(CardType.Field | CardType.Continuous | CardType.Equip)));

        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
            .OrderByDescending(c => c.GetDefensePower()));
        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap()) && c.IsFacedown()));
        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
        result.AddRange(pool);

        return result.Distinct().ToList();
    }

    private List<ClientCard> GetGreatPumpkingEnemyBouncePriority(
        IEnumerable<ClientCard> source = null)
    {
        List<ClientCard> pool = (source
                ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
            .Where(c => c != null
                && c.Controller == 1
                && c.IsOnField()
                && !c.IsShouldNotBeTarget())
            .ToList();

        List<ClientCard> result = new List<ClientCard>();

        result.AddRange(pool.Where(c => c.IsMonster()
                && c.IsFaceup()
                && !c.IsDisabled()
                && (IsKnownLiveNegateMonster(c)
                    || c.IsFloodgate()
                    || c.IsMonsterDangerous()
                    || c.IsMonsterInvincible()
                    || c.IsMonsterShouldBeDisabledBeforeItUseEffect()))
            .OrderByDescending(c => IsKnownLiveNegateMonster(c))
            .ThenByDescending(c => c.IsFloodgate())
            .ThenByDescending(c => c.GetDefensePower()));

        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
            && c.IsFaceup()
            && c.IsFloodgate()));

        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
            && c.IsFacedown()));

        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
            .OrderByDescending(c => c.GetDefensePower()));
        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
            && c.IsFaceup()));
        result.AddRange(pool);

        return result.Distinct().ToList();
    }

    private bool IsKnownLiveNegateMonster(ClientCard card)
    {
        return card != null
            && card.Controller == 1
            && card.Location == CardLocation.MonsterZone
            && card.IsFaceup()
            && !card.IsDisabled()
            && card.IsCode(
                CardId.Varudras,
                CardId.EvolzarLars,
                CardId.OfficiatorOfDoomSamuel,
                CardId.DoomkingBalerdroch,
                CardId.CrystalWingSynchroDragon);
    }

    private List<ClientCard> GetEldlichHandTargetPriority(
        IEnumerable<ClientCard> source)
    {
        List<ClientCard> pool = (source ?? Enemy.GetMonsters().Concat(Enemy.GetSpells()))
            .Where(c => c != null
                && c.Controller == 1
                && c.IsOnField()
                && !c.IsShouldNotBeTarget())
            .ToList();

        List<ClientCard> result = new List<ClientCard>();
        ClientCard last = Util.GetLastChainCard();
        if (last != null && pool.Contains(last) && last.IsMonster()
            && last.IsFaceup() && !last.IsDisabled())
        {
            result.Add(last);
        }

        result.AddRange(pool.Where(IsKnownLiveNegateMonster)
            .OrderByDescending(c => c.GetDefensePower()));
        result.AddRange(pool.Where(c => c.IsMonster()
                && c.IsFaceup()
                && !c.IsDisabled()
                && (c.IsMonsterShouldBeDisabledBeforeItUseEffect()
                    || c.IsFloodgate()
                    || c.IsMonsterDangerous()
                    || c.IsMonsterInvincible()))
            .OrderByDescending(c => c.GetDefensePower()));

        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap())
            && c.IsFaceup()
            && (c.IsFloodgate()
                || c.HasType(CardType.Field | CardType.Continuous | CardType.Equip))));
        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFaceup())
            .OrderByDescending(c => c.GetDefensePower()));
        result.AddRange(pool.Where(c => (c.IsSpell() || c.IsTrap()) && c.IsFacedown()));
        result.AddRange(pool.Where(c => c.IsMonster() && c.IsFacedown()));
        result.AddRange(pool);

        return result.Distinct().ToList();
    }

    private IList<ClientCard> SelectEldlichHandFieldTarget(
        IList<ClientCard> cards, int min, int max)
    {
        if (cards == null || min <= 0)
            return null;

        List<ClientCard> result = GetEldlichHandTargetPriority(cards)
            .Where(cards.Contains)
            .ToList();
        if (result.Count < min)
            return null;

        int take = Math.Min(min, Math.Min(max, result.Count));
        return result.Take(take).ToList();
    }

    private List<ClientCard> GetEnemyGravePriority(IEnumerable<ClientCard> source = null)
    {
        List<ClientCard> pool = (source ?? Enemy.Graveyard)
            .Where(c => c != null && c.Controller == 1 && c.Location == CardLocation.Grave)
            .ToList();

        ClientCard chainTarget = Duel.ChainTargets.LastOrDefault(c => c != null && pool.Contains(c));
        List<ClientCard> result = new List<ClientCard>();
        if (chainTarget != null)
            result.Add(chainTarget);

        result.AddRange(pool.Where(c => c.IsMonster() && c.HasType(CardType.Effect))
            .OrderByDescending(c => c.Attack));
        result.AddRange(pool.Where(c => c.IsSpell() || c.IsTrap()));
        result.AddRange(pool);
        return result.Distinct().ToList();
    }

    private IList<ClientCard> SelectByIdPriority(
        IList<ClientCard> cards,
        int min,
        int max,
        params int[] ids)
    {
        List<ClientCard> result = new List<ClientCard>();
        foreach (int id in ids)
        {
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(id));
            if (target != null && !result.Contains(target))
                result.Add(target);
            if (result.Count >= max)
                break;
        }
        return Util.CheckSelectCount(result, cards, min, max);
    }

    private IList<ClientCard> SelectHublotXyzTarget(
        IList<ClientCard> cards,
        int min,
        int max,
        params int[] ids)
    {
        IList<ClientCard> selected = SelectByIdPriority(cards, min, max, ids);
        ClientCard target = selected != null ? selected.FirstOrDefault() : null;
        selectedHublotXyzId = target != null ? target.Id : 0;
        return selected;
    }

    private IList<ClientCard> SelectEnemyField(
        IList<ClientCard> cards,
        int min,
        int max,
        bool targetableOnly = true)
    {
        List<ClientCard> result = GetEnemyFieldPriority(cards, targetableOnly)
            .Where(cards.Contains)
            .Take(max)
            .ToList();
        return Util.CheckSelectCount(result, cards, min, max);
    }

    private IList<ClientCard> SelectEnemyGrave(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> result = GetEnemyGravePriority(cards)
            .Where(cards.Contains)
            .Take(max)
            .ToList();
        return Util.CheckSelectCount(result, cards, min, max);
    }
}
