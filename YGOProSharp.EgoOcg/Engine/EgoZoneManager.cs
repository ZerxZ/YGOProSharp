using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 区域与场面管理器：统一管理卡片移动、槽位分配、表示形式规范化（杜绝魔陷横置等非法姿态）、
/// 离场重置、按区域筛选以及标准 <c>QUERY_*</c> 字节兼容查询。
/// </summary>
internal sealed class EgoZoneManager(EgoDuel duel)
{
    private const int EmptyQueryLength = 4;

    private static readonly (EgoLinkMarker Flag, int DR, int DC)[] LinkDirections =
    [
        (EgoLinkMarker.BottomLeft, -1, -1),
        (EgoLinkMarker.Bottom, -1, 0),
        (EgoLinkMarker.BottomRight, -1, 1),
        (EgoLinkMarker.Left, 0, -1),
        (EgoLinkMarker.Right, 0, 1),
        (EgoLinkMarker.TopLeft, 1, -1),
        (EgoLinkMarker.Top, 1, 0),
        (EgoLinkMarker.TopRight, 1, 1)
    ];

    /// <summary>
    /// 严格对齐 <c>ygopro-core</c>（<c>operations.cpp</c> / <c>processor.cpp</c>）各区域合法表示形式：
    /// - 魔陷区（<see cref="CardLocation.SpellZone"/>）：永远只允许竖置 <c>POS_FACEUP (0x5)</c> 或 <c>POS_FACEDOWN (0xA)</c>，严禁出现守备横置位（0x4 / 0x8）；
    /// - 怪兽区（<see cref="CardLocation.MonsterZone"/>）：Link 怪兽强制表侧攻击 <c>0x1</c>，其余怪兽仅允许 <c>0x1 / 0x4 / 0x8</c>；
    /// - 墓地永远 <c>POS_FACEUP (0x5)</c>；除外区仅 <c>0x5 / 0xA</c>；手牌默认 <c>POS_FACEDOWN (0xA)</c>；卡组/额外区里侧为 <c>0x8</c>、表侧为 <c>0x5</c>。
    /// </summary>
    public static CardPosition NormalizePositionForLocation(EgoCard card, CardLocation location, CardPosition requested)
    {
        switch (location)
        {
            case CardLocation.SpellZone:
            case CardLocation.FieldZone:
            case CardLocation.PendulumZone:
                return (requested & CardPosition.FaceDown) != 0 && (requested & CardPosition.FaceUp) == 0
                    ? CardPosition.FaceDown
                    : CardPosition.FaceUp;

            case CardLocation.MonsterZone:
                if (card.IsType(CardType.Link))
                    return CardPosition.FaceUpAttack;
                return requested switch
                {
                    CardPosition.FaceUpAttack => CardPosition.FaceUpAttack,
                    CardPosition.FaceUpDefence => CardPosition.FaceUpDefence,
                    CardPosition.FaceDownDefence => CardPosition.FaceDownDefence,
                    CardPosition.FaceDown or CardPosition.FaceDownAttack or CardPosition.Defence => CardPosition.FaceDownDefence,
                    _ => CardPosition.FaceUpAttack
                };

            case CardLocation.Grave:
                return CardPosition.FaceUp;

            case CardLocation.Removed:
                return (requested & CardPosition.FaceDown) != 0 && (requested & CardPosition.FaceUp) == 0
                    ? CardPosition.FaceDown
                    : CardPosition.FaceUp;

            case CardLocation.Hand:
                return (requested & CardPosition.FaceUp) != 0 && (requested & CardPosition.FaceDown) == 0
                    ? CardPosition.FaceUp
                    : CardPosition.FaceDown;

            case CardLocation.Deck:
            case CardLocation.Extra:
                return (requested & CardPosition.FaceUp) != 0 && (requested & CardPosition.FaceDown) == 0
                    ? CardPosition.FaceUp
                    : CardPosition.FaceDownDefence;

            default:
                return requested == 0 ? CardPosition.FaceDown : requested;
        }
    }

    public int FindFirstFreeMonsterZone(int player) =>
        duel.Players[player].FindFirstFreeMonsterZone(duel.Ruleset.MainMonsterSlots.AsSpan());

    public int FindFirstFreeSpellZone(int player, bool isFieldSpell) =>
        duel.Players[player].FindFirstFreeSpellZone(isFieldSpell, duel.Ruleset.MainSpellSlots.AsSpan(), duel.Ruleset.FieldSpellSlot);

    public (int LeftSlot, int RightSlot) GetPendulumZoneSlots() =>
        (duel.Flags & EgoDuelFlags.SeparatePZone) != 0 ? (6, 7) : (0, 4);

    public int FindFirstFreePendulumZone(int player)
    {
        if ((uint)player > 1U)
            return -1;
        (int left, int right) = GetPendulumZoneSlots();
        EgoPlayerField pf = duel.Players[player];
        if ((uint)left < (uint)pf.SpellZones.Length && pf.SpellZones[left] is null)
            return left;
        if ((uint)right < (uint)pf.SpellZones.Length && pf.SpellZones[right] is null)
            return right;
        return -1;
    }

