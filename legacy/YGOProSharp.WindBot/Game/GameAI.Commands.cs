using WindBot.Game.AI;
using YGOProSharp.Core;
using MainAction = WindBot.Game.MainPhaseAction.MainAction;

namespace WindBot.Game;

public partial class GameAI
{
    internal bool? SelectTriggerWithSkills(ClientCard card, int code, int description) =>
        IsTag ? null : _skills?.SelectTrigger(card, code, description);

    internal void BindSummonTrigger(int side, int code, CardLocation location, int slot, int description)
    {
        if (!IsTag)
            _skills?.BindAutomatic(side, code, location, slot, description);
    }

    internal bool AvoidAction(ExecutorType type, ClientCard card, int description) =>
        type == ExecutorType.Activate && ChainInterruptions.Redundant(this, card)
        || IsTag && TagTeamPolicy.RisksField(Duel, type, card, description);

    internal IEnumerable<int> SafeEffects(IList<ClientCard> cards, IList<int> descriptions)
    {
        for (int i = 0; i < cards.Count; i++)
            if (!AvoidAction(ExecutorType.Activate, cards[i], descriptions[i]))
                yield return i;
    }

    internal int? SelectChainWithSkills(ClassicChainPrompt prompt, List<int> indices) =>
        IsTag ? null : _skills?.SelectChain(prompt, indices);

    public int OnSelectChain(IList<ClientCard> cards, IList<int> descs, IList<bool> forces, int timing = -1)
    {
        Executor.OnSelectChain(cards);
        int index = _rules.Chain(Executor, cards, descs, timing);
        if (index < 0)
            index = forces.IndexOf(true);
        PendingEffectCode = index >= 0 ? cards[index]?.Id ?? 0 : 0;
        if (index >= 0)
            _dialogs.SendChaining(ResolveDialogCardName(cards[index]));
        return index;
    }

    public bool OnSelectEffectYn(ClientCard card, int desc)
    {
        PendingEffectCode = 0;
        return _rules.Effect(Executor, card, desc);
    }

    public MainPhaseAction OnSelectIdleCmd(MainPhase main)
    {
        Duel.MainPhase = main;
        PendingEffectCode = 0;
        _selectingPendulumSummon = false;
        var advice = Game.Advisor?.Capture(Game.InstanceId);
        CheckSurrender();
        if (!IsTag && _skills?.Select(main, advice) is { } choice)
        {
            _selectingPendulumSummon = Summons.Materials?.Kind == BotMaterialKind.Pendulum;
            return choice;
        }
        if (_rules.Main(Executor, main) is { } selected)
        {
            if (IsTag)
                TagSummons.Remember(selected.Command.Action, selected.Card);
            ApplyMainAction(selected.Command.Action, selected.Card);
            return selected.Command;
        }

        var fallback = ChooseMainFallback(main);
        if (IsTag)
            TagSummons.RememberFallback(main, fallback.ToValue());
        if (fallback.Action == MainAction.ToEndPhase)
            _dialogs.SendEndTurn();
        return fallback;
    }

    private void ApplyMainAction(MainAction action, ClientCard card)
    {
        switch (action)
        {
            case MainAction.Activate:
                _dialogs.SendActivate(ResolveDialogCardName(card));
                break;
            case MainAction.SetMonster:
                _dialogs.SendSetMonster();
                break;
            case MainAction.SpSummon:
                _selectingPendulumSummon = card.HasType(CardType.Pendulum)
                    && (card == Executor.Util.GetPZone(0, 0) || card == Executor.Util.GetPZone(0, 1));
                if (!_selectingPendulumSummon)
                    _dialogs.SendSummon(ResolveDialogCardName(card));
                break;
            case MainAction.Summon:
                _dialogs.SendSummon(ResolveDialogCardName(card));
                break;
            case MainAction.ToEndPhase:
                _dialogs.SendEndTurn();
                break;
        }
    }

