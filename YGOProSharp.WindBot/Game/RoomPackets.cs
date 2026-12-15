namespace WindBot.Game;

/// <summary>大厅座位、交牌、聊天和对局边界。房间座位顺序不会随先后手改变。</summary>
internal sealed class RoomPackets(GameAI ai, Deck deck)
{
    private readonly Room _room = new();
    private readonly GameAI _ai = ai;
    private readonly int _hand = ai.Game.Hand;
    private readonly YGOClient _connection = ai.Game.Connection;
    private readonly Deck _deck = deck;
    private GameClient Game => _ai.Game;
    private bool _advisorMode;
    private bool _chatPlayerOrderSwapped;

    // Tag 首次执牌者为先攻队的低位座位及后攻队的高位座位。
    internal bool StartsWithOwnDeck => !_ai.IsTag || _room.Position % 2 == (_ai.Duel.IsFirst ? 0 : 1);

    internal void Handle(StocMessage id, BinaryReader packet)
    {
        switch (id)
        {
            case StocMessage.JoinGame: OnJoinGame(packet); break;
            case StocMessage.TypeChange: OnTypeChange(packet); break;
            case StocMessage.HsPlayerEnter: OnPlayerEnter(packet); break;
            case StocMessage.HsPlayerChange: OnPlayerChange(packet); break;
            case StocMessage.SelectHand: OnSelectHand(); break;
            case StocMessage.SelectTp: OnSelectTp(); break;
            case StocMessage.TimeLimit: OnTimeLimit(packet); break;
            case StocMessage.Replay: packet.BaseStream.Position = packet.BaseStream.Length; break;
            case StocMessage.DuelEnd: OnDuelEnd(); break;
            case StocMessage.Chat: OnChat(packet); break;
            case StocMessage.ChangeSide: OnChangeSide(); break;
            case StocMessage.ErrorMsg: OnErrorMsg(packet); break;
            case StocMessage.TeammateSurrender: OnTeammateSurrender(); break;
        }
    }

    internal void OnStart(int type)
    {
        int roomTeam = _ai.IsTag ? _room.Position / 2 : _room.Position;
        _chatPlayerOrderSwapped = roomTeam != (_ai.Duel.IsFirst ? 0 : 1);
        if (_ai.IsTag)
        {
            Logger.DebugWriteLine("Duel started: " + _room.Names[0] + " and " + _room.Names[1] +
                " versus " + _room.Names[2] + " and " + _room.Names[3]);
        }
        else
        {
            Logger.DebugWriteLine("Duel started: " + _room.Names[0] + " versus " + _room.Names[1]);
        }
        // 对局刚开始时延迟首条聊天（默认 ~4.0s），等待客户端完成 3D 场景加载与开局过渡，避免首回合台词被截留或一次性倾倒。
        Game.ClearPendingChats();
        Game.DelayChat(Game.DuelStartChatDelayMilliseconds);
        _ai.OnStart();
        if (_advisorMode && type is 0 or 1 && Game.Advisor?.Open(Game.InstanceId, _room.Position, _ai.Duel) == true)
            _ai.EnableAdvice();
    }

    internal void OnWin(BinaryReader packet)
    {
        int winner = packet.ReadByte();
        int result = winner == 2 ? 2 : _ai.Duel.GetLocalPlayer(winner);

        string otherName;
        if (_ai.IsTag)
        {
            int opponentTeamPosition = _room.Position < 2 ? 2 : 0;
            otherName = _room.Names[opponentTeamPosition] + " and " +
                _room.Names[opponentTeamPosition + 1];
        }
        else
        {
            otherName = _room.Position == 0 ? _room.Names[1] : _room.Names[0];
        }
        string textResult = (result == 2 ? "Draw" : result == 0 ? "Win" : "Lose");
        Logger.DebugWriteLine("Duel finished against " + otherName + ", result: " + textResult);
    }

    private void OnJoinGame(BinaryReader packet)
    {
        packet.ReadUInt32(); // 禁限表
        packet.ReadByte(); // 卡池规则
        int mode = packet.ReadByte();
        int duelRule = packet.ReadByte();
        _ai.IsTag = (mode == 2);
        _advisorMode = mode is 0 or 1;
        _ai.Duel.IsNewRule = (duelRule >= 4);
        _ai.Duel.IsNewRule2020 = (duelRule >= 5);
        if (_room.Position != (int)PlayerType.Observer)
        {
            SendCurrentDeck();
            // 首次入座由 TypeChange 准备。修改规则只重发 JoinGame，必须重新交牌并准备。
            if (_room.Position >= 0 && _room.Position < (_ai.IsTag ? 4 : 2))
                ReadyForGame();
        }
        _ai.OnJoinGame();
    }

    private void OnChangeSide()
    {
        if (_room.Position == (int)PlayerType.Observer)
            return;
        _chatPlayerOrderSwapped = false;
        SendCurrentDeck();
        _ai.OnJoinGame();
    }

    private void SendCurrentDeck()
    {
        using BinaryWriter deck = GamePacketFactory.Create(CtosMessage.UpdateDeck);
        deck.Write(_deck.Cards.Count + _deck.ExtraCards.Count);
        deck.Write(_deck.SideCards.Count);
        foreach (NamedCard card in _deck.Cards)
            deck.Write(card.Id);
        foreach (NamedCard card in _deck.ExtraCards)
            deck.Write(card.Id);
        foreach (NamedCard card in _deck.SideCards)
            deck.Write(card.Id);
        _connection.Send(deck);
    }

