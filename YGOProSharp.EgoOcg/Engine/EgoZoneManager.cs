using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

/// <summary>
/// 区域与场面管理器：统一管理卡片移动、槽位分配、离场重置、按区域筛选以及标准 <c>QUERY_*</c> 字节兼容查询。
/// </summary>
internal sealed class EgoZoneManager(EgoDuel duel)
{
    private const int EmptyQueryLength = 4;

    public int FindFirstFreeMonsterZone(int player) =>
        duel.Players[player].FindFirstFreeMonsterZone(duel.Ruleset.MainMonsterSlots.AsSpan());

    public int FindFirstFreeSpellZone(int player, bool isFieldSpell) =>
        duel.Players[player].FindFirstFreeSpellZone(isFieldSpell, duel.Ruleset.MainSpellSlots.AsSpan(), duel.Ruleset.FieldSpellSlot);

    public void MoveCard(EgoCard card, int newController, CardLocation newLocation, int newSequence, CardPosition newPosition, EgoReason reason)
    {
        uint prevInfoLoc = card.GetInfoLocation();
        bool leftField = card.IsOnField && newLocation is not (CardLocation.MonsterZone or CardLocation.SpellZone);

        RemoveCardFromCurrentLocation(card);

        card.PreviousController = card.Controller;
        card.PreviousLocation = card.Location;
        card.PreviousSequence = card.Sequence;
        card.PreviousPosition = card.Position;
        card.Reason = reason;

        if (leftField)
        {
            card.RemoveResetEffects(EgoResetFlags.LeaveField | EgoResetFlags.Standard);
            card.Counters.Clear();
        }

        PlaceCardInternal(card, newController, newLocation, newSequence, newPosition);
        duel.EmitEvent(new EgoCardMovedEvent(card, prevInfoLoc, card.GetInfoLocation(), reason));
    }

    public void RemoveCardFromCurrentLocation(EgoCard card)
    {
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

        List<EgoCard>? list = field.GetCardList(card.Location);
        if (list is not null && list.Remove(card))
            field.ReindexList(card.Location);
    }

    public void PlaceCardInternal(EgoCard card, int controller, CardLocation location, int sequence, CardPosition position)
    {
        EgoPlayerField field = duel.Players[controller];
        card.Controller = controller;
        card.Location = location;
        card.Position = position;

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
            card.Sequence = list.Count;
            list.Add(card);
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

            destination[offset++] = (byte)Math.Min(255, field.MainDeck.Count);
            destination[offset++] = (byte)Math.Min(255, field.Hand.Count);
            destination[offset++] = (byte)Math.Min(255, field.Grave.Count);
            destination[offset++] = (byte)Math.Min(255, field.Removed.Count);
            destination[offset++] = (byte)Math.Min(255, field.Extra.Count);
            destination[offset++] = 0; // extra_p_count
        }

        IReadOnlyList<EgoChainLink> chain = duel.CurrentChain;
        destination[offset++] = (byte)chain.Count;
        for (int i = 0; i < chain.Count; i++)
        {
            EgoChainLink link = chain[i];
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Handler.Code);
            offset += 4;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Handler.GetInfoLocation());
            offset += 4;
            destination[offset++] = (byte)link.TriggerPlayer;
            destination[offset++] = (byte)link.Handler.Location;
            destination[offset++] = (byte)link.Handler.Sequence;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, 4), link.Effect.Description);
            offset += 4;
        }

        return offset;
    }

    private void CollectFromLocations(int player, CardLocation locations, Func<EgoCard, bool>? filter, EgoGroup output)
    {
        if (locations == 0)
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
        if ((locations & CardLocation.Grave) != 0)
            foreach (EgoCard c in field.Grave) AddIfMatch(c);
        if ((locations & CardLocation.Removed) != 0)
            foreach (EgoCard c in field.Removed) AddIfMatch(c);
        if ((locations & CardLocation.Extra) != 0)
            foreach (EgoCard c in field.Extra) AddIfMatch(c);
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