    private MainPhaseAction ChooseMainFallback(MainPhase main)
    {
        if (main.CanBattlePhase && (Duel.Fields[0].HasAttackingMonster() || !main.CanEndPhase))
            return new(MainAction.ToBattlePhase);
        if (main.CanEndPhase)
            return new(MainAction.ToEndPhase);

        if (AlternativeCommands(main, IsTag).FirstOrDefault() is { } choice)
            return choice;
        if (IsTag && AlternativeCommands(main, protect: false).FirstOrDefault() is { } forced)
            return forced;
        if (main.CanShuffle)
            return new(MainAction.ShuffleHand);
        // 全部卡片都未能定位时，仍只回答内核实际提供的指令。
        return main.FirstOffered ?? new(MainAction.ToEndPhase);
    }

    // 不能进入下个阶段时也先找安全命令。若全部有风险，交还原始菜单处理强制动作。
    internal IEnumerable<MainPhaseAction> AlternativeCommands(MainPhase main, bool protect)
    {
        foreach (var action in MainActions)
        {
            var candidates = main.Candidates(action);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (protect && TagSummons.Declined(action, candidates[i]))
                    continue;
                if (protect && action == MainAction.Activate &&
                    AvoidAction(ExecutorType.Activate, candidates[i], main.ActivableDescs[i]))
                    continue;
                if (protect && action == MainAction.SetSpell &&
                    TagTeamPolicy.RisksField(Duel, ExecutorType.SpellSet, candidates[i], -1))
                    continue;
                yield return main.Command(action, i);
            }
        }
    }

    private static readonly MainAction[] MainActions =
    [
        MainAction.Activate, MainAction.Summon,
        MainAction.SpSummon, MainAction.Repos,
        MainAction.SetMonster, MainAction.SetSpell
    ];

    public BattlePhaseAction OnSelectBattleCmd(BattlePhase battle)
    {
        Duel.BattlePhase = battle;
        PendingEffectCode = 0;
        _attacks.ClearPending();
        var advice = Game.Advisor?.Capture(Game.InstanceId);
        if (!IsTag && _skills?.Select(battle, _attacks.Rejected, advice) is { } choice)
            return choice;

        if (_rules.Battle(Executor, battle) is { } decision)
        {
            if (decision.Command.Action == BattlePhaseAction.BattleAction.Activate)
                _dialogs.SendChaining(ResolveDialogCardName(decision.Card));
            else if (decision.Command.Action == BattlePhaseAction.BattleAction.ToEndPhase)
                _dialogs.SendEndTurn();
            return decision.Command;
        }

        return _attacks.Choose(this, battle);
    }

    public bool OnSelectBattleReplay() => Battles?.Replay() ?? Executor.OnSelectBattleReplay();

    public bool OnSelectBattleDirectAttack() =>
        Battles?.Direct() ?? Executor.OnSelectBattleDirectAttack(_attacks.Attacker, _attacks.Target == null);

    internal void CancelAttack()
    {
        _attacks.Cancel();
        Battles?.Cancel(_attacks.Rejected);
    }

    public BattlePhaseAction Attack(ClientCard attacker, ClientCard defender) =>
        Attack(attacker, defender, expectWin: false);

    internal BattlePhaseAction Attack(ClientCard attacker, ClientCard defender, bool expectWin)
    {
        string attackerName = ResolveDialogCardName(attacker);
        if (defender != null)
        {
            string cardName = ResolveDialogCardName(defender) ?? "monster";
            _dialogs.SendAttack(attackerName, cardName);
        }
        else
        {
            _dialogs.SendDirectAttack(attackerName);
        }
        _attacks.Remember(attacker, defender, expectWin);
        return Duel.BattlePhase.Attack(attacker, defender == null);
    }

    public BattlePhaseAction ToEndPhase()
    {
        _dialogs.SendEndTurn();
        return new BattlePhaseAction(BattlePhaseAction.BattleAction.ToEndPhase);
    }

    public BattlePhaseAction ToMainPhase2()
    {
        return new BattlePhaseAction(BattlePhaseAction.BattleAction.ToMainPhaseTwo);
    }
}
