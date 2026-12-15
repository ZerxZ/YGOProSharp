using System.Buffers.Binary;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private void OnCardSorting(BinaryReader packet)
    {
        packet.ReadByte(); // player
        int count = packet.ReadByte();
        var original = new ClientCard[count];
        for (int i = 0; i < count; ++i)
        {
            int code = packet.ReadInt32();
            int player = _duel.GetLocalPlayer(packet.ReadByte());
            var location = (CardLocation)packet.ReadByte();
            int sequence = packet.ReadByte();
            // 排序中的牌堆序号仅在本次询问中有效，不能将临时可见的卡号留在牌堆中。
            ClientCard card;
            if ((location & CardLocation.Overlay) != 0)
                card = new ClientCard(code, CardLocation.Overlay, -1);
            else if (location == CardLocation.Deck)
                card = new ClientCard(code, location, sequence);
            else
                card = _duel.GetCard(player, location, sequence) ?? new ClientCard(code, location, sequence);
            card.Controller = player;
            if (code != 0)
                card.SetId(code);
            original[i] = card;
        }

        // 0xff 表示保留原顺序。执行器可能原地排序，传入独立列表以保留原下标。
        _responses.Add([0xff]);
        if (count is 0 or > 64)
        {
            SendResponseBytes([0xff]);
            return;
        }

        byte[] identity = new byte[count];
        for (int i = 0; i < count; ++i)
            identity[i] = (byte)i;
        _responses.Add(identity);

        var sorted = _ai.OnCardSorting(new List<ClientCard>(original));
        SendResponseBytes(EncodeRanks(original, sorted));
    }

    private static byte[] EncodeRanks(ClientCard[] original, IList<ClientCard> sorted)
    {
        if (sorted == null || sorted.Count != original.Length)
            return [0xff];

        // 线协议需要每个原下标对应的新名次。同名卡按对象区分，每个名次只能使用一次。
        byte[] ranks = new byte[original.Length];
        ulong used = 0;
        for (int i = 0; i < original.Length; i++)
        {
            int rank = 0;
            while (rank < sorted.Count && ((used & (1UL << rank)) != 0 || !ReferenceEquals(sorted[rank], original[i])))
                rank++;
            if (rank == sorted.Count)
                return [0xff];
            ranks[i] = (byte)rank;
            used |= 1UL << rank;
        }
        return ranks;
    }

    private void OnSelectCounter(BinaryReader packet)
    {
        _ai.SkipSelection();
        packet.ReadByte(); // player
        int type = packet.ReadUInt16();
        int quantity = packet.ReadUInt16();
        int count = packet.ReadByte();
        if (count is 0 or > 32)
        {
            Reject("指示物候选数量无效或超出响应容量");
            return;
        }

        var cards = new List<ClientCard>(count);
        var counters = new List<int>(count);
        for (int i = 0; i < count; ++i)
        {
            int code = packet.ReadInt32();
            int player = _duel.GetLocalPlayer(packet.ReadByte());
            var location = (CardLocation)packet.ReadByte();
            int sequence = packet.ReadByte();
            counters.Add(packet.ReadUInt16());
            cards.Add(_duel.GetCard(player, location, sequence)
                ?? new ClientCard(code, location, sequence) { Controller = player });
        }

        if (counters.Sum() < quantity)
        {
            Reject("可用指示物数量不足");
            return;
        }

        var used = _ai.OnSelectCounter(type, quantity, cards, counters);
        byte[] response = new byte[count * sizeof(ushort)];
        for (int i = 0; i < count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(i * sizeof(ushort)), checked((ushort)used[i]));
        SendResponseBytes(response);
    }
}
