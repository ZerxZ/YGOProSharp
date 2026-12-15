using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>双打时，在执行卡组回调前排除会误伤共享场面或浪费无效的可选动作。</summary>
internal static class TagTeamPolicy
{
    internal static bool RisksField(Duel duel, ExecutorType type, ClientCard card, int description)
    {
        if (type is not (ExecutorType.Activate or ExecutorType.SpellSet))
            return false;

        var field = duel.Fields[0];
        if (card.HasType(CardType.Field) && card.Location != CardLocation.SpellZone
            && field.GetFieldSpellCard() is { } current && current != card
            && (TagCardSelection.Protected(current) || !current.IsDisabled()))
            return true;
        if (type != ExecutorType.Activate)
            return false;

        if (TagInterruptions.Redundant(duel, card.Id))
            return true;

        // 区分同卡的不同效果，例如坏兽安眠的墓地检索、天霆号的补充素材。
        bool primary = description != unchecked(card.Id * 16 + 1);
        return card.Id switch
        {
            Id.DarkHole or Id.TorrentialTribute => field.MonsterZone.Any(c => c != null),
            Id.InterruptedKaijuSlumber => card.Location != CardLocation.Grave
                && field.MonsterZone.Any(c => c != null),
            Id.NibiruThePrimalBeing => card.Location == CardLocation.Hand
                && field.MonsterZone.Any(c => TagCardSelection.Protected(c) && c.IsFaceup()),
            Id.MysticalSpaceTyphoon or Id.TwinTwisters or Id.CosmicCyclone or Id.GalaxyCyclone
                => field.SpellZone.Any(c => c != null && c != card)
                    && !duel.Fields[1].SpellZone.Any(c => c != null),
            Id.HeavyStorm => field.SpellZone.Any(c => c != null && c != card),
            Id.BlackRoseDragon or Id.JudgmentDragon or Id.EvilswarmExcitonKnight
                => primary && card.Location == CardLocation.MonsterZone
                    && (field.MonsterZone.Any(c => c != null && c != card)
                        || card.Id == Id.BlackRoseDragon && TagCardSelection.Protected(card)
                        || field.SpellZone.Any(c => c != null)),
            Id.DivineArsenalAAZEUS_SkyThunder => primary && card.Location == CardLocation.MonsterZone
                && (field.MonsterZone.Any(c => c != card && TagCardSelection.Protected(c))
                    || field.SpellZone.Any(TagCardSelection.Protected)),
            _ => false
        };
    }

    internal static IEnumerable<int> SafeEffects(Duel duel, IList<ClientCard> cards, IList<int> descriptions)
    {
        for (int i = 0; i < cards.Count; i++)
            if (!RisksField(duel, ExecutorType.Activate, cards[i], descriptions[i]))
                yield return i;
    }
}
