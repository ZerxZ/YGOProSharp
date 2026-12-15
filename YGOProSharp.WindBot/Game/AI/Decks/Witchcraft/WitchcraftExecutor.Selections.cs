namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // overwrite OnSelectCard to act normally in SelectUnselect
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.Destroy && Duel.GetCurrentChainCard() is { Controller: 0 } source && source.IsCode(CardId.TGWonderMagician))
        {
            var spells = Enemy.SpellZone.GetMatchingCards(cards.Contains).OrderByDescending(c => c.IsFloodgate())
                .ThenByDescending(c => c.IsFaceup()).ToList();
            return Util.CheckSelectCount(spells, cards, min, max);
        }

        // 守护神回收魔法与薇儿展示手牌都从末尾取满允许的张数。
        if (hint == HintMsg.Confirm || (hint == HintMsg.AddToHand
            && cards.All(c => c.HasSetcode(Witchcraft_setcode) && c.Location == CardLocation.Removed && c.IsSpell())))
            return cards.Reverse().Take(max).ToList();

        if (hint == HintMsg.SpSummon && CheckShouldNoMoreSpSummon(CardLocation.Deck)
            && ChooseFinalWitchcrafter(cards) is { } target) return [target];
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard ChooseFinalWitchcrafter(IList<ClientCard> cards)
    {
        // 有不同等级可选时才按终端怪兽排序，避免接管固定等级的特殊召唤。
        if (!cards.All(c => c is { Controller: 0, Location: CardLocation.Deck } && c.HasSetcode(Witchcraft_setcode))
            || cards.Select(c => c.Level).Distinct().Count() <= 1) return null;

        var verre = cards.LastOrDefault(c => c.Id == CardId.MadameVerre);
        int power = Util.GetBestAttack(Bot) + CheckPlusAttackforMadameVerre(true, true, true);
        if (CheckProblematicCards() != null && !Util.IsAllEnemyBetterThanValue(power, true)
            && !Bot.HasInMonstersZone(CardId.MadameVerre) && verre != null) return verre;
        return cards.LastOrDefault(c => c.Id == CardId.Haine) ?? verre ?? cards.LastOrDefault(c => c.Id == CardId.GolemAruru);
    }

    // position select
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard Data = CardDatabase.Get(cardId);
        if (Data == null)
        {
            return base.OnSelectPosition(cardId, positions);
        }
        if (!Enemy.HasInMonstersZone(_CardId.BlueEyesChaosMAXDragon)
            && (Duel.Player == 1 && (cardId == CardId.MadameVerre ||
            Util.GetOneEnemyBetterThanValue(Data.Attack + 1) != null))
            || cardId == _CardId.MaxxC || cardId == _CardId.AshBlossom)
        {
            return CardPosition.FaceUpDefence;
        }
        if (cardId == CardId.MadameVerre && Util.IsTurn1OrMain2())
        {
            return CardPosition.FaceUpDefence;
        }
        return base.OnSelectPosition(cardId, positions);
    }
}
