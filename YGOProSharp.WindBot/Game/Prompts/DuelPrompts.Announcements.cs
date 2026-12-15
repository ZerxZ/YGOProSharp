using WindBot.Game.AI;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private static List<int> ReadOptions(BinaryReader packet)
    {
        packet.ReadByte(); // player
        int count = packet.ReadByte();
        var values = new List<int>(count);
        for (int i = 0; i < count; ++i)
            values.Add(packet.ReadInt32());
        return values;
    }

    private void SelectIndex(BinaryReader packet, bool announce)
    {
        var options = ReadOptions(packet);
        int count = options.Count;
        _responses.AddIndices(count);
        int selected = announce ? _ai.OnAnnounceNumber(options) : _ai.OnSelectOption(options);
        SendResponseInt((uint)selected < count ? selected : 0);
    }

    private void AnnounceFlags(BinaryReader packet, bool race)
    {
        packet.ReadByte(); // player
        int count = packet.ReadByte();
        int available = packet.ReadInt32() & (race ? 0x03ffffff : 0x7f);
        var bits = new List<int>();
        for (int pending = available; pending != 0; pending &= pending - 1)
            bits.Add(pending & -pending);

        int fallback = 0;
        foreach (int bit in bits.Take(count))
            fallback |= bit;
        _responses.Add(fallback);

        IEnumerable<int> chosen = race
            ? _ai.OnAnnounceRace(count, bits.ConvertAll(x => (CardRace)x))?.Select(x => (int)x)
            : _ai.OnAnnounceAttrib(count, bits.ConvertAll(x => (CardAttribute)x))?.Select(x => (int)x);
        int selected = 0;
        foreach (int bit in (chosen ?? []).Concat(bits))
        {
            if (count == 0)
                break;
            if ((bit & available) == 0 || (bit & (bit - 1)) != 0 || (selected & bit) != 0)
                continue;
            selected |= bit;
            count--;
        }
        SendResponseInt(selected);
    }

    private void OnAnnounceCard(BinaryReader packet)
    {
        var opcodes = ReadOptions(packet);
        var avail = new List<int>();
        // 操作数最多与指令一样多，一次询问复用同一块空间扫描卡库。
        Span<int> stack = stackalloc int[opcodes.Count];
        int firstDeclarableCardId = 0;
        foreach (var card in _repository.GetAllCards())
        {
            if (card.HasType(CardType.Token) || card.Alias != 0)
                continue;
            if (firstDeclarableCardId == 0)
                firstDeclarableCardId = card.Id;
            if (MatchesFilter(card, opcodes, stack))
                avail.Add(card.Id);
        }

        if (avail.Count == 0)
        {
            // 若本地卡库不完整或为自定义滤镜导致未命中，提取表达式中的卡密字面量或退回首张可宣言卡，避免直接抛异常断线。
            for (int i = 0; i + 1 < opcodes.Count; ++i)
            {
                if (opcodes[i + 1] == Opcodes.OPCODE_ISCODE && opcodes[i] > 0)
                    avail.Add(opcodes[i]);
            }
            if (avail.Count == 0 && firstDeclarableCardId > 0)
                avail.Add(firstDeclarableCardId);
            Logger.WriteErrorLine($"OnAnnounceCard found no exact match in CardRepository; falling back to {avail.Count} candidate(s).");
        }

        for (int i = 0; i < avail.Count && i <= PromptResponses.MaxRetries; ++i)
            _responses.Add(avail[i]);

        int selected = _ai.OnAnnounceCard(avail);
        if (avail.Count > 0 && !avail.Contains(selected))
            selected = avail[0];
        SendResponseInt(selected);
    }

    private static bool MatchesFilter(NamedCard card, List<int> opcodes, Span<int> stack)
    {
        int depth = 0;
        foreach (int op in opcodes)
        {
            if (op is >= Opcodes.OPCODE_ADD and <= Opcodes.OPCODE_OR)
            {
                if (depth < 2)
                    continue;
                int rhs = stack[--depth];
                int lhs = stack[depth - 1];
                stack[depth - 1] = op switch
                {
                    Opcodes.OPCODE_ADD => lhs + rhs,
                    Opcodes.OPCODE_SUB => lhs - rhs,
                    Opcodes.OPCODE_MUL => lhs * rhs,
                    Opcodes.OPCODE_DIV => rhs != 0 ? lhs / rhs : 0,
                    Opcodes.OPCODE_AND => lhs != 0 && rhs != 0 ? 1 : 0,
                    Opcodes.OPCODE_OR => lhs != 0 || rhs != 0 ? 1 : 0,
                    _ => throw new InvalidOperationException()
                };
            }
            else if (op is Opcodes.OPCODE_NEG or Opcodes.OPCODE_NOT
                or >= Opcodes.OPCODE_ISCODE and <= Opcodes.OPCODE_ISATTRIBUTE)
            {
                if (depth == 0)
                    continue;
                int value = stack[depth - 1];
                stack[depth - 1] = op switch
                {
                    Opcodes.OPCODE_NEG => -value,
                    Opcodes.OPCODE_NOT => value == 0 ? 1 : 0,
                    Opcodes.OPCODE_ISCODE => value == card.Id ? 1 : 0,
                    Opcodes.OPCODE_ISSETCARD => card.HasSetcode(value) ? 1 : 0,
                    Opcodes.OPCODE_ISTYPE => (value & card.Type) != 0 ? 1 : 0,
                    Opcodes.OPCODE_ISRACE => (value & card.Race) != 0 ? 1 : 0,
                    Opcodes.OPCODE_ISATTRIBUTE => (value & card.Attribute) != 0 ? 1 : 0,
                    _ => throw new InvalidOperationException()
                };
            }
            else
                stack[depth++] = op;
        }
        return depth == 1 && stack[0] != 0;
    }
}
