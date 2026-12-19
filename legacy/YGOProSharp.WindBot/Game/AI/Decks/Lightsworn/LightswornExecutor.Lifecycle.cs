namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private const int LightswornSetcode = 0x38;
    private const int MillDeckCountThreshold = 5;
    private bool _clownUsed;
    private bool _minervaTheExaltedUsed;
    private ClientCard _omegaBanishedEnemyCard;

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        _clownUsed = false;
        _minervaTheExaltedUsed = false;
        base.OnNewTurn();
    }

    private bool IsLightsworn(ClientCard card)
    {
        return card != null && card.IsMonster() && card.HasSetcode(LightswornSetcode);
    }

    private bool HasLuminaReviveTarget()
    {
        return Bot.GetGraveyardMonsters()
            .Any(card => IsLightsworn(card) && card.Level <= 4);
    }

    // 卡组数量不足时不应继续堆墓
    private bool ShouldMillCards()
    {
        return Bot.Deck.Count > MillDeckCountThreshold;
    }
}
