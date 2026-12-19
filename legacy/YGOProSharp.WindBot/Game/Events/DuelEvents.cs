namespace WindBot.Game;

/// <summary>按消息顺序更新当前席位可见的局面，并在更新点通知执行器和战术追踪器。</summary>
internal sealed partial class DuelEvents(GameAI ai)
{
    private readonly GameAI _ai = ai;
    private readonly Duel _duel = ai.Duel;
    private readonly bool _debug = ai.Game.Debug;
    private bool _botDeckActive;
    private bool _botDeckNeedsInitialHandSync;

    private CardAddress ReadAddress(BinaryReader packet) => CardAddress.Decode(_duel, packet.ReadInt32());

    internal void Start(BinaryReader packet, Deck deck, bool ownDeckActive)
    {
        _displaced = null;
        _duel.Start(packet.ReadByte());
        for (int side = 0; side < 2; side++)
            _duel.Fields[_duel.GetLocalPlayer(side)].LifePoints = packet.ReadInt32();
        for (int side = 0; side < 2; side++)
        {
            int player = _duel.GetLocalPlayer(side);
            _duel.Fields[player].Init(packet.ReadInt16(), packet.ReadInt16(), player);
        }

        _duel.Fields[0].SetInitialDeck(deck.Cards);
        _botDeckActive = ownDeckActive;
        _botDeckNeedsInitialHandSync = _ai.IsTag && !ownDeckActive;
        _duel.Fields[0].DeckTrackingActive = ownDeckActive;
        ValidateBotDeckCount();
    }

    internal void Handle(GameMessage msg, BinaryReader packet)
    {
        // 服务端可能在两条移动之间插入格位刷新。
        if (msg is not (GameMessage.Move or GameMessage.UpdateCard or GameMessage.UpdateData))
            _displaced = null;

        // 不记录临时展示的牌顶与对方里侧额外卡组，避免执行器依赖未公开的顺序。
        switch (msg)
        {
            case GameMessage.Draw: OnDraw(packet); break;
            case GameMessage.ShuffleDeck: OnShuffleDeck(packet); break;
            case GameMessage.ShuffleHand: OnShuffleHidden(packet, CardLocation.Hand); break;
            case GameMessage.ShuffleExtra: OnShuffleHidden(packet, CardLocation.Extra); break;
            case GameMessage.ShuffleSetCard: OnShuffleSetCard(packet); break;
            case GameMessage.SwapGraveDeck: OnSwapGraveDeck(packet); break;
            case GameMessage.ReverseDeck: _duel.DeckReversed = !_duel.DeckReversed; break;
            case GameMessage.TagSwap: OnTagSwap(packet); break;
            case GameMessage.NewTurn: OnNewTurn(packet); break;
            case GameMessage.NewPhase: OnNewPhase(packet); break;
            case GameMessage.Damage: OnDamage(packet); break;
            case GameMessage.PayLpCost: OnDamage(packet); break;
            case GameMessage.Recover: OnRecover(packet); break;
            case GameMessage.LpUpdate: OnLpUpdate(packet); break;
            case GameMessage.Move: OnMove(packet); break;
            case GameMessage.Swap: OnSwap(packet); break;
            case GameMessage.Attack: OnAttack(packet); break;
            case GameMessage.Battle: OnBattleEnded(); break;
            case GameMessage.AttackDisabled: OnBattleEnded(); break;
            case GameMessage.PosChange: OnPosChange(packet); break;
            case GameMessage.Chaining: OnChaining(packet); break;
            case GameMessage.Chained: _ai.EffectPlans?.FinishActivation(packet.ReadByte()); break;
            case GameMessage.ChainSolving: OnChainSolving(packet); break;
            case GameMessage.ChainNegated: OnChainNegated(packet); break;
            case GameMessage.ChainDisabled: OnChainNegated(packet); break;
            case GameMessage.ChainSolved: OnChainSolved(packet.ReadByte()); break;
            case GameMessage.ChainEnd: OnChainEnd(); break;
            case GameMessage.UpdateCard: OnUpdateCard(packet); break;
            case GameMessage.UpdateData: OnUpdateData(packet); break;
            case GameMessage.BecomeTarget: OnBecomeTarget(packet); break;
            case GameMessage.Equip: OnEquip(packet, equip: true); break;
            case GameMessage.Unequip: OnEquip(packet, equip: false); break;
            case GameMessage.CardTarget: OnTarget(packet, add: true); break;
            case GameMessage.CancelTarget: OnTarget(packet, add: false); break;
            case GameMessage.Summoning: OnSummoning(packet, msg); break;
            case GameMessage.Summoned: OnSummoned(special: false); break;
            case GameMessage.SpSummoning: OnSummoning(packet, msg); break;
            case GameMessage.SpSummoned: OnSummoned(special: true); break;
            case GameMessage.FlipSummoning: OnSummoning(packet, msg); break;
            case GameMessage.FlipSummoned: OnSummoned(special: false); break;
            case GameMessage.ConfirmCards: OnConfirmCards(packet); break;
            case GameMessage.PlayerHint: OnPlayerHint(packet); break;
        }
    }

    private void OnNewTurn(BinaryReader packet)
    {
        _duel.Turn++;
        _duel.Player = _duel.GetLocalPlayer(packet.ReadByte());
        _ai.OnNewTurn();
    }

    private void OnNewPhase(BinaryReader packet)
    {
        _duel.Phase = (DuelPhase)packet.ReadInt16();
        if (_debug)
        {
            if (_duel.Phase == DuelPhase.Standby)
                LogField(_duel.Fields[0]);
            Logger.WriteLine($"(Go to {_duel.Phase})");
        }
        _duel.LastSummonPlayer = -1;
        _duel.SummoningCards.Clear();
        _duel.LastSummonedCards.Clear();
        foreach (var field in _duel.Fields)
        {
            field.BattlingMonster = null;
            field.UnderAttack = false;
        }
        foreach (var monster in _duel.Fields[0].GetMonsters())
            monster.Attacked = false;
        _ai.OnNewPhase();
    }

    private static void LogField(ClientField field)
    {
        WriteZone("Hand", field.Hand);
        WriteZone("Spell", field.SpellZone);
        WriteZone("Monster", field.MonsterZone);
        Logger.WriteLine("*********Finish*********");

        static void WriteZone(string label, IEnumerable<ClientCard> cards)
        {
            Logger.WriteLine($"*********Bot {label}*********");
            foreach (var card in cards)
                Logger.WriteLine(card?.Name);
        }
    }

    private void OnDamage(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int final = _duel.Fields[player].LifePoints - packet.ReadInt32();
        if (final < 0) final = 0;
        if (_debug)
            Logger.WriteLine("(" + player.ToString() + " got damage , LifePoint left = " + final.ToString() + ")");
        _duel.Fields[player].LifePoints = final;
    }

    private void OnRecover(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int final = _duel.Fields[player].LifePoints + packet.ReadInt32();
        if (_debug)
            Logger.WriteLine("(" + player.ToString() + " got healed , LifePoint left = " + final.ToString() + ")");
        _duel.Fields[player].LifePoints = final;
    }

    private void OnLpUpdate(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        _duel.Fields[player].LifePoints = packet.ReadInt32();
    }

    private void OnPlayerHint(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int hintType = packet.ReadByte();
        int description = packet.ReadInt32();
        Logger.DebugWriteLine("PlayerHint received: player=" + player + ", hintType=" + hintType + " (" + (PlayerHintType)hintType + "), description=" + description);
        _ai.OnPlayerHint(player, hintType, description);
    }
}
