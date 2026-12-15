namespace WindBot.Game.AI.Decks;

internal partial class ZoodiacExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.HasType(CardType.Fusion) && Bot.HasInHand(CardId.AleisterTheInvoker))
                attacker.RealPower = attacker.RealPower + 1000;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    private bool MonsterRepos()
    {
        if (Card.IsCode(CardId.NumberS39UtopiatheLightning) && Card.IsAttack())
            return false;
        return base.DefaultMonsterRepos();
    }
}
