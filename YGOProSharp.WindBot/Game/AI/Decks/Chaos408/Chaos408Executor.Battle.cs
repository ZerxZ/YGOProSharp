namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    public override bool OnSelectMonsterSummonOrSet(ClientCard card)
    {
        if (Duel.Turn == 1 && Enemy.GetMonsterCount() == 0 &&
            card.IsCode(CardId.DDWarriorLady, CardId.MysticTomato))
            return true;
        return base.OnSelectMonsterSummonOrSet(card);
    }

    private bool MonsterFlipSummon()
    {
        return Card.IsFacedown() && MonsterRepos();
    }

    private bool MonsterRepos()
    {
        if (Card.IsCode(CardId.MagicianOfFaith) && Card.IsFacedown() &&
            !Bot.Graveyard.Any(c => c.IsSpell()))
            return false;

        if (Card.IsCode(CardId.SpiritReaper))
        {
            int otherAttackers = Bot.GetMonsters().Count(c =>
                !c.Equals(Card) &&
                c.IsFaceup() &&
                c.IsAttack());
            bool shouldAttack =
                !Util.IsTurn1OrMain2() &&
                otherAttackers >= Enemy.GetMonsterCount();
            return Card.IsDefense()
                ? shouldAttack
                : !shouldAttack;
        }

        if (Card.IsCode(CardId.Marshmallon))
        {
            if (Card.IsFacedown())
                return Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= Card.Attack;
            return Card.IsDefense()
                ? Enemy.GetMonsterCount() == 0
                : Enemy.GetMonsterCount() > 0;
        }

        return DefaultMonsterRepos();
    }

    private bool ShouldUseSetQuickPlayForMagicianOfFaith()
    {
        return Duel.Player == 1 &&
            Card.Location == CardLocation.SpellZone &&
            Card.IsFacedown() &&
            Bot.GetMonsters().Any(c =>
                c.IsCode(CardId.MagicianOfFaith) && c.IsFacedown());
    }

    private bool ShouldStopAttack(ClientCard attacker)
    {
        if (attacker == null) return false;
        if (Bot.BattlingMonster != null)
        {
            if (Bot.BattlingMonster.IsCode(
                CardId.Sangan,
                CardId.MysticTomato,
                CardId.Marshmallon,
                CardId.SpiritReaper))
                return attacker.IsMonsterDangerous() ||
                    Bot.BattlingMonster.IsAttack() &&
                    attacker.Attack - Bot.BattlingMonster.Attack >= Bot.LifePoints;
            return attacker.GetDefensePower() >= Bot.BattlingMonster.GetDefensePower();
        }

        int totalEnemyAttack = Util.GetTotalAttackingMonsterAttack(1);
        return attacker.IsMonsterDangerous() ||
            attacker.IsCode(CardId.SpiritReaper) ||
            attacker.Attack >= Bot.LifePoints ||
            totalEnemyAttack >= Bot.LifePoints &&
            totalEnemyAttack - attacker.Attack < Bot.LifePoints;
    }
}
