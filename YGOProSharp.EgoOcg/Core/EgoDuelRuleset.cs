using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 数据驱动的对局规则集（由 <see cref="EgoDuelFlags"/> 与大师规则版本派生），
/// 集中封装场地槽位布局、上级召唤祭品曲线、阶段流转、抽卡与手牌上限规则，消除状态机中的散落硬编码。
/// </summary>
public sealed record EgoDuelRuleset
{
    public static readonly ImmutableArray<int> StandardZoneSlots = [0, 1, 2, 3, 4];
    public static readonly ImmutableArray<int> ThreeColumnZoneSlots = [1, 2, 3];

    public required EgoDuelFlags Flags { get; init; }
    public required int MasterRule { get; init; }
    public required ImmutableArray<int> MainMonsterSlots { get; init; }
    public required ImmutableArray<int> MainSpellSlots { get; init; }
    public required int FieldSpellSlot { get; init; }
    public required int OneTributeMinLevel { get; init; }
    public required int TwoTributesMinLevel { get; init; }
    public required int RushDrawTargetHandSize { get; init; }
    public required int? EndPhaseHandLimit { get; init; }

    public bool IsThreeColumnField => (Flags & EgoDuelFlags.ThreeColumnsField) != 0;
    public bool HasStandbyPhase => (Flags & EgoDuelFlags.NoStandbyPhase) == 0;
    public bool HasMainPhase2 => (Flags & EgoDuelFlags.NoMainPhase2) == 0;
    public bool AllowsFirstTurnDraw => (Flags & EgoDuelFlags.FirstTurnDraw) != 0;
    public bool AllowsFirstTurnAttack => (Flags & EgoDuelFlags.AttackFirstTurn) != 0;
    public bool AllowsUnlimitedNormalSummons => (Flags & EgoDuelFlags.UnlimitedSummons) != 0;
    public bool DrawsUntilTargetHandSize => (Flags & EgoDuelFlags.DrawUntil5) != 0;
    public bool DestroysZeroAtkInBattle => (Flags & EgoDuelFlags.ZeroAtkDestroyed) != 0;
    public bool IsPseudoShuffle => (Flags & EgoDuelFlags.PseudoShuffle) != 0;
    public bool IsRelayMode => (Flags & EgoDuelFlags.Relay) != 0;
    public bool HasOneFaceupField => (Flags & EgoDuelFlags.OneFaceupField) != 0;
    public bool AllowsNormalSummonFaceupDefense => (Flags & EgoDuelFlags.NormalSummonFaceupDef) != 0;
    public bool HasInvertedQuickPriority => (Flags & EgoDuelFlags.InvertedQuickPriority) != 0;
    public bool HasExtraDeckRitual => (Flags & EgoDuelFlags.ExtraDeckRitual) != 0;
    public bool CanRepositionIfNonSummonPlayer => (Flags & EgoDuelFlags.CanReposIfNonSumPlayer) != 0;

    public static int InferMasterRule(EgoDuelFlags flags)
    {
        if ((flags & EgoDuelFlags.EmZone) != 0)
            return (flags & EgoDuelFlags.FsxMmZone) != 0 ? 5 : 4;
        if ((flags & EgoDuelFlags.PZone) != 0)
            return 3;
        return (flags & EgoDuelFlags.OcgObsoleteIgnition) != 0 ? 1 : 2;
    }

    public static EgoDuelRuleset From(EgoDuelFlags flags, int masterRule)
    {
        int normalizedRule = Math.Clamp(masterRule, 1, 5);
        ImmutableArray<int> slots = (flags & EgoDuelFlags.ThreeColumnsField) != 0
            ? ThreeColumnZoneSlots
            : StandardZoneSlots;

        return new EgoDuelRuleset
        {
            Flags = flags,
            MasterRule = normalizedRule,
            MainMonsterSlots = slots,
            MainSpellSlots = slots,
            FieldSpellSlot = EgoPlayerField.FieldSpellSlot,
            OneTributeMinLevel = 5,
            TwoTributesMinLevel = 7,
            RushDrawTargetHandSize = 5,
            EndPhaseHandLimit = (flags & EgoDuelFlags.NoHandLimit) != 0 ? null : 6
        };
    }

    public int GetRequiredTributes(EgoCard monster) => GetTributeRange(monster, false).Min;

    internal (int Min, int Max) GetTributeRange(EgoCard monster, bool isSet) =>
        monster.GetTributeRequirement(OneTributeMinLevel, TwoTributesMinLevel, isSet);

    public bool CanNormalSummonOrSet(EgoCard card, int freeMonsterZone, int currentMonsterCount)
    {
        if (!card.IsMonster || card.IsExtraDeckMonster || card.IsType(CardType.Ritual) || card.IsType(CardType.SpSummon) || card.ReviveLimitEnabled)
            return false;

        int tributes = GetRequiredTributes(card);
        return tributes == 0 ? freeMonsterZone >= 0 : currentMonsterCount >= tributes;
    }

    public int GetTurnDrawCount(int turnCount, EgoPlayerField turnPlayerField)
    {
        if (turnCount == 1 && !AllowsFirstTurnDraw)
            return 0;

        if (DrawsUntilTargetHandSize)
            return Math.Max(1, RushDrawTargetHandSize - turnPlayerField.Hand.Count);

        return Math.Max(0, turnPlayerField.DrawCountPerTurn);
    }

    public bool CanEnterBattlePhase(int turnCount, DuelPhase currentPhase) =>
        currentPhase == DuelPhase.Main1 && (turnCount > 1 || AllowsFirstTurnAttack);

    public DuelPhase GetPhaseAfterDraw() => HasStandbyPhase ? DuelPhase.Standby : DuelPhase.Main1;

    public DuelPhase GetPhaseAfterBattleEnd() => HasMainPhase2 ? DuelPhase.Main2 : DuelPhase.End;
}
