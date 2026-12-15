namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    // ===== 怪兽效果 =====
    // 混沌巫师效果：除外1只表侧怪兽；发动效果的回合自身不能攻击
    private bool ChaosSorcererActivate()
    {
        List<ClientCard> candidates = Enemy.GetMonsters()
            .Where(c => c.IsFaceup() && !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeMonsterTarget())
            .ToList();
        ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
        if (!candidates.Contains(problematic)) problematic = null;
        ClientCard target = problematic ??
            candidates.OrderByDescending(c => c.GetDefensePower()).FirstOrDefault();

        if (target == null) return false;

        bool shouldBanish = problematic != null ||
            target.IsMonsterDangerous() ||
            target.IsMonsterInvincible() ||
            target.GetDefensePower() >= Card.Attack ||
            Duel.Phase == DuelPhase.Main2;
        if (!shouldBanish) return false;

        AI.SelectCard(target);
        return true;
    }

    // 魔导战士破坏者效果：消耗魔力计数器破坏对方最优魔法/陷阱
    private bool BreakerActivate()
    {
        if (Duel.LastSummonedCards.Contains(Card) && Card.Attack <= 1600)
            return true;

        ClientCard target = GetHighPriorityEnemyEquipSpellTarget(true) ??
            Util.GetBestEnemySpell(true);
        if (target != null && (target.IsShouldNotBeTarget() ||
            target.IsShouldNotBeMonsterTarget()))
            target = null;
        if (target == null)
            target = Enemy.GetSpells()
                .FirstOrDefault(c => c.IsFacedown() && !c.IsShouldNotBeTarget() &&
                    !c.IsShouldNotBeMonsterTarget());
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }
        return false;
    }

    private bool ExiledForceActivate()
    {
        List<ClientCard> candidates = Enemy.GetMonsters()
            .Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .ToList();
        if (candidates.Count == 0) return false;

        ClientCard target = candidates
            .OrderByDescending(c => c.IsMonsterDangerous())
            .ThenByDescending(c => c.IsMonsterInvincible())
            .ThenByDescending(c => c.IsFaceup())
            .ThenByDescending(c => c.GetDefensePower())
            .First();
        int bestAttack = Math.Max(Card.Attack, Util.GetBestAttack(Bot));
        bool worthwhile = target.IsMonsterDangerous() ||
            target.IsMonsterInvincible() ||
            target.GetDefensePower() >= bestAttack;
        if (!worthwhile) return false;

        AI.SelectCard(target);
        return true;
    }

    private bool MagicianOfFaithSet()
    {
        return Bot.Graveyard.Any(c => c.IsSpell()) ||
            Bot.GetSpells().Any(c => c.IsFacedown() && c.HasType(CardType.QuickPlay));
    }

    // 杀人番茄被战斗破坏效果：从牌组特殊召唤暗属性怪兽（攻击力≤1500）
    private bool MysticTomatoActivate()
    {
        // 月读命不能特殊召唤，不是杀人番茄的合法选择
        AI.SelectCard(
            CardId.Sangan,
            CardId.SpiritReaper,
            CardId.MysticTomato
        );
        return true;
    }

    // 异次元的女战士：伤害计算后除外自身与战斗对象
    private bool DDWarriorLadyActivate()
    {
        ClientCard battlingEnemy = Enemy.BattlingMonster;
        if (battlingEnemy == null) return false;

        return battlingEnemy.IsMonsterDangerous() ||
            battlingEnemy.IsMonsterInvincible() ||
            battlingEnemy.GetDefensePower() >= Card.Attack;
    }
}
