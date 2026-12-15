namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    public override CardPosition OnSelectPosition(
        int cardId, IList<CardPosition> positions)
    {
        if (cardId == CardId.GravekeepersSpy &&
            Duel.Player == 1 &&
            positions.Contains(CardPosition.FaceUpDefence))
        {
            return CardPosition.FaceUpDefence;
        }

        if (cardId == CardId.DestinyHEROMalicious ||
            cardId == CardId.TreebornFrog ||
            cardId == CardId.DestinyHERODiskCommander ||
            cardId == CardId.DestinyHEROFearMonger)
        {
            if (positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
        }

        return base.OnSelectPosition(cardId, positions);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!attacker.IsDisabled() &&
            !defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.IsCode(CardId.NeoSpacianGrandMole) &&
                !OwnLightAndDarknessDragonCanNegate())
            {
                attacker.RealPower = 9999;
                return true;
            }

            if (attacker.IsCode(CardId.DDWarriorLady) &&
                !OwnLightAndDarknessDragonCanNegate() &&
                (defender.IsMonsterDangerous() ||
                defender.IsMonsterInvincible() ||
                defender.GetDefensePower() >= attacker.Attack))
            {
                attacker.RealPower = 9999;
                return true;
            }
        }

        return base.OnPreBattleBetween(attacker, defender);
    }

    private bool ShouldStopAttack(ClientCard attacker)
    {
        if (attacker == null)
            return false;

        if (Bot.BattlingMonster != null)
        {
            if (Bot.BattlingMonster.IsCode(
                CardId.Sangan,
                CardId.DestinyHEROFearMonger,
                CardId.SpiritReaper))
            {
                return attacker.IsMonsterDangerous() ||
                    Bot.BattlingMonster.IsAttack() &&
                    attacker.Attack - Bot.BattlingMonster.Attack >= Bot.LifePoints;
            }
            return attacker.GetDefensePower() >=
                Bot.BattlingMonster.GetDefensePower();
        }

        int totalAttack = Util.GetTotalAttackingMonsterAttack(1);
        return attacker.IsMonsterDangerous() ||
            attacker.IsCode(CardId.SpiritReaper) ||
            attacker.Attack >= Bot.LifePoints ||
            totalAttack >= Bot.LifePoints &&
            totalAttack - attacker.Attack < Bot.LifePoints;
    }

    private bool MonsterFlipSummon()
    {
        return Card.IsFacedown() && MonsterRepos();
    }

    private bool MonsterRepos()
    {
        if (Card.IsCode(CardId.GravekeepersSpy) && Card.IsFacedown())
            return Bot.HasInDeck(CardId.GravekeepersSpy);

        if (Card.IsCode(
            CardId.TreebornFrog,
            CardId.DestinyHEROMalicious,
            CardId.DestinyHERODiskCommander))
            return Card.IsAttack();

        if (Card.IsCode(CardId.SpiritReaper))
        {
            int otherAttackers = Bot.GetMonsters().Count(card =>
                !card.Equals(Card) &&
                card.IsFaceup() &&
                card.IsAttack());
            bool canAttackDirectly =
                !Util.IsTurn1OrMain2() &&
                otherAttackers >= Enemy.GetMonsterCount();
            if (Card.IsFacedown())
                return canAttackDirectly;
            return Card.IsDefense()
                ? canAttackDirectly
                : !canAttackDirectly;
        }

        if (Card.IsCode(CardId.DestinyHEROFearMonger) &&
            Card.IsFacedown())
            return Enemy.GetMonsterCount() == 0 &&
                !Util.IsTurn1OrMain2();

        return DefaultMonsterRepos();
    }
}
