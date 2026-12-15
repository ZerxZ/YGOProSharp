namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (cardData.Attack <= 1000)
                return CardPosition.FaceUpDefence;
            if (Util.IsTurn1OrMain2() && cardData.Attack <= 2500)
                return CardPosition.FaceUpDefence;
        }
        return 0;
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (location == CardLocation.MonsterZone)
        {
            if (cardId == CardId.SalamangreatAlmiraj)
            {
                return available & Zones.ExtraMonsterZones;
            }
            if (cardId == CardId.TGHyperLibrarian && Bot.GetMonsterCount() >= 3)
            {
                return available & Zones.ExtraMonsterZones;
            }
            return available & Zones.MainMonsterZones & ~Bot.GetLinkedZones() & ~(Zones.z2 + Zones.z4); // preserve place for arboria
        }
        return 0;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.Destroy && Duel.GetCurrentChainCard() is { Controller: 0 } chainCard &&
            chainCard.IsCode(CardId.TGWonderMagician))
        {
            var target = SelectWonderMagicianTarget(cards);
            if (target != null)
                return Util.CheckSelectCount([target], cards, min, max);
        }

        if (max == 1)
        {
            ClientCard selected = hint switch
            {
                HintMsg.AddToHand => SelectSearchTarget(cards),
                HintMsg.SpSummon => cards.FirstOrDefault(c => c.IsCode(CardId.DestinyHeroDestroyPhoenixEnforcer)),
                HintMsg.Destroy => SelectPhoenixDestruction(cards),
                _ => null
            };
            if (selected != null)
                return [selected];
        }
        if (hint == HintMsg.LinkMaterial && cancelable && min == 0)
            return [];
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard SelectWonderMagicianTarget(IList<ClientCard> cards)
    {
        var priority = Util.GetProblematicEnemySpell();
        if (priority != null && cards.Contains(priority))
            return priority;
        return Enemy.GetSpells().FirstOrDefault(c => cards.Contains(c) && IsWonderMagicianTarget(c)) ??
            cards.FirstOrDefault(c => c.Controller == 1) ?? cards.FirstOrDefault();
    }

    private ClientCard SelectSearchTarget(IList<ClientCard> cards)
    {
        // 两组内保留询问顺序，先取展开点，再补手中缺少的手坑。
        var starter = cards.FirstOrDefault(c => c.IsCode(CardId.CrusadiaArboria, CardId.NemesesCorridor));
        return starter ?? cards.FirstOrDefault(c =>
            c.IsCode(CardId.MaxxC) && !Bot.HasInHand(CardId.MaxxC) ||
            c.IsCode(CardId.AshBlossomJoyousSpring) && !Bot.HasInHand(CardId.AshBlossomJoyousSpring) ||
            c.IsCode(CardId.EffectVeiler) && !Bot.HasInHand(CardId.EffectVeiler));
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Count == 2 && options[0] == Util.GetStringId(CardId.CupidPitch, 1))
            return 0;
        else return base.OnSelectOption(options);
    }
}
