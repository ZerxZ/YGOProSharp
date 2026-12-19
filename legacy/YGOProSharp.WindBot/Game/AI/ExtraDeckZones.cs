namespace WindBot.Game.AI;

/// <summary>按素材离场后的局面预估我方额外召唤区域。实际可选位置以协议询问为准。</summary>
internal static class ExtraDeckZones
{
    internal static int Available(Duel duel, IList<ClientCard> materials, bool needsLinkZone)
    {
        var mine = duel.Fields[0].MonsterZone;
        var enemy = duel.Fields[1].MonsterZone;
        // 脚本可以在收到 MSG_START 之前加载，此时双方区域尚未初始化。
        if (mine == null || enemy == null)
            return 0;

        bool Stays(ClientCard card) => card != null && materials?.Contains(card) != true;

        int empty = Zones.MainMonsterZones;
        for (int i = 0; i < 5; i++)
            if (Stays(mine[i]))
                empty &= ~(1 << i);
        if (!duel.IsNewRule)
            return empty;

        // 两方的 5、6 号额外怪兽区互为镜像。这里只估算普通占用，不推断额外连接。
        int extra = 0;
        if (!Stays(mine[5]) && !Stays(mine[6]))
        {
            if (!Stays(enemy[6])) extra |= Zones.z5;
            if (!Stays(enemy[5])) extra |= Zones.z6;
        }
        if (duel.IsNewRule2020 && !needsLinkZone)
            return empty | extra;

        // 连接标记的低 16 位是己方区域，高 16 位是对方区域。作为素材的卡不再提供箭头。
        int linked = 0;
        foreach (var card in mine)
            if (Stays(card))
                linked |= card.GetLinkedZones();
        foreach (var card in enemy)
            if (Stays(card))
                linked |= card.GetLinkedZones() >> 16;
        return extra | (linked & empty);
    }
}
