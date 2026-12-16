using WindBot.Game.AI;

namespace WindBot.Game;

/// <summary>询问分派、提示和重试由同一席位持有。只有这里可以向连接提交决斗响应。</summary>
internal sealed partial class DuelPrompts(GameAI ai, INamedCardRepository repository)
{
    private readonly GameAI _ai = ai;
    private readonly Duel _duel = ai.Duel;
    private readonly YGOClient _connection = ai.Game.Connection;
    private readonly INamedCardRepository _repository = repository;
    private readonly int _hand = ai.Game.Hand;
    private readonly PromptResponses _responses = new();
    private readonly ActionCards _actionCards = new(ai.Duel);
    private GameMessage _lastMessage;
    private GameMessage _lastPromptMessage;
    private int _cardHint;
    private bool _cancelableSummon;
    internal int SelectionHint { get; set; }

    internal void Reset()
    {
        _responses.Reset();
        _actionCards.Reset();
        SelectionHint = 0;
    }

    private int TakeHint()
    {
        int hint = SelectionHint;
        SelectionHint = 0;
        return hint;
    }

    // 同一个分派表决定是否为询问与如何回答，新增询问不必同步维护另一份消息名单。
    internal bool TryHandle(GameMessage msg, BinaryReader packet)
    {
        if (msg == GameMessage.Retry)
            return false;
        _lastMessage = msg;
        if (msg is GameMessage.Hint or GameMessage.Waiting)
            return false;

        _responses.Reset();
        _cancelableSummon = false;
        if (msg == GameMessage.NewPhase)
        {
            _actionCards.Reset();
            SelectionHint = 0;
        }
        _lastPromptMessage = msg;
        try
        {
            switch (msg)
            {
                case GameMessage.SortCard: OnCardSorting(packet); break;
                case GameMessage.SortChain: SendResponseInt(-1); break;
                case GameMessage.SelectBattleCmd: OnSelectBattleCmd(packet); break;
                case GameMessage.SelectCard:
                case GameMessage.SelectTribute:
                case GameMessage.SelectUnselect: OnSelectCard(packet, msg); break;
                case GameMessage.SelectChain: OnSelectChain(packet); break;
                case GameMessage.SelectCounter: OnSelectCounter(packet); break;
                case GameMessage.SelectDisfield: OnSelectPlace(packet, disable: true); break;
                case GameMessage.SelectEffectYn: OnSelectEffectYn(packet); break;
                case GameMessage.SelectIdleCmd: OnSelectIdleCmd(packet); break;
                case GameMessage.SelectOption: SelectIndex(packet, announce: false); break;
                case GameMessage.SelectPlace: OnSelectPlace(packet, disable: false); break;
                case GameMessage.SelectPosition: OnSelectPosition(packet); break;
                case GameMessage.SelectSum: OnSelectSum(packet); break;
                case GameMessage.SelectYesNo: OnSelectYesNo(packet); break;
                case GameMessage.AnnounceAttrib: AnnounceFlags(packet, race: false); break;
                case GameMessage.AnnounceCard: OnAnnounceCard(packet); break;
                case GameMessage.AnnounceCardFilter: OnAnnounceCard(packet); break;
                case GameMessage.AnnounceNumber: SelectIndex(packet, announce: true); break;
                case GameMessage.AnnounceRace: AnnounceFlags(packet, race: true); break;
                case GameMessage.RockPaperScissors: OnRockPaperScissors(packet); break;
                default: return false;
            }
        }
        catch (EndOfStreamException) when (!_responses.HasAnswered)
        {
            Reject($"收到不完整的 {msg} 询问");
        }
        catch (Exception ex)
        {
            Logger.WriteErrorLine($"WindBot faulted while handling {msg} [{_ai.Game.GetLogContext()}]: {ex}");
            if (!_responses.HasAnswered && !TrySendNextFallbackResponse())
            {
                if (msg is GameMessage.SelectCard or GameMessage.SelectTribute or GameMessage.SelectUnselect or GameMessage.SelectSum)
                    Reject("选卡异常且没有合法备选");
                else
                    SendResponseInt(GetEmergencyFallbackInt(msg));
            }
        }
        return true;
    }

