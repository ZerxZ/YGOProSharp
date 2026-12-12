using YGOProSharp.Abstractions.Ocg.Enums;

namespace YGOProSharp.EgoOcg.Core;

/// <summary>
/// 队伍内后备队员的独立卡组/额外/手牌槽（支持 2v2 / 3v3 / 不对称人数 Tag 与 Relay 接力模式）。
/// </summary>
public sealed class EgoTeamMemberDeck
{
    public List<EgoCard> MainDeck { get; } = [];
    public List<EgoCard> ExtraDeck { get; } = [];
    public List<EgoCard> Hand { get; } = [];
    public bool HasCards => MainDeck.Count > 0 || ExtraDeck.Count > 0 || Hand.Count > 0;
}

/// <summary>
/// 单方玩家运行时场面数据（支持 7 格怪兽区含 EMZ、8 格魔陷/场地/灵摆区、以及任意人数的 Tag/Relay 后备队员卡组）。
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
    public int StartingLifePoints { get; set; } = 8000;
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
    public List<EgoCard> TagHand { get; } = [];

    /// <summary>任意人数队伍的后备队员列表（索引 0 对应下一位后备队员，支持 2v2/3v3 与 Relay 接力）。</summary>
    public List<EgoTeamMemberDeck> ReserveTeammates { get; } = [];
    /// <summary>Relay 模式下已退场队员数（保持 <see cref="PlayerCount"/> 在整局内恒定）。</summary>
    public int EliminatedTeammatesCount { get; set; }
    /// <summary>当前在场执子队员序号（0 为首发队员）。</summary>
    public int ActiveDuelistIndex { get; set; }
    /// <summary>本队伍总人数（含首发、已退场与现存后备队员）。</summary>
    public int PlayerCount => 1 + EliminatedTeammatesCount +
        (ReserveTeammates.Count > 0 ? ReserveTeammates.Count : (TagMainDeck.Count > 0 || TagExtraDeck.Count > 0 || TagHand.Count > 0 ? 1 : 0));

    public int NormalSummonsUsedThisTurn { get; set; }
    internal bool ExtraNormalSummonUsed { get; set; }
    // 次数额度与实际活动分开，效果给予的不占次数的召唤仍算一次活动。
    internal int NormalSummonActivity { get; set; }
    internal int MonsterSetActivity { get; set; }
    public int SpecialSummonsUsedThisTurn { get; set; }
    public int FlipSummonsUsedThisTurn { get; set; }
    public int AttacksDeclaredThisTurn { get; set; }
    public int BattlePhasesEnteredThisTurn { get; set; }
    public int ChainsActivatedThisTurn { get; set; }
    public int BattledCountThisTurn { get; set; }
    public Dictionary<ulong, int> EffectUsageThisTurn { get; } = [];
    public Dictionary<ulong, int> EffectUsageThisDuel { get; } = [];
    public Dictionary<ulong, int> EffectUsageThisChain { get; } = [];
    public List<EgoFlagEffect> PlayerFlagEffects { get; } = [];
    public List<EgoSkillInstance> Skills { get; } = [];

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

    public int CountFreeMonsterZones(ReadOnlySpan<int> allowedSlots)
    {
        int free = 0;
        foreach (int slot in allowedSlots)
        {
            if ((uint)slot < (uint)MonsterZones.Length && MonsterZones[slot] is null)
                free++;
        }
        return free;
    }

    public int CountFreeSpellZones(ReadOnlySpan<int> allowedSlots)
    {
        int free = 0;
        foreach (int slot in allowedSlots)
        {
            if ((uint)slot < (uint)SpellZones.Length && SpellZones[slot] is null)
                free++;
        }
        return free;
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
        for (int i = 0; i < Removed.Count; i++)
            yield return Removed[i];
        for (int i = 0; i < Extra.Count; i++)
            yield return Extra[i];
    }

    public IEnumerable<EgoCard> EnumerateAllCards()
    {
        for (int i = 0; i < MainDeck.Count; i++) yield return MainDeck[i];
        for (int i = 0; i < Hand.Count; i++) yield return Hand[i];
        foreach (EgoCard monster in EnumerateMonsters()) yield return monster;
        foreach (EgoCard spell in EnumerateSpells()) yield return spell;
        for (int i = 0; i < Grave.Count; i++) yield return Grave[i];
        for (int i = 0; i < Removed.Count; i++) yield return Removed[i];
        for (int i = 0; i < Extra.Count; i++) yield return Extra[i];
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

    public void ResetTurnCounters(int previousTurnPlayer)
    {
        ClearTurnCounters();
        RemoveResetEffectsOnPhase(DuelPhase.End, previousTurnPlayer);
    }

    internal void ClearTurnCounters()
    {
        NormalSummonsUsedThisTurn = 0;
        ExtraNormalSummonUsed = false;
        NormalSummonActivity = 0;
        MonsterSetActivity = 0;
        SpecialSummonsUsedThisTurn = 0;
        FlipSummonsUsedThisTurn = 0;
        AttacksDeclaredThisTurn = 0;
        BattlePhasesEnteredThisTurn = 0;
        ChainsActivatedThisTurn = 0;
        BattledCountThisTurn = 0;
        EffectUsageThisTurn.Clear();
        for (int i = 0; i < Skills.Count; i++)
            Skills[i].UsesThisTurn = 0;

        foreach (EgoCard monster in EnumerateMonsters())
        {
            monster.AttackedCount = 0;
            monster.PositionChangedThisTurn = false;
            monster.AnnouncedAttackThisTurn = false;
            monster.DirectAttackedThisTurn = false;
            monster.AttackedCards.Clear();
            monster.BattledCards.Clear();
            monster.Status &= ~(EgoCardStatus.SetTurn | EgoCardStatus.SummonTurn | EgoCardStatus.FlipSummonTurn |
                                EgoCardStatus.SpSummonTurn | EgoCardStatus.CannotChangeForm);
        }

        foreach (EgoCard spell in EnumerateSpells())
        {
            spell.Status &= ~EgoCardStatus.SetTurn;
        }
    }

    internal void RemoveResetEffectsOnPhase(DuelPhase phase, int turnPlayer)
    {
        foreach (EgoCard card in EnumerateAllCards())
            card.RemoveResetEffectsOnPhase(phase, turnPlayer);

        for (int i = PlayerFlagEffects.Count - 1; i >= 0; i--)
        {
            EgoFlagEffect flag = PlayerFlagEffects[i];
            if (!EgoCard.MatchesPhaseReset(flag.Reset, (uint)phase, TeamId, turnPlayer))
                continue;
            flag.ResetCount--;
            if (flag.ResetCount <= 0)
            {
                flag.Effect.IsActive = false;
                PlayerFlagEffects.RemoveAt(i);
            }
        }
    }
}
