namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private List<ClientCard> GetEnemyTargetPriority(IEnumerable<ClientCard> candidates)
    {
        var available = candidates.Where(card => card is { Controller: 1 }).ToList();
        var preferred = new[] { Util.GetProblematicEnemyCard(), Util.GetBestEnemyMonster(), Util.GetBestEnemySpell() };
        return preferred.Where(available.Contains)
            .Concat(available.OrderByDescending(card => card.IsFaceup())
                .ThenByDescending(card => card.IsMonster())
                .ThenByDescending(card => card.GetDefensePower()))
            .Distinct().ToList();
    }

    private IEnumerable<ClientCard> SpecialSummonedAttackers() =>
        Enemy.GetFaceupMonsters().Where(card => card.IsAttack() && card.IsSpecialSummoned);

    private bool HasTrishulaTargets()
    {
        int zones = (Enemy.GetFieldCount() > 0 ? 1 : 0)
            + (Enemy.GetHandCount() > 0 ? 1 : 0)
            + (Enemy.Graveyard.Count > 0 ? 1 : 0);
        return zones >= 2;
    }
}
