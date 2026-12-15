namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool TrapDustshootActivate()
    {
        return !OwnLightAndDarknessDragonCanNegate();
    }

    private bool CrushCardVirusActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        bool protectVirus = Util.IsChainTarget(Card);
        // 削弱后的脚本会把对方受到的伤害归零至下个回合结束。
        if (UseNerfedCardEffects &&
            Duel.Player == 0 &&
            Duel.Phase < DuelPhase.Main2 &&
            !protectVirus)
            return false;

        // SelectTribute 不消费预选队列；发动判断必须按通用逻辑实际会选的
        // 最低攻击力怪兽评估，不能假设这里能指定三眼怪等费用。
        ClientCard tribute = Bot.GetMonsters()
            .Where(card =>
                card.HasAttribute(CardAttribute.Dark) &&
                card.Attack <= 1000)
            .OrderBy(card => card.Attack)
            .FirstOrDefault();
        if (tribute == null)
            return true; // 虽然没找到祭品但反正可以发动

        bool lowValueCost =
            IsLowValueTribute(tribute) ||
            tribute.IsCode(CardId.DestinyHEROFearMonger) ||
            tribute.IsCode(CardId.DDCrow) &&
            Enemy.GetGraveyardMonsters().Count == 0;
        bool strongMonster = Enemy.GetMonsters().Any(card =>
            card.IsFaceup() && card.Attack >= 1500);
        int handThreshold = UseNerfedCardEffects
            ? (lowValueCost ? 3 : 4)
            : (lowValueCost ? 2 : 3);
        bool worthwhile =
            protectVirus ||
            Enemy.Hand.Count >= handThreshold ||
            strongMonster ||
            Enemy.GetMonsterCount() >= 2;
        if (!worthwhile)
            return false;

        return true;
    }

    private bool MirrorForceActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        ClientCard attacker = Enemy.BattlingMonster;
        int attackPositionCount =
            Enemy.GetMonsters().Count(card => card.IsAttack());
        bool canTrade = Bot.BattlingMonster != null &&
            Bot.BattlingMonster.IsCode(
                CardId.Sangan,
                CardId.DestinyHEROFearMonger,
                CardId.SpiritReaper);
        bool lethalDamage = Bot.BattlingMonster != null &&
            Bot.BattlingMonster.IsAttack() &&
            attacker.Attack - Bot.BattlingMonster.Attack >= Bot.LifePoints;
        bool worthwhile =
            attackPositionCount >= 2 ||
            attacker.IsMonsterDangerous() ||
            attacker.IsCode(CardId.SpiritReaper) ||
            lethalDamage ||
            !canTrade &&
            (attacker.Attack >= 1800 ||
            Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints);
        return worthwhile && DefaultUniqueTrap();
    }

    private bool TorrentialTributeActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            Util.HasChainedTrap(0))
            return false;

        int enemyCount = Enemy.GetMonsterCount();
        int botCount = Bot.GetMonsterCount();
        if (enemyCount > 0 &&
            Enemy.GetMonsters().All(IsCardAlreadyHandledInCurrentChain))
            return false;

        bool dangerousSummon = Duel.LastSummonedCards.Any(card =>
            card.Controller == 1 &&
            (card.IsMonsterDangerous() || card.IsMonsterInvincible()));
        bool recoverableField = Bot.GetMonsters().All(card =>
            IsLowValueTribute(card) ||
            card.IsCode(
                CardId.DestinyHEROFearMonger,
                CardId.SpiritReaper));
        return dangerousSummon ||
            enemyCount >= 2 && enemyCount > botCount ||
            enemyCount > botCount && recoverableField ||
            Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints;
    }
}
