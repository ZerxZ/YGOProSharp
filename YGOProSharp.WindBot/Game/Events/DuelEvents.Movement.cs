namespace WindBot.Game;

internal sealed partial class DuelEvents
{
    // 交换格位有两种编码。连续两条 MOVE 的第二条仍以被占用前的地址为来源。
    private ClientCard _displaced;

    private void OnMove(BinaryReader packet)
    {
        var displaced = _displaced;
        _displaced = null;
        int code = packet.ReadInt32();
        var from = ReadAddress(packet);
        var to = ReadAddress(packet);
        packet.ReadInt32(); // reason

        if (!from.IsValid(_duel) || !to.IsValid(_duel))
            return;

        bool resume = from.Matches(displaced);
        var source = resume ? displaced : from.Resolve(_duel);
        var host = to.IsMaterial ? to.Host(_duel) : null;
        if (to.IsMaterial && (host == null || host == source))
            return;

        // 整区刷新可能比离场 MOVE 更早清空来源格。目的地址仍然有效，不能漏掉这次入场。
        int trackedCode = code != 0 ? code : source?.Id ?? 0;
        var card = source ?? new ClientCard(code, 0, 0);
        if (_ai.IsTag)
            TrackTagSource(card, from, to, source == null);
        Duel.PrepareMove(card, from.LogicalLocation, to.LogicalLocation);
        if (source != null && !resume)
        {
            if (from.IsMaterial)
                from.Host(_duel).DetachMaterial(from.Position);
            else
                _duel.RemoveCard(from.Location, source, from.Player, from.Sequence);
        }

        if (from.IsFixed && to.IsFixed)
            _displaced = to.Resolve(_duel);
        _duel.PlaceMovedCard(card, code, to, host);
        TrackDeckMove(trackedCode, from.Player, from.Location, to.Player, to.Location);
        ValidateBotDeckCount();
        if (_debug)
            Logger.WriteLine($"({card.Name ?? "UnknownCard"}: {from.Player}.{from.LogicalLocation} -> {to.Player}.{to.LogicalLocation})");
        if (from.Player == 0 && to.Player == 0)
            _ai.EffectPlans?.OnOwnMove(code, from.LogicalLocation, to.LogicalLocation, card.Sequence);
        _ai.Summons?.Moved(card, from.Player, from.LogicalLocation);
        _ai.OnMove(card, from.Player, (int)from.LogicalLocation, to.Player, (int)to.LogicalLocation);
    }

    // 共享场区、墓地、除外区不随执牌者切换。标记跟随实体，不能根据当前格位或卡号重算。
    private void TrackTagSource(ClientCard card, CardAddress from, CardAddress to, bool missing)
    {
        static bool Personal(CardAddress address) => address.Player == 0 &&
            address.Location is CardLocation.Deck or CardLocation.Hand or CardLocation.Extra;

        if (Personal(from) || Personal(to))
            card.IsTeammateCard = !_botDeckActive;
        else if (missing && to.Player == 0 && (from.Location == 0 || from.Player == 0))
            card.IsTeammateCard = !_botDeckActive;
    }

    private void OnSwap(BinaryReader packet)
    {
        int firstCode = packet.ReadInt32();
        var a = ReadAddress(packet);
        int secondCode = packet.ReadInt32();
        var b = ReadAddress(packet);
        var first = a.Resolve(_duel);
        var second = b.Resolve(_duel);
        if (first == null || second == null || a.IsMaterial || b.IsMaterial || first == second)
            return;

        TrackDeckMove(firstCode != 0 ? firstCode : first.Id, a.Player, a.Location, b.Player, b.Location);
        TrackDeckMove(secondCode != 0 ? secondCode : second.Id, b.Player, b.Location, a.Player, a.Location);
        if (_ai.IsTag)
        {
            TrackTagSource(first, a, b, missing: false);
            TrackTagSource(second, b, a, missing: false);
        }
        _duel.SwapCards(a, first, firstCode, b, second, secondCode);
        ValidateBotDeckCount();
    }

    private void OnPosChange(BinaryReader packet)
    {
        int code = packet.ReadInt32();
        var previous = ReadAddress(packet);
        int position = packet.ReadByte();
        var card = previous.Resolve(_duel);
        if (card == null)
            return;

        if (code > 0 && (position & (int)CardPosition.FaceUp) != 0)
            card.SetId(code);
        card.Position = position;
        if ((previous.Position & (int)CardPosition.FaceUp) != 0 && (position & (int)CardPosition.FaceDown) != 0)
        {
            card.ClearEquipRelations();
            card.ClearCardTargets();
        }
        if (_debug)
            Logger.WriteLine($"({card.Name ?? "UnknownCard"} change position to {(CardPosition)position})");
        _ai.OnPosChange(card, previous.Position, position);
    }
}
