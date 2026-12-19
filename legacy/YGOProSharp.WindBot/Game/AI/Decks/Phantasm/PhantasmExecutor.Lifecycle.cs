namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    bool summon_used = false;
    bool CardOfDemiseeff_used = false;
    bool SeaStealthAttackeff_used = false;

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null &&
            solvingChain.ActivatePlayer == 0 &&
            solvingChain.IsActivateCode(CardId.PacifisThePhantasmCity) &&
            hint == HintMsg.AddToHand)
        {
            IList<ClientCard> targets = Util.SelectPreferredCards(
                CardId.PhantasmSprialBattle, cards, min, max);
            return Util.CheckSelectCount(targets, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override void OnNewTurn()
    {
        summon_used = false;
        CardOfDemiseeff_used = false;
        SeaStealthAttackeff_used = false;
        base.OnNewTurn();
    }
}
