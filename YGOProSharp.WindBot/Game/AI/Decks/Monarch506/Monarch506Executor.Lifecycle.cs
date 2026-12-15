namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool _normalSummoned;
    private bool _diskCommanderEffectUsed;
    private int _diskCommanderSentToGraveTurn = -1;
    private int _soulExchangeTurn = -1;

    // 旧版圆盘人可在送墓回合复活并重复触发。削弱版有送墓回合和决斗次数限制。
    // 新旧效果还会影响三眼怪的检索、死之卡组破坏病毒的伤害评估和洗脑的合法对象。

    private bool UseNerfedCardEffects { get; set; }

    private bool DiskCommanderEffectAvailable
    {
        get { return !UseNerfedCardEffects || !_diskCommanderEffectUsed; }
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        _soulExchangeTurn = -1;
        _normalSummoned = false;
        base.OnNewTurn();
    }

    public override void OnSummoning()
    {
        if (Duel.LastSummonPlayer == 0)
            _normalSummoned = true;
        base.OnSummoning();
    }

    public override void OnMove(
        ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null &&
            Duel.Player == 0 &&
            previousControler == 0 &&
            previousLocation == (int)CardLocation.Hand &&
            currentControler == 0 &&
            currentLocation == (int)CardLocation.MonsterZone &&
            card.IsFacedown())
        {
            _normalSummoned = true;
        }

        if (UseNerfedCardEffects &&
            card != null &&
            card.IsCode(CardId.DestinyHERODiskCommander) &&
            currentControler == 0 &&
            currentLocation == (int)CardLocation.Grave &&
            previousLocation != (int)CardLocation.Grave)
        {
            _diskCommanderSentToGraveTurn = Duel.Turn;
        }

        base.OnMove(
            card, previousControler, previousLocation,
            currentControler, currentLocation);
    }
}