    public int CountFreeMonsterZones(int player) =>
        duel.Players[player].CountFreeMonsterZones(duel.Ruleset.MainMonsterSlots.AsSpan());

    public int CountFreeSpellZones(int player) =>
        duel.Players[player].CountFreeSpellZones(duel.Ruleset.MainSpellSlots.AsSpan());

    public void MoveCard(
        EgoCard card,
        int newController,
        CardLocation newLocation,
        int newSequence,
        CardPosition newPosition,
        EgoReason reason,
        bool toDeckBottom = false)
    {
        // 将虚拟区域（FieldZone / PendulumZone）映射回物理 SpellZone
        bool toPendulumZone = newLocation == CardLocation.PendulumZone;
        if (newLocation == CardLocation.FieldZone)
        {
            newLocation = CardLocation.SpellZone;
            newSequence = duel.Ruleset.FieldSpellSlot;
        }
        else if (toPendulumZone)
        {
            newLocation = CardLocation.SpellZone;
            (int pLeft, int pRight) = GetPendulumZoneSlots();
            if (newSequence == 0) newSequence = pLeft;
            else if (newSequence == 1) newSequence = pRight;
            EgoPlayerField destField = duel.Players[newController];
            if ((newSequence != pLeft && newSequence != pRight) ||
                ((uint)newSequence < (uint)destField.SpellZones.Length && destField.SpellZones[newSequence] is not null))
            {
                int freeP = FindFirstFreePendulumZone(newController);
                if (freeP >= 0) newSequence = freeP;
            }
        }

        CardPosition normalizedPos = NormalizePositionForLocation(card, newLocation, newPosition);
        uint prevInfoLoc = card.GetInfoLocation();
        CardLocation oldLocation = card.Location;
        int oldController = card.Controller;
        bool wasOnField = card.IsOnField;
        bool willBeOnField = newLocation is CardLocation.MonsterZone or CardLocation.SpellZone;
        bool leftField = wasOnField && !willBeOnField;

        RemoveCardFromCurrentLocation(card);

        card.PreviousController = oldController;
        card.PreviousLocation = oldLocation;
        card.PreviousSequence = card.Sequence;
        card.PreviousPosition = card.Position;
        card.PreviousInPendulumZone = card.IsInPendulumZone;
        card.Destination = newLocation;
        if (wasOnField)
        {
            card.PreviousCodeOnField = card.GetCode();
            card.PreviousCode2OnField = card.GetAnotherCode();
            card.PreviousSetCodesOnField = card.GetEffectiveSetCodes();
            card.PreviousTypeOnField = card.GetTypeFlags();
            card.PreviousCardTypeOnField = card.GetCardType();
            card.PreviousLevelOnField = card.GetLevel();
            card.PreviousRankOnField = card.GetRank();
            card.PreviousAttributeOnField = card.GetAttribute();
            card.PreviousRaceOnField = card.GetRace();
            card.PreviousAttackOnField = card.GetAttack();
            card.PreviousDefenseOnField = card.GetDefense();
            card.PreviousOverlayCountOnField = card.XyzMaterials.Count;
        }
        card.Reason = reason;
        if (duel.Chains.ActiveContextLink is { } activeLink && (reason & EgoReason.Effect) != 0)
        {
            card.ReasonEffect = activeLink.Effect;
            card.ReasonPlayer = activeLink.TriggerPlayer;
        }
        else if ((reason & EgoReason.Effect) == 0)
        {
            card.ReasonEffect = null;
            card.ReasonPlayer = newController;
        }

        // 计算精准的 RESET_* 掩码（对齐 ygopro-core operations.cpp）
        EgoResetFlags resetMask = ComputeMoveResetFlags(oldLocation, oldController, newLocation, newController, normalizedPos);
        if (resetMask != EgoResetFlags.None)
            card.RemoveResetEffects(resetMask);

        if (leftField)
        {
            card.Counters.Clear();
            card.AddedMonsterAttributeType = 0;
            card.Status &= ~(EgoCardStatus.Disabled | EgoCardStatus.SetTurn | EgoCardStatus.SummonTurn |
                             EgoCardStatus.FlipSummonTurn | EgoCardStatus.SpSummonTurn | EgoCardStatus.CannotChangeForm |
                             EgoCardStatus.AttackCanceled | EgoCardStatus.BattleDestroyed);
            card.AttackedCount = 0;
            card.PositionChangedThisTurn = false;
            card.AnnouncedAttackThisTurn = false;
            card.DirectAttackedThisTurn = false;
            card.AttackedCards.Clear();
            card.BattledCards.Clear();

            // 解除装备关系：装备卡自身离场时解绑；被装备怪兽离场时将装备卡送墓
            if (card.EquipTarget is { } equippedMon)
            {
                card.PreviousEquipTarget = equippedMon;
                equippedMon.EquipCards.Remove(card);
                card.EquipTarget = null;
            }
            card.ClearAllCardTargets();
        }

        List<EgoCard>? detachedEquips = null;
        if (leftField && card.EquipCards.Count > 0)
        {
            detachedEquips = [.. card.EquipCards];
            card.EquipCards.Clear();
            for (int i = 0; i < detachedEquips.Count; i++)
            {
                detachedEquips[i].PreviousEquipTarget = card;
                detachedEquips[i].EquipTarget = null;
            }
        }

        PlaceCardInternal(card, newController, newLocation, newSequence, normalizedPos, toDeckBottom);
        card.IsInPendulumZone = toPendulumZone && card.Location == CardLocation.SpellZone;
        duel.EmitEvent(new EgoCardMovedEvent(card, prevInfoLoc, card.GetInfoLocation(), reason));

        // 若超量怪兽离场，残留超量素材按规则送墓
        if (leftField && card.XyzMaterials.Count > 0)
        {
            List<EgoCard> mats = [.. card.XyzMaterials];
            card.XyzMaterials.Clear();
            for (int i = 0; i < mats.Count; i++)
            {
                mats[i].OverlayTarget = null;
                duel.SendToGrave(mats[i], EgoReason.Rule | EgoReason.LostOverlay);
            }
        }

        if (detachedEquips is not null && (duel.Flags & EgoDuelFlags.EquipNotSentIfMissingTarget) == 0)
        {
            for (int i = 0; i < detachedEquips.Count; i++)
            {
                EgoCard eq = detachedEquips[i];
                if (eq.IsOnField)
                    duel.Destroy(eq, EgoReason.Rule | EgoReason.LostTarget);
            }
        }
    }

