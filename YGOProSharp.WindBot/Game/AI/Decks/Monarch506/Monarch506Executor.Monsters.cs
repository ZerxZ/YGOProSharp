namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool BreakerTheMagicalWarriorSummon()
    {
        return !OwnLightAndDarknessDragonCanNegate() &&
            (Enemy.GetSpellCount() > 0 ||
            Enemy.GetMonsterCount() == 0 ||
            !Util.IsAllEnemyBetterThanValue(1900, true));
    }

    private bool BreakerTheMagicalWarriorActivate()
    {
        // 放置魔力指示物的召唤成功效果没有目标，也会经过同一执行器。
        if (ActivateDescription ==
            Util.GetStringId(CardId.BreakerTheMagicalWarrior, 0) ||
            (ActivateDescription == -1 &&
            Duel.LastSummonedCards.Contains(Card) &&
            Card.Attack <= 1600))
            return true;

        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        ClientCard target = GetHighPriorityEnemyEquipSpellTarget(true) ??
            Util.GetBestEnemySpell(true);
        if (target != null &&
            (target.IsShouldNotBeTarget() ||
            target.IsShouldNotBeMonsterTarget()))
            target = null;
        if (target == null)
        {
            target = Enemy.GetSpells().FirstOrDefault(card =>
                card.IsFacedown() &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget());
        }
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    private bool NeoSpacianGrandMoleSummon()
    {
        return !OwnLightAndDarknessDragonCanNegate() &&
            Enemy.GetMonsters().Any(card =>
            card.IsMonsterDangerous() ||
            card.IsMonsterInvincible() ||
            card.GetDefensePower() >= 1800);
    }

    private bool NeoSpacianGrandMoleActivate()
    {
        ClientCard target = Enemy.BattlingMonster;
        return !OwnLightAndDarknessDragonCanNegate() &&
            target != null &&
            (target.IsMonsterDangerous() ||
            target.IsMonsterInvincible() ||
            target.GetDefensePower() >= Card.Attack);
    }

    private bool DDWarriorLadySummon()
    {
        return Enemy.GetMonsterCount() > 0 ||
            Enemy.GetMonsterCount() == 0 &&
            !Util.IsTurn1OrMain2();
    }

    private bool DDWarriorLadyActivate()
    {
        ClientCard target = Enemy.BattlingMonster;
        return !OwnLightAndDarknessDragonCanNegate() &&
            target != null &&
            (target.IsMonsterDangerous() ||
            target.IsMonsterInvincible() ||
            target.GetDefensePower() >= Card.Attack);
    }

    private bool SpiritReaperSummon()
    {
        return !OwnLightAndDarknessDragonCanNegate() &&
            Enemy.GetMonsterCount() == 0 &&
            !Util.IsTurn1OrMain2();
    }

    private bool TreebornFrogActivate()
    {
        return !OwnLightAndDarknessDragonCanNegate();
    }

    private bool DDCrowActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            Duel.LastChainPlayer != 1)
            return false;

        List<ClientCard> targets = Duel.LastChainTargets
            .Where(card =>
                card.Controller == 1 &&
                card.Location == CardLocation.Grave)
            .OrderByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.Attack)
            .ToList();
        if (targets.Count == 0)
            return false;

        AI.SelectCard(targets);
        return true;
    }
}
