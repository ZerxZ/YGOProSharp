using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 托管微内核区域移动、超量叠放、装备解绑与抽卡洗牌执行器（Layer 2: Rules）。
/// 保证每次离场先执行快照并清理装备与超量素材，同时轮换 FieldId 使旧连锁取对象自动失效。
/// </summary>
internal sealed class ManagedBoardZoneService(ManagedDuelRulesEngine rules)
{
    public void MoveCard(
        ManagedCardInstance card,
        byte targetController,
        byte targetLocation,
        int targetSequence,
        byte targetPosition,
        uint reason)
    {
        ManagedCardLocation prev = card.SnapshotLocation();
        bool wasOnField = card.IsOnField;
        bool willBeOnField = (targetLocation & OcgConstants.LocationOnField) != 0;

        RemoveCardFromCurrentZone(card);

        if (wasOnField && !willBeOnField)
        {
            DetachOverlayAndEquipOnLeaveField(card);
            ResetCardEffectsOnLeaveField(card, targetLocation);
        }

        card.PreviousController = prev.Controller;
        card.PreviousLocation = prev.Location;
        card.PreviousSequence = prev.Sequence;
        card.PreviousPosition = prev.Position;
        card.Controller = targetController;
        card.Location = targetLocation;
        card.Position = targetPosition;
        card.CurrentReason = reason;

        if (prev.Controller != targetController || prev.Location != targetLocation)
        {
            card.FieldId = rules.State.AllocateFieldId();
            card.IsPubliclyRevealed = false;
        }

        PlaceCardIntoZone(card, targetController, targetLocation, targetSequence);
        rules.Emit(new CardMovedDomainEvent(card.PrintedCode, prev, card.SnapshotLocation(), reason));
    }

    public void OverlayCard(ManagedCardInstance host, ManagedCardInstance material, uint reason)
    {
        ManagedCardLocation prev = material.SnapshotLocation();
        if (material.IsOnField)
        {
            DetachOverlayAndEquipOnLeaveField(material);
            ResetCardEffectsOnLeaveField(material, OcgConstants.LocationOverlay);
        }

        RemoveCardFromCurrentZone(material);
        material.PreviousController = prev.Controller;
        material.PreviousLocation = prev.Location;
        material.PreviousSequence = prev.Sequence;
        material.PreviousPosition = prev.Position;
        material.Controller = host.Controller;
        material.Location = (byte)(host.Location | OcgConstants.LocationOverlay);
        material.Sequence = host.Sequence;
        material.Position = host.Position;
        material.CurrentReason = reason;
        material.FieldId = rules.State.AllocateFieldId();
        material.OverlayHost = host;
        host.OverlayMaterials.Add(material);

        rules.Emit(new CardMovedDomainEvent(material.PrintedCode, prev, material.SnapshotLocation(), reason));
    }

    public int DrawCards(byte team, int count, uint reason)
    {
        if (count <= 0 || rules.State.IsCompleted)
        {
            return 0;
        }

        ManagedPlayerState player = rules.State.Players[team];
        if (player.Deck.Count < count)
        {
            rules.DeclareWinner((byte)(1 - team), OcgConstants.WinReasonDeckOut);
            return 0;
        }

        var drawn = new List<(uint Code, byte Position)>(count);
        for (int i = 0; i < count; i++)
        {
            ManagedCardInstance top = player.Deck[^1];
            player.Deck.RemoveAt(player.Deck.Count - 1);

            top.PreviousController = top.Controller;
            top.PreviousLocation = top.Location;
            top.PreviousSequence = top.Sequence;
            top.PreviousPosition = top.Position;
            top.Controller = team;
            top.Location = OcgConstants.LocationHand;
            top.Position = OcgConstants.PosFaceDown;
            top.Sequence = player.Hand.Count;
            top.CurrentReason = reason;
            top.FieldId = rules.State.AllocateFieldId();
            player.Hand.Add(top);
            drawn.Add((top.PrintedCode, top.Position));
        }

        rules.Emit(new CardsDrawnDomainEvent(team, drawn));
        return drawn.Count;
    }

    public void ShuffleDeck(byte team)
    {
        List<ManagedCardInstance> deck = rules.State.Players[team].Deck;
        for (int i = 0; i < deck.Count - 1; i++)
        {
            int swapIndex = rules.State.Rng.NextInt(i, deck.Count - 1);
            (deck[i], deck[swapIndex]) = (deck[swapIndex], deck[i]);
        }

        rules.State.ReindexListSequences(deck);
        rules.Emit(new DeckShuffledDomainEvent(team));
    }

    public int DestroyCards(IReadOnlyList<ManagedCardInstance> cards, uint reason)
    {
        int destroyed = 0;
        foreach (ManagedCardInstance card in cards)
        {
            if (card.Location is OcgConstants.LocationGrave or OcgConstants.LocationRemoved or OcgConstants.LocationDeck)
            {
                continue;
            }

            MoveCard(card, card.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, reason | OcgConstants.ReasonDestroy);
            destroyed++;
        }

        return destroyed;
    }

    public int SendToGrave(IReadOnlyList<ManagedCardInstance> cards, uint reason)
    {
        int sent = 0;
        foreach (ManagedCardInstance card in cards)
        {
            if (card.Location == OcgConstants.LocationGrave)
            {
                continue;
            }

            MoveCard(card, card.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, reason);
            sent++;
        }

        return sent;
    }