    private void OnTypeChange(BinaryReader packet)
    {
        int type = packet.ReadByte();
        int pos = type & 0xF;
        if (pos == (int)PlayerType.Observer)
        {
            _room.Position = pos;
            _room.IsHost = false;
            return;
        }
        if (pos > 3)
        {
            _connection.Close();
            return;
        }
        _room.Position = pos;
        _room.IsHost = ((type >> 4) & 0xF) != 0;
        ReadyForGame();
    }

    private void ReadyForGame()
    {
        _room.IsReady[_room.Position] = true;
        _connection.Send(CtosMessage.HsReady);
    }

    private void OnPlayerEnter(BinaryReader packet)
    {
        string name = packet.ReadUnicode(20);
        int pos = packet.ReadByte();
        bool isNewOtherDuelist = pos >= 0 && pos < 4 && pos != _room.Position
            && !string.IsNullOrWhiteSpace(name)
            && string.IsNullOrWhiteSpace(_room.Names[pos]);
        if (pos < 8)
            _room.Names[pos] = name;

        // 当 Bot 已在房间内而新对手进入时，略微延后发送欢迎语以确保客户端房间界面就绪可见。
        if (isNewOtherDuelist && _room.Position >= 0 && _room.Position < 4)
        {
            if (Game.ChatIntervalMilliseconds > 0)
                Game.DelayChat(Math.Min(800, Game.DuelStartChatDelayMilliseconds));
            _ai.OnPlayerEnter(name);
        }
    }

    private void OnPlayerChange(BinaryReader packet)
    {
        int change = packet.ReadByte();
        int pos = (change >> 4) & 0xF;
        int state = change & 0xF;
        if (pos > 3)
            return;
        if (state < 8)
        {
            string oldname = _room.Names[pos];
            _room.Names[pos] = null;
            _room.Names[state] = oldname;
            _room.IsReady[pos] = false;
            _room.IsReady[state] = false;
        }
        else if (state == (int)PlayerChange.Ready)
            _room.IsReady[pos] = true;
        else if (state == (int)PlayerChange.NotReady)
            _room.IsReady[pos] = false;
        else if (state == (int)PlayerChange.Leave || state == (int)PlayerChange.Observe)
        {
            _room.IsReady[pos] = false;
            _room.Names[pos] = null;
        }

        bool allPlayersReady = _room.IsReady[0] && _room.IsReady[1] &&
            (!_ai.IsTag || (_room.IsReady[2] && _room.IsReady[3]));
        if (_room.IsHost && allPlayersReady)
            _connection.Send(CtosMessage.HsStart);
    }

    private void OnSelectHand()
    {
        int result = _hand > 0 ? _hand : _ai.OnRockPaperScissors();
        _connection.Send(CtosMessage.HandResult, (byte)result);
    }

    private void OnSelectTp()
    {
        bool start = _ai.OnSelectHand();
        _connection.Send(CtosMessage.TpResult, (byte)(start ? 1 : 0));
    }

    private void OnTimeLimit(BinaryReader packet)
    {
        int player = _ai.Duel.GetLocalPlayer(packet.ReadByte());
        if (player == 0)
            _connection.Send(CtosMessage.TimeConfirm);
    }

    private void OnDuelEnd()
    {
        Game.ClearPendingChats();
        if (!Game.IsInMemoryTransport)
            Thread.Sleep(500);
        _connection.Close();
    }

    private void OnChat(BinaryReader packet)
    {
        if (WindBotRuntime.ServerMode) return;
        int player = packet.ReadUInt16();
        string message = packet.ReadUnicode(256);
        if (player < 4)
        {
            int namePosition = player;
            if (_chatPlayerOrderSwapped && (_ai.IsTag || player < 2))
                namePosition = _ai.IsTag ? player ^ 2 : 1 - player;
            string playerName = _room.Names[namePosition] ?? "Player " + namePosition;
            Logger.DebugWriteLine(playerName + " says: " + message);
        }
        else if (player == 8 || (player >= 11 && player <= 19))
            Logger.DebugWriteLine("System message(" + player + "): " + message);
        else
            Logger.DebugWriteLine("Spectator or unknown message(" + player + "): " + message);
    }

    private void OnErrorMsg(BinaryReader packet)
    {
        int msg = packet.ReadByte();
        // align
        packet.ReadByte();
        packet.ReadByte();
        packet.ReadByte();
        int pcode = packet.ReadInt32();
        Logger.DebugWriteLine("Error message received: " + msg + ", code: " + pcode);
        if (msg == 2) //ERRMSG_DECKERROR
        {
            int code = pcode & 0xFFFFFFF;
            int flag = pcode >> 28;
            if (flag <= 5) //DECKERROR_CARDCOUNT
            {
                _ai.OnDeckError(CardDatabase.Get(code)?.Name ?? "Unknown Card");
            }
            else
                _ai.OnDeckError("DECK");
        }
    }

    private void OnTeammateSurrender()
    {
        if (!Game.IsInMemoryTransport)
            Thread.Sleep(500);
        Game.Surrender();
    }
}
