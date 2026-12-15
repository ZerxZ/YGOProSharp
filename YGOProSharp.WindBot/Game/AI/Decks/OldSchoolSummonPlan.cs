namespace WindBot.Game.AI.Decks;

/// <summary>检查额外通召是否有用，每回合只尝试一次二重召唤。</summary>
internal sealed class OldSchoolSummonPlan(Duel duel)
{
    private int _lastDoubleSummon;

    internal bool DoubleSummon()
    {
        if (_lastDoubleSummon == duel.Turn || !HasSecondSummon())
            return false;
        _lastDoubleSummon = duel.Turn;
        return true;
    }

    private bool HasSecondSummon()
    {
        var summons = duel.MainPhase.SummonableCards;
        if (summons.Count == 0)
            return false;

        // 同一张卡的多条召唤手续只算一次。
        var first = summons[0];
        foreach (var candidate in summons)
            if (candidate != first)
                return true;

        // 唯一能先召唤的下级可以解放给五星或六星，不能单独承担两份解放。
        if (first.Level is < 1 or > 4)
            return false;
        foreach (var other in duel.Fields[0].Hand)
            if (other.IsMonster() && other.Level is 5 or 6 && other.Attack > first.Attack)
                return true;
        return false;
    }
}