    public void RemoveCardFromCurrentLocation(EgoCard card)
    {
        if ((uint)card.Controller > 1U)
            return;

        EgoPlayerField field = duel.Players[card.Controller];
        if (card.Location == CardLocation.MonsterZone)
        {
            if ((uint)card.Sequence < (uint)field.MonsterZones.Length && ReferenceEquals(field.MonsterZones[card.Sequence], card))
                field.MonsterZones[card.Sequence] = null;
            return;
        }

        if (card.Location == CardLocation.SpellZone)
        {
            if ((uint)card.Sequence < (uint)field.SpellZones.Length && ReferenceEquals(field.SpellZones[card.Sequence], card))
                field.SpellZones[card.Sequence] = null;
            return;
        }

        if (card.Location == CardLocation.Overlay && card.OverlayTarget is { } host)
        {
            host.XyzMaterials.Remove(card);
            card.OverlayTarget = null;
            return;
        }

        List<EgoCard>? list = field.GetCardList(card.Location);
        if (list is not null && list.Remove(card))
            field.ReindexList(card.Location);
    }

    public void PlaceCardInternal(
        EgoCard card,
        int controller,
        CardLocation location,
        int sequence,
        CardPosition position,
        bool toDeckBottom = false)
    {
        bool isPZonePlace = location == CardLocation.PendulumZone;
        if (location == CardLocation.FieldZone)
        {
            location = CardLocation.SpellZone;
            sequence = duel.Ruleset.FieldSpellSlot;
        }
        else if (isPZonePlace)
        {
            location = CardLocation.SpellZone;
            (int pLeft, int pRight) = GetPendulumZoneSlots();
            if (sequence == 0) sequence = pLeft;
            else if (sequence == 1) sequence = pRight;
        }

        EgoPlayerField field = duel.Players[controller];
        card.Controller = controller;
        card.Location = location;
        card.IsInPendulumZone = isPZonePlace && location == CardLocation.SpellZone;
        card.Position = NormalizePositionForLocation(card, location, position);

        if (location == CardLocation.MonsterZone)
        {
            int slot = (uint)sequence < (uint)field.MonsterZones.Length && field.MonsterZones[sequence] is null
                ? sequence
                : FindFirstFreeMonsterZone(controller);
            if (slot >= 0)
            {
                field.MonsterZones[slot] = card;
                card.Sequence = slot;
            }
            return;
        }

        if (location == CardLocation.SpellZone)
        {
            int slot = (uint)sequence < (uint)field.SpellZones.Length && field.SpellZones[sequence] is null
                ? sequence
                : isPZonePlace
                    ? FindFirstFreePendulumZone(controller)
                    : FindFirstFreeSpellZone(controller, card.IsType(CardType.Field));
            if (slot >= 0)
            {
                field.SpellZones[slot] = card;
                card.Sequence = slot;
            }
            return;
        }

        List<EgoCard>? list = field.GetCardList(location);
        if (list is not null)
        {
            if (location == CardLocation.Deck && toDeckBottom)
            {
                list.Insert(0, card);
                field.ReindexList(CardLocation.Deck);
            }
            else
            {
                card.Sequence = list.Count;
                list.Add(card);
            }
        }
    }

    public EgoGroup GetMatchingGroup(int player, CardLocation selfLocations, CardLocation oppLocations, Func<EgoCard, bool>? filter = null)
    {
        EgoGroup result = new();
        CollectFromLocations(player, selfLocations, filter, result);
        CollectFromLocations(1 - player, oppLocations, filter, result);
        return result;
    }

