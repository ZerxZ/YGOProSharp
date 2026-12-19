namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    // ===== 魔法激活 =====
    // 大风暴：取得明确卡差，或必须处理表侧压制卡时激活
    private bool HeavyStormActivate()
    {
        int enemyCount = Enemy.GetSpellCount();
        int myCount = Bot.GetSpellCount() -
            (Card.Location == CardLocation.SpellZone ? 1 : 0);
        return enemyCount >= myCount + 2 || Enemy.SpellZone.GetFloodgate() != null;
    }

    private bool ConfiscationActivate()
    {
        return Bot.LifePoints > 1000;
    }

    // 抹杀之使徒：目标为对方背面防守怪兽
    private bool NoblemanActivate()
    {
        ClientCard target = Enemy.GetMonsters().FirstOrDefault(c => c.IsFacedown());
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }
        return false;
    }

    private bool MysticalSpaceTyphoonActivate()
    {
        ClientCard lastChainCard = Util.GetLastChainCard();
        bool equipTargetsSpiritReaper = lastChainCard != null &&
            lastChainCard.Controller == 1 &&
            lastChainCard.IsSpell() &&
            lastChainCard.HasType(CardType.Equip) &&
            Duel.LastChainTargets.Any(c => c.IsCode(CardId.SpiritReaper));
        if (equipTargetsSpiritReaper)
            return false;

        ClientCard equipTarget = GetHighPriorityEnemyEquipSpellTarget(false);
        if (equipTarget != null)
        {
            AI.SelectCard(equipTarget);
            return true;
        }

        ClientCard attacker = Duel.Phase == DuelPhase.BattleStep &&
            Bot.UnderAttack
            ? Enemy.BattlingMonster
            : null;
        equipTarget = attacker == null
            ? null
            : attacker.EquipCards.FirstOrDefault(c =>
                c.Controller == 1 &&
                !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeSpellTrapTarget());
        if (equipTarget != null)
        {
            AI.SelectCard(equipTarget);
            return true;
        }

        List<ClientCard> spells = Enemy.GetSpells();
        ClientCard target = Enemy.SpellZone.GetFloodgate();
        if (target == null && Duel.Player == 0)
            target = spells.FirstOrDefault(c => c.IsFacedown());
        if (target == null && Duel.Player == 1)
            target = spells.FirstOrDefault(c =>
                c.HasType(CardType.Continuous) ||
                c.HasType(CardType.Field));
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }

        if (ShouldUseSetQuickPlayForMagicianOfFaith())
        {
            target = Enemy.GetSpells()
                .FirstOrDefault(c => c.IsFacedown());
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
        }
        return false;
    }

    private ClientCard GetHighPriorityEnemyEquipSpellTarget(bool monsterEffect)
    {
        var highPriorityIds = new[]
        {
            CardId.SnatchSteal,
            CardId.PrematureBurial
        };
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard != null &&
            lastChainCard.Controller == 1 &&
            lastChainCard.Location == CardLocation.SpellZone &&
            lastChainCard.IsCode(highPriorityIds) &&
            !lastChainCard.IsShouldNotBeTarget() &&
            (monsterEffect
                ? !lastChainCard.IsShouldNotBeMonsterTarget()
                : !lastChainCard.IsShouldNotBeSpellTrapTarget()))
        {
            return lastChainCard;
        }

        return Enemy.GetSpells().FirstOrDefault(c =>
            c.IsFaceup() &&
            c.IsCode(highPriorityIds) &&
            !c.IsShouldNotBeTarget() &&
            (monsterEffect
                ? !c.IsShouldNotBeMonsterTarget()
                : !c.IsShouldNotBeSpellTrapTarget()));
    }
}