    private void Reject(string reason)
    {
        Reset();
        _ai.ResetPlans();
        _ai.ClearCommandSelections();
        Logger.WriteErrorLine($"WindBot {reason}，未提交响应。");
    }

    internal void Retry()
    {
        if (!_responses.HasAnswered)
        {
            _ai.ResetPlans();
            Logger.DebugWriteLine($"Ignoring MSG_RETRY without a pending response. LastMessage={_lastMessage}");
            return;
        }

        if (TrySendNextFallbackResponse(retry: true))
        {
            Logger.DebugWriteLine($"WindBot recovered from MSG_RETRY #{_responses.Retries} for {_lastPromptMessage} using legal fallback response.");
            return;
        }

        _ai.OnRetry();
        _connection.Close();
        Logger.WriteErrorLine($"MSG_RETRY: no unused response or retry budget left ({PromptResponses.MaxRetries}). LastPrompt={_lastPromptMessage}, LastMessage={_lastMessage}");
    }

    private static int GetEmergencyFallbackInt(GameMessage msg) => msg switch
    {
        GameMessage.SelectChain => -1,
        GameMessage.SortChain => -1,
        GameMessage.SelectIdleCmd => (int)MainPhaseAction.MainAction.ToEndPhase,
        GameMessage.SelectBattleCmd => (int)BattlePhaseAction.BattleAction.ToEndPhase,
        GameMessage.SelectPosition => (int)CardPosition.FaceUpAttack,
        GameMessage.RockPaperScissors => 1,
        _ => 0
    };

    private void SendResponseInt(int value) => SendResponse(new(value));

    private void SendResponseBytes(byte[] payload)
    {
        if (payload is { Length: > 0 })
            SendResponse(new(payload));
        else
            SendResponseInt(GetEmergencyFallbackInt(_lastPromptMessage));
    }

    private void SendResponse(PromptResponses.Response response)
    {
        if (IsActionPrompt)
            _ai.PendingEffectCode = _responses.ActivationCode(response.Value);
        // 完成或取消后不把素材提示带进下一次询问。若 RETRY 改为加选或撤回，恢复原提示。
        if (_lastPromptMessage == GameMessage.SelectUnselect)
            SelectionHint = response.Payload == null && response.Value == -1 ? 0 : _cardHint;
        _responses.Record(response);
        if (response.Payload == null)
        {
            _connection.Send(CtosMessage.Response, response.Value);
            return;
        }

        using BinaryWriter reply = GamePacketFactory.Create(CtosMessage.Response);
        reply.Write(response.Payload);
        _connection.Send(reply);
    }

    private bool IsActionPrompt => _lastPromptMessage is GameMessage.SelectIdleCmd or GameMessage.SelectBattleCmd
        or GameMessage.SelectChain or GameMessage.SelectEffectYn;

    private bool TrySendNextFallbackResponse(bool retry = false)
    {
        // 换动作时原规则的后续预选已经失效。只重选当前一组卡时仍属同一动作。
        if (IsActionPrompt)
            _ai.ClearCommandSelections();

        bool found = _responses.TryTake(out var response);
        // 重试和异常兜底不会再经过执行器。先记录取消，再清理规划器中的攻击者。
        if (found && response is { Payload: null, Value: -1 })
        {
            if (_cancelableSummon)
                _ai.CancelTagSummon();
            else if (_lastPromptMessage == GameMessage.SelectCard && _cardHint == HintMsg.AttackTarget)
                _ai.CancelAttack();
        }
        if (retry)
            _ai.ResetPlans();
        if (!found)
            return false;
        if (_ai.IsTag && _lastPromptMessage == GameMessage.SelectIdleCmd)
            _ai.TagSummons.RememberFallback(_duel.MainPhase, response.Value);
        SendResponse(response);
        return true;
    }
}
