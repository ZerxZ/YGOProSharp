namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool MonsterRepos()
    {
        if (Card.IsCode(CardId.UltimateConductorTytanno) && Card.IsFacedown()) return true;
        if (Card.IsCode(CardId.ElShaddollConstruct) && Card.IsFacedown()) return true;
        if (Card.IsCode(CardId.ElShaddollConstruct) && Card.IsAttack()) return false;
        if (Card.IsCode(CardId.GlowUpBulb) && Card.IsDefense()) return false;
        if (Card.IsCode(CardId.ShaddollDragon) && Card.IsFacedown() && Enemy.GetMonsterCount() >= 0) return true;
        if (Card.IsCode(CardId.ShaddollSquamata) && Card.IsFacedown() && Enemy.GetMonsterCount() >= 0) return true;
        return base.DefaultMonsterRepos();
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.IsCode(CardId.ElShaddollConstruct) && !attacker.IsDisabled()) // TODO: && defender.IsSpecialSummoned
                attacker.RealPower = 9999;
            if (attacker.IsCode(CardId.UltimateConductorTytanno) && !attacker.IsDisabled() && defender.IsDefense())
                attacker.RealPower = 9999;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    public override bool OnSelectHand()
    {
        return true;
    }
}
