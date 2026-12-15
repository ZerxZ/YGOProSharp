namespace WindBot.Game;

internal sealed partial class DuelEvents
{
    private void OnChaining(BinaryReader packet)
    {
        int cardId = packet.ReadInt32();
        var origin = ReadAddress(packet);
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        var triggerLocation = (CardLocation)packet.ReadByte();
        int triggerSlot = packet.ReadByte();
        int desc = packet.ReadInt32();
        int link = packet.ReadByte();

        if (!_duel.IsBuildingChain || link != _duel.CurrentChain.Count + 1 || (uint)player > 1u)
        {
            _ai.ResetPlans();
            return;
        }

        var card = origin.Resolve(_duel);
        if (card == null)
            card = new ClientCard(cardId, origin.LogicalLocation, origin.IsMaterial ? origin.Position : origin.Sequence,
                origin.IsMaterial ? 0 : origin.Position) { Controller = origin.Player };
        else if (card.Id == 0)
            card.SetId(cardId);

        var info = new ChainInfo(card, player, desc, triggerLocation, triggerSlot);
        if (_debug)
            Logger.WriteLine($"({player} 's {card.Name ?? "UnknownCard"} activate effect from {info.ActivateLocation})");
        _duel.LastChainLocation = info.ActivateLocation;
        _ai.Summons?.StopSelecting();
        // 旧执行器在此回调中仍通过 CurrentChain 查看之前的连锁环。
        _ai.OnChaining(card, player);
        _duel.LastSummonPlayer = -1;
        _duel.AppendLink(info);
        _ai.BindSummonTrigger(player, cardId, triggerLocation, triggerSlot, desc);
        _ai.EffectPlans?.Confirm(link, player, cardId, triggerLocation, triggerSlot, desc);
    }

    private void OnChainSolving(BinaryReader packet)
    {
        int link = packet.ReadByte();
        if (!_duel.BeginResolution(link))
            return;
        _ai.Summons?.Reset();
        _ai.EffectPlans?.Resolve(link);
    }

    private void OnChainNegated(BinaryReader packet)
    {
        int link = packet.ReadByte();
        if (!_duel.IsPendingLink(link) || _duel.NegatedChainIndexList.Contains(link))
            return;
        _duel.NegatedChainIndexList.Add(link);
        _ai.EffectPlans?.Cancel(link);
    }

    private void OnChainSolved(int link)
    {
        // 被无效的连锁可能直接收到 SOLVED。回调内仍可查询本环，返回后立即结束。
        if (link == 0 || (_duel.SolvingChainIndex != link && !_duel.BeginResolution(link)))
            return;
        try
        {
            _ai.OnChainSolved(link);
        }
        finally
        {
            _duel.FinishResolution();
        }
    }

    private void OnChainEnd()
    {
        try
        {
            _ai.OnChainEnd();
        }
        finally
        {
            _duel.ClearChain();
            _duel.SummoningCards.Clear();
        }
    }

    private void OnBecomeTarget(BinaryReader packet)
    {
        int count = packet.ReadByte();
        if (packet.BaseStream.Length - packet.BaseStream.Position < count * sizeof(int))
            return;

        _duel.LastChainTargets.Clear();
        for (int i = 0; i < count; ++i)
        {
            var card = ReadAddress(packet).Resolve(_duel);
            if (card == null)
                continue;
            if (_debug)
                Logger.WriteLine($"({card.Location} 's {card.Name ?? "UnknownCard"} become target)");
            _duel.AddChainTarget(card);
        }
    }
}
