using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 单方玩家运行时场面数据（支持 7 格怪兽区含 EMZ、8 格魔陷/场地/灵摆区、以及 Tag 双打后备卡组）。
/// 槽位策略由 <see cref="EgoDuelRuleset"/> 注入，避免硬编码模式分支与重复数组分配。
/// </summary>
public sealed class EgoPlayerField(int teamId)
{
    public const int MonsterZoneCount = 7;
    public const int MainMonsterZoneCount = 5;
    public const int SpellZoneCount = 8;
    public const int MainSpellZoneCount = 5;
    public const int FieldSpellSlot = 5;

    public int TeamId { get; } = teamId;
    public int LifePoints { get; set; } = 8000;
    public int StartHandCount { get; set; } = 5;
    public int DrawCountPerTurn { get; set; } = 1;

    public List<EgoCard> MainDeck { get; } = [];
    public List<EgoCard> Hand { get; } = [];
    public EgoCard?[] MonsterZones { get; } = new EgoCard?[MonsterZoneCount];
    public EgoCard?[] SpellZones { get; } = new EgoCard?[SpellZoneCount];
    public List<EgoCard> Grave { get; } = [];
    public List<EgoCard> Removed { get; } = [];
    public List<EgoCard> Extra { get; } = [];

    public List<EgoCard> TagMainDeck { get; } = [];
    public List<EgoCard> TagExtraDeck { get; } = [];

    public int NormalSummonsUsedThisTurn { get; set; }
    public Dictionary<uint, int> EffectUsageThisTurn { get; } = [];

    public int GetMainMonsterCount()
    {
        int count = 0;
        for (int i = 0; i < MonsterZones.Length; i++)
        {
            if (MonsterZones[i] is not null)
                count++;
        }
        return count;
    }

    public int GetSpellZoneCount()
    {
        int count = 0;
        for (int i = 0; i < SpellZones.Length; i++)
        {
            if (SpellZones[i] is not null)
                count++;
        }
        return count;
    }

    public int FindFirstFreeMonsterZone(ReadOnlySpan<int> allowedSlots)
    {
        foreach (int slot in allowedSlots)
        {
            if ((uint)slot < (uint)MonsterZones.Length && MonsterZones[slot] is null)
                return slot;
        }
        return -1;
    }

    public int FindFirstFreeSpellZone(bool isFieldSpell, ReadOnlySpan<int> allowedSlots, int fieldSlot = FieldSpellSlot)
    {
        if (isFieldSpell)
            return fieldSlot;

        foreach (int slot in allowedSlots)
        {
            if ((uint)slot < (uint)SpellZones.Length && SpellZones[slot] is null)
                return slot;
        }
        return -1;
    }

    public IEnumerable<EgoCard> EnumerateMonsters()
    {
        for (int i = 0; i < MonsterZones.Length; i++)
        {
            if (MonsterZones[i] is { } card)
                yield return card;
        }
    }

    public IEnumerable<EgoCard> EnumerateSpells()
    {
        for (int i = 0; i < SpellZones.Length; i++)
        {
            if (SpellZones[i] is { } card)
                yield return card;
        }
    }

    public IEnumerable<EgoCard> EnumerateActivatableZones()
    {
        for (int i = 0; i < Hand.Count; i++)
            yield return Hand[i];
        foreach (EgoCard monster in EnumerateMonsters())
            yield return monster;
        foreach (EgoCard spell in EnumerateSpells())
            yield return spell;
        for (int i = 0; i < Grave.Count; i++)
            yield return Grave[i];
    }

    public List<EgoCard>? GetCardList(CardLocation location) => location switch
    {
        CardLocation.Deck => MainDeck,
        CardLocation.Hand => Hand,
        CardLocation.Grave => Grave,
        CardLocation.Removed => Removed,
        CardLocation.Extra => Extra,
        _ => null
    };

    public void ReindexList(CardLocation location)
    {
        List<EgoCard>? list = GetCardList(location);
        if (list is null)
            return;
        for (int i = 0; i < list.Count; i++)
            list[i].Sequence = i;
    }

    public void ResetTurnCounters()
    {
        NormalSummonsUsedThisTurn = 0;
        EffectUsageThisTurn.Clear();

        foreach (EgoCard monster in EnumerateMonsters())
        {
            monster.AttackedCount = 0;
            monster.PositionChangedThisTurn = false;
            monster.AnnouncedAttackThisTurn = false;
            monster.Status &= ~(EgoCardStatus.SetTurn | EgoCardStatus.SummonTurn | EgoCardStatus.FlipSummonTurn | EgoCardStatus.SpSummonTurn);
            monster.RemoveResetEffects(EgoResetFlags.PhaseEnd);
        }

        foreach (EgoCard spell in EnumerateSpells())
        {
            spell.Status &= ~EgoCardStatus.SetTurn;
            spell.RemoveResetEffects(EgoResetFlags.PhaseEnd);
        }
    }
}