    public int SpecialSummonCards(IReadOnlyList<ManagedCardInstance> cards, byte targetController, byte targetPosition, uint reason)
    {
        ManagedPlayerState ps = rules.State.Players[targetController];
        var summoned = new List<ManagedCardInstance>();
        byte effectivePos = targetPosition == 0 ? OcgConstants.PosFaceUpAttack : targetPosition;

        foreach (ManagedCardInstance card in cards)
        {
            if (!card.IsMonster) continue;
            int freeSlot = ps.FindFirstFreeMainMonsterZone();
            if (freeSlot < 0) break;

            card.TurnSummoned = rules.State.TurnNumber;
            MoveCard(card, targetController, OcgConstants.LocationMonsterZone, freeSlot, effectivePos, reason | OcgConstants.ReasonSpSummon);
            rules.Emit(new CardSpSummoningDomainEvent(card.PrintedCode, card.SnapshotLocation()));
            summoned.Add(card);
        }

        if (summoned.Count > 0)
        {
            rules.Emit(new CardSpSummonedDomainEvent());
            rules.RaiseEvent(OcgConstants.EventSpSummonSuccess, summoned, targetController, reason | OcgConstants.ReasonSpSummon, targetController);
        }

        return summoned.Count;
    }

    public void PlaceCardIntoZone(ManagedCardInstance card, byte controller, byte location, int sequence)
    {
        ManagedPlayerState ps = rules.State.Players[controller];
        switch (location)
        {
            case OcgConstants.LocationDeck:
                card.Sequence = ps.Deck.Count;
                ps.Deck.Add(card);
                break;
            case OcgConstants.LocationHand:
                card.Sequence = ps.Hand.Count;
                ps.Hand.Add(card);
                break;
            case OcgConstants.LocationMonsterZone:
                int mSeq = sequence >= 0 && sequence < ps.MonsterZones.Length && ps.MonsterZones[sequence] is null
                    ? sequence
                    : ps.FindFirstFreeMainMonsterZone();
                if (mSeq < 0) throw new InvalidOperationException("No available Monster Zone slot.");
                card.Sequence = mSeq;
                ps.MonsterZones[mSeq] = card;
                break;
            case OcgConstants.LocationSpellZone:
                int sSeq = sequence >= 0 && sequence < ps.SpellZones.Length && ps.SpellZones[sequence] is null
                    ? sequence
                    : ps.FindFirstFreeSpellZone();
                if (sSeq < 0) throw new InvalidOperationException("No available Spell/Trap Zone slot.");
                card.Sequence = sSeq;
                ps.SpellZones[sSeq] = card;
                break;
            case OcgConstants.LocationGrave:
                card.Sequence = ps.Grave.Count;
                ps.Grave.Add(card);
                break;
            case OcgConstants.LocationRemoved:
                card.Sequence = ps.Removed.Count;
                ps.Removed.Add(card);
                break;
            case OcgConstants.LocationExtra:
                card.Sequence = ps.Extra.Count;
                ps.Extra.Add(card);
                break;
        }
    }

    private void RemoveCardFromCurrentZone(ManagedCardInstance card)
    {
        if (card.Location == 0) return;

        ManagedPlayerState ps = rules.State.Players[card.Controller];
        switch (card.Location)
        {
            case OcgConstants.LocationDeck:
                ps.Deck.Remove(card);
                rules.State.ReindexListSequences(ps.Deck);
                break;
            case OcgConstants.LocationHand:
                ps.Hand.Remove(card);
                rules.State.ReindexListSequences(ps.Hand);
                break;
            case OcgConstants.LocationMonsterZone:
                if ((uint)card.Sequence < (uint)ps.MonsterZones.Length && ReferenceEquals(ps.MonsterZones[card.Sequence], card))
                    ps.MonsterZones[card.Sequence] = null;
                break;
            case OcgConstants.LocationSpellZone:
                if ((uint)card.Sequence < (uint)ps.SpellZones.Length && ReferenceEquals(ps.SpellZones[card.Sequence], card))
                    ps.SpellZones[card.Sequence] = null;
                break;
            case OcgConstants.LocationGrave:
                ps.Grave.Remove(card);
                rules.State.ReindexListSequences(ps.Grave);
                break;
            case OcgConstants.LocationRemoved:
                ps.Removed.Remove(card);
                rules.State.ReindexListSequences(ps.Removed);
                break;
            case OcgConstants.LocationExtra:
                ps.Extra.Remove(card);
                rules.State.ReindexListSequences(ps.Extra);
                break;
        }
    }

    private void DetachOverlayAndEquipOnLeaveField(ManagedCardInstance card)
    {
        if (card.OverlayMaterials.Count > 0)
        {
            ManagedCardInstance[] mats = [.. card.OverlayMaterials];
            card.OverlayMaterials.Clear();
            foreach (ManagedCardInstance mat in mats)
            {
                mat.OverlayHost = null;
                MoveCard(mat, mat.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, OcgConstants.ReasonRule);
            }
        }

        if (card.EquippedCards.Count > 0)
        {
            ManagedCardInstance[] equips = [.. card.EquippedCards];
            card.EquippedCards.Clear();
            foreach (ManagedCardInstance eq in equips)
            {
                eq.EquipTarget = null;
                MoveCard(eq, eq.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, OcgConstants.ReasonRule | OcgConstants.ReasonDestroy);
            }
        }

        if (card.EquipTarget is ManagedCardInstance target)
        {
            target.EquippedCards.Remove(card);
            card.EquipTarget = null;
        }
    }

    private static void ResetCardEffectsOnLeaveField(ManagedCardInstance card, byte destination)
    {
        for (int i = card.Effects.Count - 1; i >= 0; i--)
        {
            uint flags = card.Effects[i].ResetFlags;
            bool shouldReset = (flags & (OcgConstants.ResetEvent | OcgConstants.ResetLeave | OcgConstants.ResetStandard)) != 0
                || (destination == OcgConstants.LocationGrave && (flags & OcgConstants.ResetToGrave) != 0);
            if (shouldReset)
            {
                card.Effects.RemoveAt(i);
            }
        }
    }
}
