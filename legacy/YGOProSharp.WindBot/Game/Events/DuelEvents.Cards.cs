namespace WindBot.Game;

internal sealed partial class DuelEvents
{
    private void OnUpdateCard(BinaryReader packet) => UpdateCards(packet, single: true);

    private void OnUpdateData(BinaryReader packet) => UpdateCards(packet, single: false);

    private void UpdateCards(BinaryReader packet, bool single)
    {
        if (packet.BaseStream.Length - packet.BaseStream.Position < (single ? 3 : 2))
            return;

        int player = _duel.GetLocalPlayer(packet.ReadByte());
        var location = (CardLocation)packet.ReadByte();
        int start = single ? packet.ReadByte() : 0;
        if ((uint)player > 1u || _duel.Fields[player].CardsAt(location) is not { } cards)
            return;

        int end = single ? Math.Min(start + 1, cards.Count) : cards.Count;
        bool fixedZone = location is CardLocation.MonsterZone or CardLocation.SpellZone;
        List<(ClientCard Card, int? Equip, int[] Targets)> pending = null;
        for (int i = start; i < end; i++)
        {
            var block = CardQuery.ReadBlock(packet, out var query);
            if (block == CardQuery.Block.End)
                break;
            if (block == CardQuery.Block.Empty && fixedZone && cards[i] is { } previous)
            {
                // 手牌和墓地等列表的长度由移动消息维护，只有固定格的空记录能移除卡片。
                previous.ClearEquipRelations();
                previous.ClearCardTargets();
                cards[i] = null;
            }
            if (block != CardQuery.Block.Data)
                continue;

            if (fixedZone)
                cards[i] ??= new ClientCard(0, location, i)
                {
                    Controller = player,
                    IsTeammateCard = _ai.IsTag && player == 0 && !_botDeckActive
                };
            if (cards[i] is not { } card)
                continue;
            card.ApplyValues(query, _duel);
            if (query.EquipAddress.HasValue || query.Targets != null)
                (pending ??= []).Add((card, query.EquipAddress, query.Targets));
        }

        // 同一批内，目标可能比来源晚建。先写完所有格位，再按本次更新后的地址建立关联。
        if (pending != null)
            foreach (var (card, equip, targets) in pending)
                card.ApplyRelations(_duel, equip, targets);
    }

    private void OnConfirmCards(BinaryReader packet)
    {
        /*int playerid = */packet.ReadByte();
        /*int skip_panel = */packet.ReadByte();
        int count = packet.ReadByte();
        for (int i = 0; i < count; ++i)
        {
            int cardId = packet.ReadInt32();
            int player = _duel.GetLocalPlayer(packet.ReadByte());
            int loc = packet.ReadByte();
            int seq = packet.ReadByte();
            ClientCard card = _duel.GetCard(player, (CardLocation)loc, seq);
            if (card != null && cardId > 0)
                card.SetId(cardId);
            if (_debug)
                Logger.WriteLine("(Confirm " + player.ToString() + "'s " + (CardLocation)loc + " card: " + (card?.Name ?? "UnKnowCard") + ")");
        }
    }

    private void OnEquip(BinaryReader packet, bool equip)
    {
        var card = ReadAddress(packet).Resolve(_duel);
        var target = equip ? ReadAddress(packet).Resolve(_duel) : null;
        if (!equip || target != null)
            card?.SetEquipTarget(target);
    }

    private void OnTarget(BinaryReader packet, bool add)
    {
        var owner = ReadAddress(packet).Resolve(_duel);
        var target = ReadAddress(packet).Resolve(_duel);
        if (owner == null || target == null)
            return;
        if (add)
            owner.AddCardTarget(target);
        else
            owner.RemoveCardTarget(target);
    }
}
