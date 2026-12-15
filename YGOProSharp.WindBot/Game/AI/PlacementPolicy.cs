using YGOProSharp.Core;

namespace WindBot.Game.AI;

/// <summary>执行器只接收当前一组格位的局部掩码。位置偏好由 Bot 决定，共享区域约束由 Core 校验。</summary>
internal static class PlacementPolicy
{
    private static ReadOnlySpan<int> CenterFirst => [2, 1, 3, 0, 4, 6, 5];

    internal static uint Place(Executor executor, int cardId, uint available, int preferred)
    {
        for (int player = 0; player <= 1; player++)
        {
            int side = (int)(available >> (player * 16)) & 0xffff;
            if ((side & Zones.MonsterZones) != 0)
                return Choose(player, CardLocation.MonsterZone, side & Zones.MonsterZones, 0);
            if (((side >> 8) & Zones.SpellZones) != 0)
                return Choose(player, CardLocation.SpellZone, (side >> 8) & Zones.SpellZones, 8);
            if ((side & 0x2000) != 0)
                return Choose(player, CardLocation.FieldZone, Zones.FieldZone, 8);
            if ((side & 0xc000) != 0)
                return Choose(player, CardLocation.PendulumZone, side >> 14, 14);
        }
        return 0;

        uint Choose(int player, CardLocation location, int filter, int offset)
        {
            int selected = executor.OnSelectPlace(cardId, player, location, filter);
            if ((selected & filter) != 0)
                filter &= selected;
            else if ((preferred & filter) != 0)
                filter &= preferred;

            // 在执行器允许的格位里尽量给队友留空间。指定唯一格位时仍执行原计划。
            int reserved = (int)(Reserved(executor.AI) >> (player * 16 + offset));
            if ((filter & ~reserved) != 0)
                filter &= ~reserved;

            // 灵摆区的局部下标为 0、1，优先右侧，编码为魔陷区的 6、7。
            foreach (int sequence in CenterFirst)
                if ((filter & (1 << sequence)) != 0)
                    return 1u << (player * 16 + offset + sequence);
            return 0;
        }
    }

    internal static uint Reserved(GameAI ai)
    {
        if (!ai.IsTag || !ai.Duel.IsNewRule)
            return 0;
        var field = ai.Duel.Fields[0];
        if (field.MonsterZone == null || field.SpellZone == null)
            return 0;
        uint zones = 0;
        foreach (var card in field.MonsterZone)
            if (TagCardSelection.Protected(card))
                zones |= (uint)card.GetLinkedZones() & Zones.MonsterZones;

        // 同一共享格有两个位号。对方视角的镜像也要留到最后。
        if ((zones & Zones.z5) != 0) zones |= 1u << 22;
        if ((zones & Zones.z6) != 0) zones |= 1u << 21;
        if (Scale(field.SpellZone[0])) zones |= Zones.z4 << 8;
        if (Scale(field.SpellZone[4])) zones |= Zones.z0 << 8;
        return zones;

        static bool Scale(ClientCard card) =>
            TagCardSelection.Protected(card) && card.IsFaceup() && card.HasType(CardType.Pendulum);
    }

    // 禁区询问中只有明确的禁用提示按干扰对方处理。普通 SelectDisableField 也可能用于放置己方卡。
    internal static int[] Prioritize(IEnumerable<int> order, uint reserved, bool hostile, uint selected = 0)
    {
        return order.OrderBy(Rank).ThenByDescending(index => (selected & 1u << index) != 0).ToArray();

        int Rank(int index)
        {
            if ((reserved & 1u << index) != 0) return 3;
            if (!hostile) return 0;
            if (index < 16) return 2;
            return index is 21 or 22 ? 1 : 0;
        }
    }

    internal static uint Disable(int count, uint available, uint selected, uint reserved = 0, bool hostile = false)
    {
        var prompt = new ClassicPlacePrompt(0, count, available);
        selected &= available;
        if (!hostile && selected != 0 && prompt.Allows(selected))
            return selected;

        // 先对方后己方，每边先怪兽区再魔陷区。最后尝试双方场地与灵摆区。
        Span<int> order = stackalloc int[30];
        int i = 0;
        for (int offset = 16; offset >= 0; offset -= 16)
        {
            foreach (int sequence in CenterFirst)
                order[i++] = offset + sequence;
            foreach (int sequence in CenterFirst[..5])
                order[i++] = offset + 8 + sequence;
        }
        for (int offset = 0; offset <= 16; offset += 16)
        {
            order[i++] = offset + 13;
            order[i++] = offset + 15;
            order[i++] = offset + 14;
        }
        if (hostile || (reserved & available) != 0)
            return prompt.Pick(Prioritize(order.ToArray(), reserved, hostile, selected));
        return prompt.Pick(order);
    }
}
