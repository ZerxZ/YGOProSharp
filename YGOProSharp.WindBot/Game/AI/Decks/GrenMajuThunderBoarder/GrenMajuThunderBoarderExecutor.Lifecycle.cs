namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    bool CardOfDemiseeff_used = false;
    bool eater_eff = false;

    public override void OnNewTurn()
    {
        eater_eff = false;
        CardOfDemiseeff_used = false;
        base.OnNewTurn();
    }

    public override void OnNewPhase()
    {
        const CardType extraTypes = CardType.Fusion | CardType.Xyz | CardType.Synchro | CardType.Link | CardType.Ritual;
        eater_eff |= Bot.GetMonsters().Concat(Enemy.GetMonsters()).Any(c => c.HasType(extraTypes));
        base.OnNewPhase();
    }

    private bool GoToBattlePhase()
    {
        return Bot.HasInHand(CardId.EvenlyMatched) && Duel.Turn >= 2 && Enemy.GetFieldCount() >= 2 && Bot.GetFieldCount() == 0;
    }
}
