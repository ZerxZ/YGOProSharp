namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    private bool littleKnightBanishedThisTurn;

    public override void OnNewTurn()
    {
        littleKnightBanishedThisTurn = false;
        summonThisTurn.Clear();
        enemySetThisTurn.Clear();
        ClearChainPlans();
        base.OnNewTurn();
    }

    public override void OnChainEnd()
    {
        ClearChainPlans();
        base.OnChainEnd();
    }

    private void ClearChainPlans()
    {
        currentDestroyCardList.Clear();
        escapeTargetList.Clear();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null)
        {
            if (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone)
                summonThisTurn.Remove(card);
            else if (previousLocation != (int)CardLocation.MonsterZone && !summonThisTurn.Contains(card))
                summonThisTurn.Add(card);

            if (currentControler != 1 || currentLocation != (int)CardLocation.SpellZone || !card.IsFacedown())
                enemySetThisTurn.Remove(card);
            else if (!enemySetThisTurn.Contains(card))
                enemySetThisTurn.Add(card);
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    private readonly List<ClientCard> currentDestroyCardList = new List<ClientCard>();
    private readonly List<ClientCard> summonThisTurn = new List<ClientCard>();
    private readonly List<ClientCard> enemySetThisTurn = new List<ClientCard>();
    private readonly List<ClientCard> escapeTargetList = new List<ClientCard>();

    public override bool OnSelectHand()
    {
        //go first
        return true;
    }
}
