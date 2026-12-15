using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace WindBot.Game;

/// <summary>将协议候选和本地卡片投影到当前席位。隐藏信息不能从旧对象补回。</summary>
internal sealed class BotPerspective(Duel duel, INamedCardRepository cards)
{
    internal BotObservation Observe(BotChainWindow? chain = null, BotCardSelection? selection = null)
    {
        var self = duel.Fields[0];
        var opponent = duel.Fields[1];
        return new(duel.Turn, duel.Phase, self.LifePoints, opponent.LifePoints,
            [.. self.Hand.Where(c => c is { Id: > 0 }).Select(c => c.Id)], opponent.Hand.Count,
            Monsters(self), Monsters(opponent))
        {
            IsMyTurn = duel.Player == 0,
            SpellsAndTraps = [.. self.SpellZone.Where(card => card != null).Select(card => card.Id)],
            Graveyard = [.. self.Graveyard.Where(card => card is { Id: > 0 }).Select(card => card.Id)],
            OpponentSpellCount = opponent.SpellZone.Count(card => card != null),
            OpponentSetSpellCount = opponent.SpellZone.Count(card => card?.IsFacedown() == true),
            OpponentActiveSpells = [.. opponent.SpellZone
                .Where(card => card is { Id: > 0 } && card.IsFaceup() && !card.IsDisabled()).Select(card => card.Id)],
            RemainingDeck = self.SnapshotDeckCounts(),
            Chain = chain,
            Selection = selection
        };
    }

    private static ImmutableArray<BotMonster> Monsters(ClientField field) =>
        [.. field.MonsterZone.Where(card => card != null).Select(Monster)];

    internal static BotMonster Monster(ClientCard card) => card.IsFaceup()
        ? new BotMonster(card.Id > 0 ? card.Id : null, card.HasAttack ? card.Attack : null,
            card.HasDefense ? card.Defense : null, (CardPosition)card.Position)
            { IsDisabled = card.IsDisabled(), Slot = card.Sequence }
        : new BotMonster(null, null, null, (CardPosition)card.Position);

    internal static BotAction Describe(ClientCard card, BotActionKind kind, int? description = null, bool direct = false)
    {
        bool visible = card.Location != CardLocation.Deck &&
            (card.Controller == 0 || (card.IsFaceup() && card.Location is CardLocation.MonsterZone or CardLocation.SpellZone));
        if (!visible)
            return new(kind);
        int? attack = card.Location == CardLocation.MonsterZone
            ? (card.HasAttack ? card.Attack : null) : card.Data?.Attack;
        return new(kind, card.Id, attack, description, direct)
        {
            Location = card.Location,
            MonsterSlot = kind is BotActionKind.Activate or BotActionKind.Chain or BotActionKind.Attack
                && card.Controller == 0 && card.Location == CardLocation.MonsterZone ? card.Sequence : null,
            IsOpponent = card.Controller != 0
        };
    }

    internal BotAction Chain(ClassicChainEffect effect)
    {
        int side = duel.GetLocalPlayer(effect.Controller);
        var card = effect.Location == CardLocation.MonsterZone ? duel.GetCard(side, effect.Location, effect.Sequence) : null;
        bool faceUp = ((CardPosition)effect.SubSequence & CardPosition.FaceUp) != 0;
        bool visible = effect.Location != CardLocation.Deck && (side == 0 || effect.Location == CardLocation.Grave
            || faceUp && effect.Location is CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Removed);
        return PromptCard(BotActionKind.Chain, side, effect.Location, effect.Code, visible, card, effect.Description)
            with { IsForced = effect.Forced, MonsterSlot = side == 0 && effect.Location == CardLocation.MonsterZone
                ? effect.Sequence : null };
    }

    internal static bool IsSelectionVisible(int side, CardLocation location, bool faceUp) =>
        side == 0 || location == CardLocation.Grave || (location & CardLocation.Overlay) != 0
        || faceUp && location is CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Removed or CardLocation.Extra;

    internal BotAction SelectCard(ClassicCardCandidate entry)
    {
        int side = duel.GetLocalPlayer(entry.Controller);
        var loc = entry.Location;
        bool faceUp = ((CardPosition)entry.Parameter & CardPosition.FaceUp) != 0;
        bool visible = IsSelectionVisible(side, loc, faceUp);
        var card = loc == CardLocation.MonsterZone ? duel.GetCard(side, loc, entry.Sequence) : null;
        return PromptCard(BotActionKind.SelectCard, side, loc, entry.Code, visible, card);
    }

    private BotAction PromptCard(BotActionKind kind, int side, CardLocation location, int code,
        bool visible, ClientCard card, int? description = null)
    {
        var action = new BotAction(kind) { Location = location, IsOpponent = side != 0 };
        if (!visible || code <= 0)
            return action;
        int? attack = location == CardLocation.MonsterZone && card?.Id == code
            ? card.Attack : cards.TryGetCard(code, out var data) ? data.Attack : null;
        return action with { CardCode = code, Attack = attack, Description = description };
    }
}
