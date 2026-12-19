namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private protected ClientCard ChooseThreateningMonster(int attack, Func<ClientCard, bool> eligible,
        Func<ClientCard, bool> priority)
    {
        var monsters = Enemy.MonsterZone.Where(c => c != null && eligible(c)).OrderByDescending(c => c.Attack).ToList();
        var threats = monsters.Where(priority).ToList();
        var visible = threats.Where(c => c.Data != null && c.IsFaceup()).ToList();
        var first = visible.FirstOrDefault(c => c.IsFloodgate())
            ?? visible.FirstOrDefault(c => c.IsMonsterDangerous())
            ?? visible.FirstOrDefault(c => c.IsMonsterInvincible())
            ?? threats.FirstOrDefault(c => c.Data != null && c.EquipCards.Count > 0)
            ?? threats.FirstOrDefault(IsPriorityMonster);
        if (first != null || attack < 0) return first;

        int threshold = attack == 0 ? Util.GetBestAttack(Bot) : attack;
        return monsters.FirstOrDefault(c => c.IsAttack() && c.GetDefensePower() > 0 && c.GetDefensePower() >= threshold);
    }

    private protected ClientCard FallbackEnemyMonster(bool onlyFaceup, bool canBeTarget)
    {
        var best = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
        if (best != null || onlyFaceup) return best;
        var others = Enemy.GetMonsters().Where(c => !canBeTarget || !c.IsShouldNotBeTarget()).ToList();
        return others.Count == 0 ? null : Util.ShuffleList(others)[0];
    }

    private protected List<ClientCard> AppendNormalTargets(List<ClientCard> targets, List<ClientCard> placed,
        Func<ClientCard, bool> eligible)
    {
        var others = Enemy.GetMonsters().Where(c => !targets.Contains(c) && eligible(c)).ToList();
        var spells = Enemy.GetSpells().Where(c => !targets.Contains(c) && eligible(c)).ToList();
        targets.AddRange(others.Where(c => c.IsFaceup()).OrderByDescending(c => c.Attack));
        targets.AddRange(Util.ShuffleList(spells.Where(placed.Contains).ToList()));
        targets.AddRange(Util.ShuffleList(spells.Where(c => !placed.Contains(c)).ToList()));
        targets.AddRange(Util.ShuffleList(others.Where(c => c.IsFacedown()).ToList()));
        return targets;
    }

    /// <summary>按卡号优先级取素材。同名时先用低攻击力的卡，别名命中也只能选同一张卡一次。</summary>
    private protected static IList<ClientCard> RankMaterialsByCode(IList<int> cardsId, IList<ClientCard> cardsList,
        bool uniqueId = true, bool alias = true)
    {
        if (cardsId is not { Count: > 0 } || cardsList is not { Count: > 0 }) return [];
        List<ClientCard> result = [];
        foreach (int id in cardsId)
        {
            var matches = cardsList.Where(c => c != null && (c.Id == id || alias && c.Alias != 0 && c.Alias == id))
                .OrderBy(c => c.Attack);
            foreach (var card in matches)
            {
                if (!result.Contains(card)) result.Add(card);
                if (uniqueId) break;
            }
        }
        return result;
    }

    private protected bool ResolveAvramaxRemoval()
    {
        if (Card.Location != CardLocation.Grave) return true;
        var targets = Enemy.GetMonsters();
        targets.Sort(CardContainer.CompareCardAttack);
        targets.Reverse();
        targets.AddRange(Enemy.GetSpells());
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }
}