    public EgoCard? GetCardAt(int player, CardLocation location, int sequence)
    {
        if ((uint)player > 1U || sequence < 0)
            return null;

        EgoPlayerField field = duel.Players[player];
        return location switch
        {
            CardLocation.MonsterZone => sequence < field.MonsterZones.Length ? field.MonsterZones[sequence] : null,
            CardLocation.SpellZone => sequence < field.SpellZones.Length ? field.SpellZones[sequence] : null,
            CardLocation.FieldZone => field.SpellZones[duel.Ruleset.FieldSpellSlot],
            _ => field.GetCardList(location) is { } list && sequence < list.Count ? list[sequence] : null
        };
    }

    public int QueryFieldCount(int player, CardLocation location)
    {
        if ((uint)player > 1U)
            return 0;

        EgoPlayerField field = duel.Players[player];
        return location switch
        {
            CardLocation.Deck => field.MainDeck.Count,
            CardLocation.Hand => field.Hand.Count,
            CardLocation.MonsterZone => field.GetMainMonsterCount(),
            CardLocation.SpellZone => field.GetSpellZoneCount(),
            CardLocation.FieldZone => field.SpellZones[duel.Ruleset.FieldSpellSlot] is not null ? 1 : 0,
            CardLocation.Grave => field.Grave.Count,
            CardLocation.Removed => field.Removed.Count,
            CardLocation.Extra => field.Extra.Count,
            _ => 0
        };
    }

