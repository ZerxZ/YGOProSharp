namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool KagariSummoned;
    private bool ShizukuSummoned;
    private bool HayateSummoned;
    private bool BorrelswordAttackEffectUsed;
    private bool BorrelswordPositionEffectUsed;
    private bool GlowUpBulbEffectUsed; // 每场决斗限一次，不随回合重置
    private bool BorrelswordComboStarted;
    private bool TopologicComboStarted;
    private bool NormalSummoned;
    private bool RayeGraveEffectUsed;
    private bool AreaZeroSetForJamming;
    private bool WidowAnchorTakeControl;
    private bool SharkCannonBanishOnly;
    private ClientCard WidowAnchorTarget;
    private ClientCard SharkCannonTarget;
    private readonly HashSet<ClientCard> CurrentChainHandledCards = new HashSet<ClientCard>();
    private readonly HashSet<ClientCard> MultiroleSetCards = new HashSet<ClientCard>();
    private readonly HashSet<ClientCard> ControlledEnemyCards = new HashSet<ClientCard>();

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        KagariSummoned = false;
        ShizukuSummoned = false;
        HayateSummoned = false;
        BorrelswordAttackEffectUsed = false;
        BorrelswordPositionEffectUsed = false;
        BorrelswordComboStarted = false;
        TopologicComboStarted = false;
        NormalSummoned = false;
        RayeGraveEffectUsed = false;
        AreaZeroSetForJamming = false;
        WidowAnchorTakeControl = false;
        SharkCannonBanishOnly = false;
        WidowAnchorTarget = null;
        SharkCannonTarget = null;
        ControlledEnemyCards.RemoveWhere(card => card == null || card.Controller != 0 ||
            card.Location != CardLocation.MonsterZone);
        CurrentChainHandledCards.Clear();
        base.OnNewTurn();
    }

    public override void OnSummoning()
    {
        if (Duel.LastSummonPlayer == 0)
            NormalSummoned = true;
        base.OnSummoning();
    }

    public override void OnChainEnd()
    {
        CurrentChainHandledCards.Clear();
        base.OnChainEnd();
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation,
        int currentControler, int currentLocation)
    {
        if (card != null)
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            TrackMultiroleSet(card, previousControler, previousLocation, currentControler, currentLocation, solving);
            TrackControlledMonster(card, previousControler, currentControler, currentLocation, solving);
            if (currentControler == 0 && (previousLocation & (int)CardLocation.MonsterZone) == 0 &&
                (currentLocation & (int)CardLocation.MonsterZone) != 0)
                TrackSkyStrikerSummon(card);
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    private void TrackMultiroleSet(ClientCard card, int previousController, int previousLocation,
        int controller, int location, ChainInfo solving)
    {
        if (controller != 0 || location != (int)CardLocation.SpellZone)
            MultiroleSetCards.Remove(card);
        else if (previousController == 0 && previousLocation == (int)CardLocation.Grave &&
                 solving is { ActivatePlayer: 0 } && solving.IsActivateCode(CardId.Multirole))
            MultiroleSetCards.Add(card);
    }

    private void TrackControlledMonster(ClientCard card, int previousController, int controller,
        int location, ChainInfo solving)
    {
        if (controller != 0 || (location & (int)CardLocation.MonsterZone) == 0)
        {
            ControlledEnemyCards.Remove(card);
            return;
        }
        if (previousController != 1 || solving is not { ActivatePlayer: 0 } ||
            !solving.IsActivateCode(CardId.WidowAnchor, CardId.SharkCannon))
            return;

        ControlledEnemyCards.Add(card);
        if (solving.IsActivateCode(CardId.WidowAnchor))
            WidowAnchorTarget = card;
    }

    private void TrackSkyStrikerSummon(ClientCard card)
    {
        if (card.IsCode(CardId.Kagari))
            KagariSummoned = true;
        else if (card.IsCode(CardId.Shizuku))
            ShizukuSummoned = true;
        else if (card.IsCode(CardId.Hayate))
            HayateSummoned = true;
    }
}
