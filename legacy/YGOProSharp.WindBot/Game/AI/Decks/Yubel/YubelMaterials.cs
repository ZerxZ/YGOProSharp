using Id = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace WindBot.Game.AI.Decks.Yubel;

/// <summary>连接素材、弃牌代价和除去目标使用不同的优先级。只从调用方提供的候选中挑选。</summary>
internal static class YubelMaterials
{
    private static readonly int[] LinkPriority =
    [
        Id.SHARVARA, Id.YUBEL_TERROR_INCARNATE, Id.UNCHAINED_SOUL_OF_RAGE, Id.UNCHAINED_LORD_OF_YAMA,
        Id.GRUESOME_GRAVE_SQUIRMER, Id.FABLED_LURRIE, Id.LACRIMA_CT, Id.SALAMANGREAT_ALMIRAJ,
        Id.DARK_BECKONING_BEAST, Id.CHAOS_SUMMONING_BEAST, Id.SAMSARA_D_LOTUS, Id.SPIRIT_OF_YUBEL,
        Id.YUBEL, Id.FIENDSMITH_ENGRAVER
    ];

    private static readonly int[] CostPriority =
    [
        Id.SAMSARA_D_LOTUS, Id.FABLED_LURRIE, Id.DARK_BECKONING_BEAST,
        Id.CHAOS_SUMMONING_BEAST, Id.GRUESOME_GRAVE_SQUIRMER, Id.SALAMANGREAT_ALMIRAJ
    ];

    public static bool IsYubel(int id) => id is Id.YUBEL or Id.YUBEL_TERROR_INCARNATE
        or Id.SPIRIT_OF_YUBEL or Id.PHANTOM_OF_YUBEL;

    public static bool IsReserved(int id) => id is Id.PHANTOM_OF_YUBEL or Id.DDD_WAVE_HIGH_KING_CAESAR
        or Id.VARUDASN_FINAL_BRINGER or Id.SP_LITTLE_KNIGHT or Id.GORGONOFZIL or Id.UNCHAINDEDABOMINATION;

    private static bool IsExtraDeckThreat(ClientCard card) =>
        (card.HasType(CardType.Link) && card.LinkCount >= 2)
        || card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz);

    private static int LinkRank(ClientCard card)
    {
        int index = Array.IndexOf(LinkPriority, card.Id);
        return index < 0 ? int.MaxValue : index;
    }

    // 召唤破械神忿怒时保留神王，其他连接召唤使用同一份素材优先级。
    public static ClientCard[] LinkPair(ClientField field, bool keepYama = false) =>
        field.GetMonsters()
            .Where(c => (!keepYama || c.Id != Id.UNCHAINED_LORD_OF_YAMA)
                && !IsReserved(c.Id) && c.EquipCards is not { Count: > 0 } && !IsExtraDeckThreat(c))
            .OrderBy(LinkRank)
            .ThenBy(c => c.Attack)
            .Take(2)
            .ToArray();

    public static int Cost(ClientCard card)
    {
        if (card == null || IsReserved(card.Id)) return int.MaxValue;
        if (IsYubel(card.Id)) return 9000;
        int index = Array.IndexOf(CostPriority, card.Id);
        int score = index < 0 ? 5000 : 10 + index;
        if (index < 0)
        {
            if (IsExtraDeckThreat(card)) score += 2000;
            if (card.EquipCards is { Count: > 0 }) score += 1000;
        }
        return score + Math.Max(0, card.Attack / 100);
    }

    public static int RemovalPriority(ClientCard card)
    {
        int score = Math.Max(0, card.Attack);
        if (card.IsFloodgate()) score += 6000;
        if (card.IsMonsterDangerous()) score += 4000;
        if (card.IsMonsterInvincible()) score += 3500;
        if (card.EquipCards is { Count: > 0 }) score += 800;
        if (card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)) score += 700;
        if (card.HasType(CardType.Link) && card.LinkCount >= 2) score += 700;
        return score;
    }
}
