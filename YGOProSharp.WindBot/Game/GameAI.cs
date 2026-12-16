using WindBot.Game.AI;

namespace WindBot.Game;

public partial class GameAI : IDisposable
{
    public GameClient Game { get; private set; }
    public Duel Duel { get; private set; }
    private Executor _executor;
    public Executor Executor
    {
        get => _executor;
        set
        {
            if (ReferenceEquals(_executor, value))
                return;
            _executor = value;
            ResetTurn();
            if (Game.Strategy == null)
                _skills = value?.DeclaredStrategy is { } plan ? new SkillDecisions(Game, Duel, plan) : null;
        }
    }

    private SkillDecisions _skills;
    internal EffectPlanTracker EffectPlans => _skills?.EffectPlans;
    internal SummonTracker Summons => _skills?.Summons;
    internal BattleTracker Battles => _skills?.Battles;

    internal void ResetPlans()
    {
        EffectPlans?.Reset();
        Summons?.Reset();
        Battles?.Reset();
    }

    public bool IsTag { get; internal set; }
    internal int PendingEffectCode { get; set; }

    internal void EnableAdvice() => _skills ??= new SkillDecisions(Game, Duel, new WindBotPlayer());

    private readonly Dialogs _dialogs;
    private bool _disposed;

    private readonly DeckRuleDispatcher _rules = new();
    private readonly AttackSelection _attacks = new();
    internal TagSummonSelection TagSummons { get; } = new();
    private bool _selectingPendulumSummon;

    public GameAI(GameClient game, Duel duel)
    {
        Game = game;
        Duel = duel;

        if (game.Strategy != null)
            _skills = new SkillDecisions(game, duel, game.Strategy);
        _dialogs = new Dialogs(game, duel);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        try
        {
            (Executor as IDisposable)?.Dispose();
        }
        finally
        {
            _dialogs?.Dispose();
        }
    }

    public Dialogs Dialogs => _dialogs;

    private string ResolveDialogCardName(ClientCard card) =>
        card is { Id: > 0 } ? Game.ResolveCardName(card.Id, card.Name) : null;

    private void CheckSurrender()
    {
        if (_rules.Surrender(Executor))
        {
            _dialogs.SendSurrender();
            Game.Surrender();
        }
    }

    public void OnRetry() => _dialogs.SendSorry();

    public void OnDeckError(string card)
    {
        _dialogs.SendDeckSorry(card);
        if (!Game.IsInMemoryTransport)
            Thread.Sleep(1000);
        _dialogs.SendSurrender();
        Game.Connection.Close();
    }

    public void OnJoinGame() => _dialogs.SendWelcome();

    public void OnPlayerEnter(string playerName) => _dialogs.SendWelcome();

    public void OnStart()
    {
        ResetTurn();
        _dialogs.SendDuelStart();
    }

    public void SendCustomChat(int index, params object[] opts) => _dialogs.SendCustomChat(index, opts);

    public int OnRockPaperScissors() => Executor.OnRockPaperScissors();

    public bool OnSelectHand() => Executor.OnSelectHand();

    public void OnDraw(int player) => Executor.OnDraw(player);

    public void OnNewTurn()
    {
        ResetTurn();
        Executor.OnNewTurn();
    }

    private void ResetTurn()
    {
        ResetPhase();
        _rules.ResetTurn();
    }

    private void ResetPhase()
    {
        ResetPlans();
        ClearCommandSelections();
        ResetDeclinedActions();
    }

    private void ResetDeclinedActions()
    {
        _attacks.Rejected.Clear();
        TagSummons.Reset();
    }

    internal void ClearCommandSelections()
    {
        _attacks.ClearPending();
        Selections = default;
        PendingEffectCode = 0;
        _selectingPendulumSummon = false;
    }

    public void OnNewPhase()
    {
        ResetPhase();
        if (Duel.Player == 0 && Duel.Phase == DuelPhase.Draw)
        {
            _dialogs.SendNewTurn();
        }
        Executor.OnNewPhase();
        CheckSurrender();
    }

    public void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        Battles?.Moved(card);
        if (previousLocation == (int)CardLocation.MonsterZone || currentLocation == (int)CardLocation.MonsterZone)
            ResetDeclinedActions();
        Executor.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
    {
        if (card.Location == CardLocation.MonsterZone && previousPosition != currentPosition)
            ResetDeclinedActions();
        Executor.OnPosChange(card, previousPosition, currentPosition);
    }

    public void OnAttack()
    {
        Battles?.Announced(Duel.Fields[0].BattlingMonster);
        _attacks.Reset();
    }

    public void OnDirectAttack(ClientCard card)
    {
        _dialogs.SendOnDirectAttack(ResolveDialogCardName(card));
        CheckSurrender();
    }

    public void OnChaining(ClientCard card, int player)
    {
        // 连锁确认后不要把上一环的发动意图带到下一次通用选卡。
        PendingEffectCode = player == 0 ? card?.Id ?? 0 : 0;
        Executor.OnChaining(player, card);
    }

    public void OnSummoning() => Executor.OnSummoning();

    public void OnChainSolved(int chainIndex)
    {
        PendingEffectCode = 0;
        EffectPlans?.Solved(chainIndex);
        Executor.OnChainSolved(chainIndex);
    }

    public void OnSpSummoned() => Executor.OnSpSummoned();

    public void OnSpSummoning()
    {
        _selectingPendulumSummon = false;
        Executor.OnSpSummoning();
    }

    public void OnChainEnd()
    {
        TagSummons.Reset();
        Summons?.Reset();
        EffectPlans?.EndChain();
        Selections = default;
        PendingEffectCode = 0;
        Executor.OnChainEnd();
        CheckSurrender();
    }

    public void OnPlayerHint(int player, int hintType, int description) => Executor.OnPlayerHint(player, hintType, description);

    public void OnHintZone(int player, int zone) => Executor.OnHintZone(player, zone);

    public void OnReceivingAnnouce(int player, int data) => Executor.OnReceivingAnnouce(player, data);
}