    public int QueryCard(int player, CardLocation location, int sequence, Span<byte> destination, uint queryFlag) =>
        WriteSlotQuery(GetCardAt(player, location, sequence), destination, queryFlag);

    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, uint queryFlag)
    {
        if ((uint)player > 1U)
            return 0;

        EgoPlayerField field = duel.Players[player];
        int offset = 0;

        if (location == CardLocation.MonsterZone)
        {
            for (int i = 0; i < field.MonsterZones.Length; i++)
                offset += WriteSlotQuery(field.MonsterZones[i], destination[offset..], queryFlag);
            return offset;
        }

        if (location == CardLocation.SpellZone)
        {
            for (int i = 0; i < field.SpellZones.Length; i++)
                offset += WriteSlotQuery(field.SpellZones[i], destination[offset..], queryFlag);
            return offset;
        }

        List<EgoCard>? list = field.GetCardList(location);
        if (list is null)
            return 0;

        for (int i = 0; i < list.Count; i++)
            offset += list[i].WriteQueryInfos(destination[offset..], queryFlag);
        return offset;
    }

    public int QueryFieldInfo(Span<byte> destination)
    {
        int offset = 0;
        destination[offset++] = (byte)GameMessage.ReloadField;
        destination[offset++] = (byte)duel.MasterRule;

        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField field = duel.Players[p];
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(offset, 4), field.LifePoints);
            offset += 4;

            for (int m = 0; m < EgoPlayerField.MonsterZoneCount; m++)
            {
                if (field.MonsterZones[m] is { } mc)
                {
                    destination[offset++] = 1;
                    destination[offset++] = (byte)mc.Position;
                    destination[offset++] = (byte)mc.XyzMaterials.Count;
                }
                else
                {
                    destination[offset++] = 0;
                }
            }

            for (int s = 0; s < EgoPlayerField.SpellZoneCount; s++)
            {
                if (field.SpellZones[s] is { } sc)
                {
                    destination[offset++] = 1;
                    destination[offset++] = (byte)sc.Position;
                }
                else
                {
                    destination[offset++] = 0;
                }
            }

            int extraPendulumCount = 0;
            for (int i = 0; i < field.Extra.Count; i++)
            {
                if (field.Extra[i].IsFaceUp)
                    extraPendulumCount++;
            }

            destination[offset++] = (byte)Math.Min(255, field.MainDeck.Count);
            destination[offset++] = (byte)Math.Min(255, field.Hand.Count);
            destination[offset++] = (byte)Math.Min(255, field.Grave.Count);
            destination[offset++] = (byte)Math.Min(255, field.Removed.Count);
            destination[offset++] = (byte)Math.Min(255, field.Extra.Count);
            destination[offset++] = (byte)Math.Min(255, extraPendulumCount);
        }

        IReadOnlyList<EgoChainLink> chain = duel.CurrentChain;
        destination[offset++] = (byte)chain.Count;
        for (int i = 0; i < chain.Count; i++)
        {
            EgoChainLink link = chain[i];
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.TriggerCode != 0 ? link.TriggerCode : link.Handler.Code);
            offset += 4;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Handler.GetInfoLocation());
            offset += 4;
            destination[offset++] = (byte)link.TriggerController;
            destination[offset++] = (byte)link.TriggerLocation;
            destination[offset++] = (byte)link.TriggerSequence;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Effect.Description);
            offset += 4;
        }

        return offset;
    }

    // ==================== 纵列、连接箭头与 EMZ 空间拓扑（参考 EDOPro card.cpp / field.cpp） ====================

    /// <summary>
    /// 将场上卡片映射到玩家 0 视角的统一 2D 棋盘坐标 <c>(row, col)</c>：
    /// row 0 = P0 魔陷，row 1 = P0 主怪，row 2 = EMZ(col 1/3)，row 3 = P1 主怪，row 4 = P1 魔陷。
    /// 不在可拓扑格内（例如场地区、手牌、墓地）返回 <c>false</c>。
    /// </summary>
    public bool TryGetBoardCoord(EgoCard card, out int row, out int col)
    {
        row = -1;
        col = -1;
        if (card is null || (uint)card.Controller > 1U)
            return false;

        if (card.Location == CardLocation.MonsterZone)
        {
            if (card.Sequence is >= 0 and <= 4)
            {
                row = card.Controller == 0 ? 1 : 3;
                col = card.Controller == 0 ? card.Sequence : 4 - card.Sequence;
                return true;
            }
            if (card.Sequence == 5)
            {
                row = 2;
                col = card.Controller == 0 ? 1 : 3;
                return true;
            }
            if (card.Sequence == 6)
            {
                row = 2;
                col = card.Controller == 0 ? 3 : 1;
                return true;
            }
            return false;
        }

        if (card.Location == CardLocation.SpellZone && card.Sequence is >= 0 and <= 4)
        {
            row = card.Controller == 0 ? 0 : 4;
            col = card.Controller == 0 ? card.Sequence : 4 - card.Sequence;
            return true;
        }

        return false;
    }

    /// <summary>获取卡片在统一 P0 坐标系下的纵列索引（0..4），非纵列格返回 -1。</summary>
    public int GetColumnIndex(EgoCard card) => TryGetBoardCoord(card, out _, out int col) ? col : -1;

    /// <summary>
    /// 获取与 <paramref name="card"/> 同一纵列（及控制者视角左右扩展 <paramref name="left"/> / <paramref name="right"/> 列）
    /// 内的所有其他场上卡片（含 EMZ 怪兽，不含 <paramref name="card"/> 自身）。
    /// </summary>
    public EgoGroup GetColumnGroup(EgoCard card, int left = 0, int right = 0)
    {
        EgoGroup result = new();
        if (!TryGetBoardCoord(card, out _, out int centerCol))
            return result;

        int minCol = card.Controller == 0 ? centerCol - Math.Max(0, left) : centerCol - Math.Max(0, right);
        int maxCol = card.Controller == 0 ? centerCol + Math.Max(0, right) : centerCol + Math.Max(0, left);

        for (int p = 0; p < 2; p++)
        {
            EgoPlayerField field = duel.Players[p];
            foreach (EgoCard other in field.EnumerateMonsters().Concat(field.EnumerateSpells()))
            {
                if (ReferenceEquals(other, card))
                    continue;
                if (TryGetBoardCoord(other, out _, out int otherCol) && otherCol >= minCol && otherCol <= maxCol)
                    result.AddCard(other);
            }
        }
        return result;
    }

    public bool IsAllColumn(EgoCard card)
    {
        if (!TryGetBoardCoord(card, out _, out int col))
            return false;

        int expectedSlots = 4; // 双方主怪 + 双方主魔陷
        if ((duel.Flags & EgoDuelFlags.EmZone) != 0 && (col == 1 || col == 3))
            expectedSlots = 5;

        return GetColumnGroup(card).Count + 1 >= expectedSlots;
    }

    /// <summary>枚举某张表侧连接怪兽（或在魔陷区带有连接箭头的卡）所指向的所有合法怪兽格。</summary>
    public IEnumerable<(int Player, int MonsterSequence)> EnumerateLinkedMonsterSlots(EgoCard card)
    {
        if (card is null || !card.IsOnField || !card.IsFaceUp)
            yield break;

        uint markers = card.GetLinkMarker();
        if (markers == 0)
            yield break;

        if (!TryGetBoardCoord(card, out int row, out int col))
            yield break;

        int dirSign = card.Controller == 0 ? 1 : -1;
        bool hasEmz = (duel.Flags & EgoDuelFlags.EmZone) != 0;
        bool threeCol = duel.Ruleset.IsThreeColumnField;

        for (int i = 0; i < LinkDirections.Length; i++)
        {
            if ((markers & (uint)LinkDirections[i].Flag) == 0)
                continue;

            int nr = row + dirSign * LinkDirections[i].DR;
            int nc = col + dirSign * LinkDirections[i].DC;
            if (nc < 0 || nc > 4)
                continue;
            if (threeCol && nc is < 1 or > 3)
                continue;

            if (nr == 1)
            {
                yield return (0, nc);
            }
            else if (nr == 3)
            {
                yield return (1, 4 - nc);
            }
            else if (nr == 2 && hasEmz && (nc == 1 || nc == 3))
            {
                int p0Seq = nc == 1 ? 5 : 6;
                int p1Seq = nc == 1 ? 6 : 5;
                if (duel.Players[1].MonsterZones[p1Seq] is not null)
                    yield return (1, p1Seq);
                else
                    yield return (0, p0Seq);
            }
        }
    }

    public EgoGroup GetLinkedGroup(EgoCard card)
    {
        EgoGroup result = new();
        foreach ((int p, int seq) in EnumerateLinkedMonsterSlots(card))
        {
            EgoCard? target = duel.Players[p].MonsterZones[seq];
            if (target is not null && !ReferenceEquals(target, card))
                result.AddCard(target);
        }
        return result;
    }

    public EgoGroup GetMutualLinkedGroup(EgoCard card)
    {
        EgoGroup linked = GetLinkedGroup(card);
        EgoGroup mutual = new();
        foreach (EgoCard target in linked)
        {
            if (GetLinkedGroup(target).Contains(card))
                mutual.AddCard(target);
        }
        return mutual;
    }

    public bool IsLinked(EgoCard card)
    {
        if (card is null || card.Location != CardLocation.MonsterZone)
            return false;
        if (GetLinkedGroup(card).Count > 0)
            return true;

        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard other in duel.Players[p].EnumerateMonsters().Concat(duel.Players[p].EnumerateSpells()))
            {
                if (!ReferenceEquals(other, card) && GetLinkedGroup(other).Contains(card))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 判断 <paramref name="card"/> 是否处于连通两个额外怪兽区（EMZ col 1 与 col 3）的互相连接（Extra Link）图分量中。
    /// </summary>
    public bool IsExtraLinked(EgoCard card)
    {
        if (card is null || card.Location != CardLocation.MonsterZone || (duel.Flags & EgoDuelFlags.EmZone) == 0)
            return false;

        HashSet<EgoCard> visited = new(ReferenceEqualityComparer.Instance);
        Queue<EgoCard> queue = new();
        visited.Add(card);
        queue.Enqueue(card);

        bool reachedLeftEmz = false;
        bool reachedRightEmz = false;

        while (queue.Count > 0)
        {
            EgoCard current = queue.Dequeue();
            if (TryGetBoardCoord(current, out int r, out int c) && r == 2)
            {
                if (c == 1) reachedLeftEmz = true;
                if (c == 3) reachedRightEmz = true;
                if (reachedLeftEmz && reachedRightEmz)
                    return true;
            }

            foreach (EgoCard neighbor in GetMutualLinkedGroup(current))
            {
                if (visited.Add(neighbor))
                    queue.Enqueue(neighbor);
            }
        }

        return reachedLeftEmz && reachedRightEmz;
    }

    /// <summary>
    /// 计算 <paramref name="card"/> 指向的怪兽区 32 位位掩码（低 16 位为 <paramref name="relativeToPlayer"/> 侧，高 16 位为对手侧）。
    /// </summary>
    public uint GetLinkedZoneMask(EgoCard card, int relativeToPlayer)
    {
        uint mask = 0;
        foreach ((int p, int seq) in EnumerateLinkedMonsterSlots(card))
        {
            int shift = p == relativeToPlayer ? seq : (16 + seq);
            mask |= 1U << shift;
        }
        return mask;
    }

    public uint GetFreeLinkedZoneMask(EgoCard card, int relativeToPlayer)
    {
        uint mask = 0;
        foreach ((int p, int seq) in EnumerateLinkedMonsterSlots(card))
        {
            if (!duel.CheckLocation(p, CardLocation.MonsterZone, seq))
                continue;
            int shift = p == relativeToPlayer ? seq : (16 + seq);
            mask |= 1U << shift;
        }
        return mask;
    }

    /// <summary>
    /// 计算指定玩家全场上由所有连接怪兽所指向的可用主怪兽区位掩码（低 5 位 0..4）。
    /// </summary>
    public uint GetAllLinkedMainMonsterZoneMask(int player)
    {
        uint mask = 0;
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard c in duel.Players[p].EnumerateMonsters().Concat(duel.Players[p].EnumerateSpells()))
            {
                if (!c.IsFaceUp)
                    continue;
                mask |= GetLinkedZoneMask(c, player) & 0x1FU;
            }
        }
        return mask;
    }

    /// <summary>计算与 <paramref name="card"/> 同纵列（按目标区域 <paramref name="loc"/>）的 32 位区域位掩码。</summary>
    public uint GetColumnZoneMask(EgoCard card, CardLocation loc, int relativeToPlayer)
    {
        if (!TryGetBoardCoord(card, out _, out int col))
            return 0U;

        uint mask = 0U;
        for (int p = 0; p < 2; p++)
        {
            int localCol = p == 0 ? col : 4 - col;
            int baseShift = p == relativeToPlayer ? 0 : 16;
            if ((loc & CardLocation.MonsterZone) != 0)
            {
                mask |= 1U << (baseShift + localCol);
                if ((duel.Flags & EgoDuelFlags.EmZone) != 0 && (col == 1 || col == 3))
                {
                    int emzSeq = p == 0 ? (col == 1 ? 5 : 6) : (col == 1 ? 6 : 5);
                    mask |= 1U << (baseShift + emzSeq);
                }
            }
            if ((loc & CardLocation.SpellZone) != 0)
                mask |= 1U << (baseShift + 8 + localCol);
        }
        return mask;
    }

    /// <summary>计算与 <paramref name="card"/> 处于互相连接状态的怪兽格 32 位位掩码。</summary>
    public uint GetMutualLinkedZoneMask(EgoCard card, int relativeToPlayer)
    {
        uint mask = 0U;
        foreach (EgoCard other in GetMutualLinkedGroup(card))
        {
            int shift = other.Controller == relativeToPlayer ? other.Sequence : (16 + other.Sequence);
            mask |= 1U << shift;
        }
        return mask;
    }

    /// <summary>收集指定视角下处于连接箭头指向区域的全部卡片集合。</summary>
    public EgoGroup GetLinkedGroupByLocations(int relativePlayer, CardLocation selfLoc, CardLocation oppLoc)
    {
        EgoGroup res = new();
        if ((uint)relativePlayer > 1U)
            return res;

        uint linkedMask = 0U;
        for (int p = 0; p < 2; p++)
        {
            foreach (EgoCard m in duel.Players[p].EnumerateMonsters().Concat(duel.Players[p].EnumerateSpells()))
            {
                if (m.IsFaceUp && m.GetLinkMarker() != 0)
                    linkedMask |= GetLinkedZoneMask(m, relativePlayer);
            }
        }

        void Scan(int player, CardLocation loc, int baseShift)
        {
            EgoPlayerField pf = duel.Players[player];
            if ((loc & CardLocation.MonsterZone) != 0)
            {
                for (int seq = 0; seq < pf.MonsterZones.Length; seq++)
                {
                    if ((linkedMask & (1U << (baseShift + seq))) != 0 && pf.MonsterZones[seq] is { } c)
                        res.AddCard(c);
                }
            }
            if ((loc & CardLocation.SpellZone) != 0)
            {
                for (int seq = 0; seq < 5; seq++)
                {
                    if ((linkedMask & (1U << (baseShift + 8 + seq))) != 0 && pf.SpellZones[seq] is { } c)
                        res.AddCard(c);
                }
            }
        }

        Scan(relativePlayer, selfLoc, 0);
        Scan(1 - relativePlayer, oppLoc, 16);
        return res;
    }

    /// <summary>交换同一玩家场上两张怪兽的怪兽区序号。</summary>
    public bool SwapSequence(EgoCard a, EgoCard b)
    {
        if (a is null || b is null || ReferenceEquals(a, b))
            return false;
        if (a.Controller != b.Controller || a.Location != CardLocation.MonsterZone || b.Location != CardLocation.MonsterZone)
            return false;
        if ((uint)a.Controller > 1U)
            return false;

        EgoPlayerField pf = duel.Players[a.Controller];
        int seqA = a.Sequence;
        int seqB = b.Sequence;
        if ((uint)seqA >= (uint)pf.MonsterZones.Length || (uint)seqB >= (uint)pf.MonsterZones.Length)
            return false;

        uint prevA = a.GetInfoLocation();
        uint prevB = b.GetInfoLocation();
        pf.MonsterZones[seqA] = b;
        pf.MonsterZones[seqB] = a;
        a.PreviousSequence = seqA;
        b.PreviousSequence = seqB;
        a.Sequence = seqB;
        b.Sequence = seqA;
        duel.EmitEvent(new EgoCardMovedEvent(a, prevA, a.GetInfoLocation(), EgoReason.Effect));
        duel.EmitEvent(new EgoCardMovedEvent(b, prevB, b.GetInfoLocation(), EgoReason.Effect));
        duel.EventBus.Raise(EgoEffectCode.EventMove, a.Controller, a, EgoReason.Effect);
        duel.EventBus.Raise(EgoEffectCode.EventMove, b.Controller, b, EgoReason.Effect);
        return true;
    }

    /// <summary>
    /// 按大师规则（MR1-3 / MR4 / MR5）计算从额外卡组特殊召唤时的可用怪兽区数量。
    /// </summary>
    public int CountFreeExtraDeckZones(int player, EgoCard? summonerCard = null, ISet<EgoCard>? ignoredCards = null)
    {
        EgoPlayerField self = duel.Players[player];
        EgoPlayerField opp = duel.Players[1 - player];
        bool hasEmz = (duel.Flags & EgoDuelFlags.EmZone) != 0;
        bool fsxToMmz = (duel.Flags & EgoDuelFlags.FsxMmZone) != 0;

        bool IsFree(EgoPlayerField f, int slot) =>
            f.MonsterZones[slot] is null || (ignoredCards is not null && ignoredCards.Contains(f.MonsterZones[slot]!));

        if (!hasEmz)
        {
            int count = 0;
            foreach (int slot in duel.Ruleset.MainMonsterSlots)
            {
                if (IsFree(self, slot))
                    count++;
            }
            return count;
        }

        // MR5 (DUEL_FSX_MMZONE)：融合/同调/超量怪兽不依赖 EMZ 或连接端，可直接入任意主怪兽区
        bool requiresEmzOrLink = summonerCard is null
            ? !fsxToMmz
            : (!fsxToMmz || summonerCard.IsType(CardType.Link) || (summonerCard.IsType(CardType.Pendulum) && summonerCard.IsFaceUp));

        if (!requiresEmzOrLink)
        {
            int count = 0;
            foreach (int slot in duel.Ruleset.MainMonsterSlots)
            {
                if (IsFree(self, slot))
                    count++;
            }
            return count;
        }

        // 检查是否可占用空白 EMZ（通常每方只能占 1 个 EMZ）
        bool selfOwnsLeftEmz = !IsFree(self, 5);
        bool selfOwnsRightEmz = !IsFree(self, 6);
        bool leftEmzFree = IsFree(self, 5) && IsFree(opp, 6);
        bool rightEmzFree = IsFree(self, 6) && IsFree(opp, 5);
        int freeSlots = (!selfOwnsLeftEmz && !selfOwnsRightEmz && (leftEmzFree || rightEmzFree)) ? 1 : 0;

        // 加上被连接箭指到的空白主怪兽区
        uint linkedMask = GetAllLinkedMainMonsterZoneMask(player);
        foreach (int slot in duel.Ruleset.MainMonsterSlots)
        {
            if ((linkedMask & (1U << slot)) != 0 && IsFree(self, slot))
                freeSlots++;
        }

        return freeSlots;
    }

    private static EgoResetFlags ComputeMoveResetFlags(
        CardLocation oldLocation,
        int oldController,
        CardLocation newLocation,
        int newController,
        CardPosition newPosition)
    {
        EgoResetFlags mask = EgoResetFlags.None;
        bool wasOnField = oldLocation is CardLocation.MonsterZone or CardLocation.SpellZone;
        bool nowOnField = newLocation is CardLocation.MonsterZone or CardLocation.SpellZone;

        if (wasOnField && !nowOnField)
            mask |= EgoResetFlags.LeaveField;
        if (!wasOnField && nowOnField)
            mask |= EgoResetFlags.ToField;
        if (wasOnField && nowOnField && oldLocation != newLocation)
            mask |= EgoResetFlags.MsChange;
        if (wasOnField && nowOnField && oldController != newController)
            mask |= EgoResetFlags.Control;
        if (nowOnField && (newPosition & CardPosition.FaceDown) != 0)
            mask |= EgoResetFlags.TurnSet;

        mask |= newLocation switch
        {
            CardLocation.Grave => EgoResetFlags.ToGrave,
            CardLocation.Hand => EgoResetFlags.ToHand,
            CardLocation.Deck or CardLocation.Extra => EgoResetFlags.ToDeck,
            CardLocation.Removed => EgoResetFlags.Remove,
            CardLocation.Overlay => EgoResetFlags.Overlay,
            _ => EgoResetFlags.None
        };

        return mask;
    }

    private void CollectFromLocations(int player, CardLocation locations, Func<EgoCard, bool>? filter, EgoGroup output)
    {
        if (locations == 0 || (uint)player > 1U)
            return;

        EgoPlayerField field = duel.Players[player];
        void AddIfMatch(EgoCard card)
        {
            if (filter is null || filter(card))
                output.AddCard(card);
        }

        if ((locations & CardLocation.Deck) != 0)
            foreach (EgoCard c in field.MainDeck) AddIfMatch(c);
        if ((locations & CardLocation.Hand) != 0)
            foreach (EgoCard c in field.Hand) AddIfMatch(c);
        if ((locations & CardLocation.MonsterZone) != 0)
            foreach (EgoCard c in field.EnumerateMonsters()) AddIfMatch(c);
        if ((locations & CardLocation.SpellZone) != 0)
            foreach (EgoCard c in field.EnumerateSpells()) AddIfMatch(c);
        else
        {
            if ((locations & CardLocation.FieldZone) != 0 && field.SpellZones[duel.Ruleset.FieldSpellSlot] is { } fz)
                AddIfMatch(fz);
            if ((locations & CardLocation.PendulumZone) != 0)
            {
                foreach (EgoCard sc in field.EnumerateSpells())
                {
                    if (sc.IsInPendulumZone)
                        AddIfMatch(sc);
                }
            }
        }
        if ((locations & CardLocation.Grave) != 0)
            foreach (EgoCard c in field.Grave) AddIfMatch(c);
        if ((locations & CardLocation.Removed) != 0)
            foreach (EgoCard c in field.Removed) AddIfMatch(c);
        if ((locations & CardLocation.Extra) != 0)
            foreach (EgoCard c in field.Extra) AddIfMatch(c);
        if ((locations & CardLocation.Overlay) != 0)
        {
            foreach (EgoCard m in field.EnumerateMonsters())
            {
                for (int i = 0; i < m.XyzMaterials.Count; i++)
                    AddIfMatch(m.XyzMaterials[i]);
            }
        }
    }

    private static int WriteSlotQuery(EgoCard? card, Span<byte> destination, uint queryFlag)
    {
        if (card is null)
        {
            BinaryPrimitives.WriteInt32LittleEndian(destination, EmptyQueryLength);
            return EmptyQueryLength;
        }
        return card.WriteQueryInfos(destination, queryFlag);
    }
}
