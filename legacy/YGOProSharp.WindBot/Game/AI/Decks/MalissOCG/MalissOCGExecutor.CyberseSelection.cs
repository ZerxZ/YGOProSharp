namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private IList<ClientCard> SelectCyberseCard(CardSelectionPrompt prompt) => prompt.Hint switch
    {
        HintMsg.Remove => SelectFirstGroup(prompt,
            c => c.Location == CardLocation.Grave && Count.CheckCard(c.Id) && Count.CheckCardRemoved(c.Id) && c.HasSetcode(SetCode.Maliss),
            c => c.Location == CardLocation.Grave),
        HintMsg.SpSummon => SelectFirstGroup(prompt, c => c.HasSetcode(SetCode.Maliss)),
        HintMsg.Target => SelectFirstGroup(prompt, c => c.IsCode(CardId.Haggard_Lizardose)),
        _ => null
    };

    private IList<ClientCard> SelectAggregatorTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(i => i.Controller == 1 && Count.CheckActivateOppo(i.Id)))
            return Util.CheckSelectCount(cards.Where(i => i.Controller == 1 && Count.CheckActivateOppo(i.Id)).ToList(), cards, min, max);
        return Util.CheckSelectCount(cards.Where(i => i.Controller == 1).ToList(), cards, min, max);
    }

    private bool HasDarkfluidTarget() =>
        Enemy.GetMonsters().Any(c => !c.IsShouldNotBeTarget() && c.IsFaceup())
        || Enemy.GetSpells().Any(c => !c.IsShouldNotBeTarget() && c.HasType(CardType.Field | CardType.Continuous | CardType.Equip));

    private IList<ClientCard> SelectDarkfluidCost(CardSelectionPrompt prompt)
    {
        if (Duel.Player == 1 && HasDarkfluidTarget()
            && SelectFirstGroup(prompt, c => c.IsCode(CardId.Mereologic_Aggregator)) is { } target)
            return target;
        var (cards, min, max, _, _) = prompt;
        return SelectFirstGroup(prompt, c => c.IsCode(CardId.Cyberse_Desavewurm))
            ?? Util.CheckSelectCount(cards.Where(c => c.Location == CardLocation.Deck).ToList(), cards, min, max);
    }

    private IList<ClientCard> SelectAlliedCodeTalkerCard(CardSelectionPrompt prompt)
    {
        var (cards, _, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
        {
            if (cards.Any(i => !i.IsCode(CardId.Maliss_White_Binder)))
                return Util.CheckSelectCount(cards.Where(i => !i.IsCode(CardId.Maliss_White_Binder)).ToList(), cards, max, max);
            return base.OnSelectCard(cards, max, max, hint, false);
        }
        else if (hint == HintMsg.Release)
        {
            if (cards.Any(i => i.LinkCount < 4))
                return Util.CheckSelectCount(cards.Where(i => i.LinkCount < 4).ToList(), cards, max, max);
        }
        return null;
    }
}
