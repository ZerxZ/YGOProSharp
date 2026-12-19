namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// override for exosister's transform
    /// </summary>
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (SelectTransform(prompt) is { } target) return [target];
        if (hint == HintMsg.Remove && min == max && Util.ChainContainsCard(_CardId.EvenlyMatched) && Util.ChainContainPlayer(1)
            && Bot.GetMonsterCount() + Bot.GetSpellCount() - Enemy.GetMonsterCount() - Enemy.GetSpellCount() == min)
            return SelectEvenlyMatchedCosts(prompt);

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard SelectTransform(CardSelectionPrompt prompt)
    {
        if (transformDestList.Count == 0 || prompt is not { Min: 1, Max: 1 }) return null;
        bool transform = prompt.Hint switch
        {
            HintMsg.SpSummon => prompt.Cards.All(c => c.Location == CardLocation.Extra && c.Rank == 4 && c.HasSetcode(SetcodeExosister)),
            HintMsg.ToDeck => prompt.Cards.All(c => c.Location == CardLocation.Overlay),
            _ => false
        };
        if (!transform) return null;

        // 连锁中可能预定了多个变身对象，只消耗这次实际选中的一个。
        for (int i = 0; i < transformDestList.Count; ++i)
        {
            var card = prompt.Cards.FirstOrDefault(c => c.IsCode(transformDestList[i]));
            if (card == null) continue;
            transformDestList.RemoveAt(i);
            spSummonThisTurn.Add(card);
            return card;
        }
        return null;
    }

    private IList<ClientCard> SelectEvenlyMatchedCosts(CardSelectionPrompt prompt)
    {
        var remaining = Bot.GetMonsters().Concat(Bot.GetSpells()).Where(prompt.Cards.Contains).ToList();
        List<ClientCard> keep = [];
        void Reserve(Predicate<ClientCard> filter, bool byAttack = false)
        {
            var group = remaining.FindAll(filter);
            remaining.RemoveAll(filter);
            if (byAttack)
            {
                group.Sort(CardContainer.CompareCardAttack);
                group.Reverse();
            }
            keep.AddRange(group);
        }

        Reserve(c => c.IsCode(CardId.ExosistersMagnifica));
        if (!mikailisEffect1Activated)
            Reserve(c => spSummonThisTurn.Contains(c) && c.IsCode(CardId.ExosisterMikailis) && c.IsFaceup());
        if (!gibrineEffect1Activated)
            Reserve(c => spSummonThisTurn.Contains(c) && c.IsCode(CardId.ExosisterGibrine) && c.IsFaceup());
        if (!oncePerTurnEffectActivatedList.Contains(CardId.ExosisterVadis))
            Reserve(c => c.IsCode(CardId.ExosisterVadis) && c.IsFacedown());
        Reserve(c => c.IsMonster() && c.HasType(CardType.Xyz), byAttack: true);
        Reserve(c => c.IsMonster(), byAttack: true);
        keep.AddRange(Util.ShuffleList(remaining.Where(c => c.IsFacedown()).ToList()));
        keep.Reverse();
        return Util.CheckSelectCount(keep, prompt.Cards, prompt.Min, prompt.Max);
    }
}
