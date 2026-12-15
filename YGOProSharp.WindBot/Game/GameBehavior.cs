using WindBot.Game.AI;

namespace WindBot.Game;

/// <summary>每个客户端独占一套房间、局面和询问处理器。这里仅负责装配和包的生命周期。</summary>
public class GameBehavior : IDisposable
{
    private readonly GameAI _ai;
    private readonly RoomPackets _room;
    private readonly DuelEvents _events;
    private readonly DuelPrompts _prompts;
    private bool _disposed;

    public GameClient Game { get; }
    public YGOClient Connection { get; }
    public Deck Deck { get; }
    public INamedCardRepository CardRepository { get; }

    public GameBehavior(GameClient game)
        : this(game, CardDatabase.Repository)
    {
    }

    public GameBehavior(GameClient game, INamedCardRepository cardRepository)
    {
        Game = game;
        Connection = game.Connection;
        CardRepository = cardRepository ?? EmptyNamedCardRepository.Instance;

        _ai = new GameAI(Game, new Duel());
        try
        {
            _ai.Executor = game.Runtime.Decks.Instantiate(_ai, _ai.Duel);
            Game.SetDeckContext(_ai.Executor.GetType().Name);
            string deckName = Game.DeckFile ?? _ai.Executor.Deck;
            Deck = game.DeckData == null
                ? Deck.Load(deckName, CardRepository)
                : Deck.FromData(game.DeckData, CardRepository);
            if (Deck == null)
            {
                Logger.WriteErrorLine($"Failed to load deck '{deckName}'.");
                throw new InvalidOperationException($"Failed to load WindBot deck '{deckName}'.");
            }

            _room = new RoomPackets(_ai, Deck);
            _events = new DuelEvents(_ai);
            _prompts = new DuelPrompts(_ai, CardRepository);
        }
        catch
        {
            try
            {
                Dispose();
            }
            catch (Exception cleanupError)
            {
                Logger.WriteErrorLine($"[WindBot] 加载卡组失败后清理资源时发生异常 {cleanupError}");
            }
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _ai.Dispose();
    }

    public int GetLocalPlayer(int player) => _ai.Duel.GetLocalPlayer(player);

    public void OnPacket(BinaryReader packet)
    {
        if (packet == null || packet.BaseStream.Position >= packet.BaseStream.Length)
            return;

        var id = (StocMessage)packet.ReadByte();
        Game.SetCurrentSTOCMessage(id.ToString());
        if (id == StocMessage.GameMsg)
        {
            if (packet.BaseStream.Position < packet.BaseStream.Length)
                OnGameMessage((GameMessage)packet.ReadByte(), packet);
            return;
        }

        try
        {
            if (id is StocMessage.JoinGame or StocMessage.TypeChange or StocMessage.ChangeSide or StocMessage.DuelEnd)
            {
                _prompts.Reset();
                Game.Advisor?.Close(Game.InstanceId);
            }
            _room.Handle(id, packet);
        }
        catch (Exception ex)
        {
            Logger.WriteErrorLine($"WindBot faulted while handling STOC {id} [{Game.GetLogContext()}]: {ex}");
        }
    }

    private void OnGameMessage(GameMessage msg, BinaryReader packet)
    {
        Game.SetCurrentSTOCMessage(msg.ToString());
        try
        {
            if (msg is GameMessage.Start or GameMessage.Win or GameMessage.DuelWinner or GameMessage.TagSwap or GameMessage.ReloadField)
            {
                _prompts.Reset();
                Game.Advisor?.Close(Game.InstanceId);
            }

            // 询问只消费当前建议。普通消息在局面更新后刷新顾问可见的摘要。
            if (_prompts.TryHandle(msg, packet))
                return;

            switch (msg)
            {
                case GameMessage.Retry:
                    _prompts.Retry();
                    break;
                case GameMessage.Start:
                    int type = packet.ReadByte();
                    _ai.Duel.IsFirst = (type & 0x0f) == 0;
                    _events.Start(packet, Deck, _room.StartsWithOwnDeck);
                    _room.OnStart(type);
                    return;
                case GameMessage.Win:
                    _room.OnWin(packet);
                    break;
                case GameMessage.Hint:
                    OnHint(packet);
                    break;
                default:
                    _events.Handle(msg, packet);
                    break;
            }
            Game.Advisor?.Refresh(Game.InstanceId, _ai.Duel, msg == GameMessage.Retry);
        }
        catch (Exception ex)
        {
            Logger.WriteErrorLine($"WindBot faulted while handling {msg} [{Game.GetLogContext()}]: {ex}");
        }
    }

    private void OnHint(BinaryReader packet)
    {
        int type = packet.ReadByte();
        int player = GetLocalPlayer(packet.ReadByte());
        int data = packet.ReadInt32();
        switch (type)
        {
            case 1 when data == 24: // HINT_EVENT
                _ai.Duel.Fields[0].UnderAttack = _ai.Duel.Fields[1].UnderAttack = false;
                break;
            case 3: // HINT_SELECTMSG
                _prompts.SelectionHint = data;
                break;
            case 4: // HINT_OPSELECTED
                var duel = _ai.Duel;
                if (duel.IsBuildingChain && duel.CurrentChainInfo.Count > 0)
                    duel.CurrentChainInfo[^1].Announces.Add(data);
                _ai.OnReceivingAnnouce(player, data);
                break;
            case 11: // HINT_ZONE
                Logger.DebugWriteLine($"HINT_ZONE received: player={player}, zone={data}");
                _ai.OnHintZone(player, data);
                break;
        }
    }
}
