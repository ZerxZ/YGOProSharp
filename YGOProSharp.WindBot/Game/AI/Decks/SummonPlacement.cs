namespace WindBot.Game.AI.Decks;

/// <summary>按当前询问提供的区域和表示形式选择站位，返回 0 时交给通用逻辑。</summary>
internal static class SummonPlacement
{
    internal static CardPosition DefendLowAttack(int cardId, IList<CardPosition> positions) =>
        positions.Contains(CardPosition.FaceUpDefence) && CardDatabase.Get(cardId) is { Attack: <= 1000 }
            ? CardPosition.FaceUpDefence : 0;

    internal static int FirstAvailable(int available, params ReadOnlySpan<int> priorities)
    {
        foreach (int zone in priorities)
            if ((available & zone) != 0) return zone;
        return 0;
    }

    internal static int EquipInSameColumn(ClientField field, int monsterId, int available)
    {
        var target = field.MonsterZone.FirstOrDefault(card => card?.Id == monsterId);
        return target is { Sequence: >= 0 and < 5 } ? available & (1 << target.Sequence) : 0;
    }
}
