namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool CanUseShifterBanish() =>
        !Count.CheckCard(CardId.Dimension_Shifter) && Count.CheckCard(CardId.Artifact_Lancea);

    private bool ShouldSearchMirror()
    {
        if (!Count.CheckCard(CardId.Maliss_in_the_Mirror) || !Check_Maliss_in_the_Mirror(CardLocation.Removed))
            return false;
        bool cat = Count.CheckCard(CardId.Maliss_Chessy_Cat) && (Bot.HasInMonstersZone(CardId.Maliss_Chessy_Cat)
            || Bot.HasInHand(CardId.Maliss_Chessy_Cat) && Count.CheckSummon());
        bool hare = Bot.HasInHand(CardId.Maliss_March_Hare) && Count.CheckCard(CardId.Maliss_March_Hare);
        return (cat || hare) && Bot.Graveyard.Concat(Bot.GetSpells()).Concat(Bot.Hand).Any(c => c.HasType(CardType.Trap));
    }

    private IList<ClientCard> SelectRedRansomCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.AddToHand)
        {
            bool mirror = CanUseShifterBanish() || cards.Any(c => c.IsCode(CardId.Maliss_in_the_Mirror)) && ShouldSearchMirror();
            int id = mirror ? CardId.Maliss_in_the_Mirror : CardId.Maliss_in_Underground;
            return Util.CheckSelectCount(cards.Where(c => c.IsCode(id)).ToList(), cards, min, max);
        }
        if (hint != HintMsg.Remove) return null;
        if (CanUseShifterBanish())
        {
            var selected = SelectFirstGroup(prompt,
                c => c.Id == CardId.Maliss_Chessy_Cat && Count.CheckCardRemoved(c.Id),
                c => !c.IsCode(CardId.Maliss_Chessy_Cat) && Count.CheckCardRemoved(c.Id) && c.HasSetcode(SetCode.Maliss));
            if (selected != null) return selected;
        }

        if (Check_Maliss_March_Hare(CardLocation.Removed)
            && SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_March_Hare) is { } hare)
            return hare;
        if (Count.CheckCardRemoved(CardId.Maliss_Dormouse) && Check_Maliss_Dormouse()
            && SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_Dormouse) is { } mouse)
            return mouse;
        if (Count.CheckCardRemoved(CardId.Maliss_White_Rabbit) && Check_Maliss_White_Rabbit()
            && SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_White_Rabbit) is { } rabbit)
            return rabbit;

        var cat = cards.FirstOrDefault(c => c.IsCode(CardId.Maliss_Chessy_Cat));
        if (cat != null && Count.CheckCardRemoved(CardId.Maliss_Chessy_Cat) && Check_Maliss_Chessy_Cat(cat))
            return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_Chessy_Cat);
        return null;
    }

    private IList<ClientCard> SelectWhiteBinderCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.Set)
            return SelectFirstGroup(prompt, c => c.IsCode(CardId.Maliss_GWC_06));
        if (hint != HintMsg.Remove) return null;

        List<ClientCard> result = [];
        if (Bot.GetMonstersInMainZone().Count < 5 && Count.CheckCard(CardId.Allied_Code_Talker_Ignister))
        {
            var available = cards.Where(c => c.Controller == 0 && c.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(c.Id)).ToList();
            result.AddRange(available.Where(c => c.HasType(CardType.Link)));
            if (Duel.Player == 1)
                result.AddRange(available.Where(c => c.IsCode(CardId.Maliss_White_Rabbit)));
            result.AddRange(available.Where(c => c.HasType(CardType.Monster)));
            result.AddRange(available.Where(c => c.HasType(CardType.Spell)));
        }
        result.AddRange(cards.Where(c => c.Controller == 1));
        result.AddRange(cards.Where(c => TrashCards(c.Id, CardLocation.Grave)));
        result.AddRange(cards.Where(c => !c.HasSetcode(SetCode.Maliss) && !c.HasType(CardType.Trap)));
        result.AddRange(cards.Where(c => !c.HasSetcode(SetCode.Maliss) && c.HasType(CardType.Trap)));
        if (result.Count > 0 && max > 0)
            return Util.CheckSelectCount(result.Take(max).ToList(), cards, min, max);
        if (cards.Any(c => TrashCards(c.Id, CardLocation.Grave)))
            return Util.CheckSelectCount(cards.Where(c => TrashCards(c.Id, CardLocation.Grave)).ToList(), cards, min, min);
        return Util.CheckSelectCount(cards, cards, min, min);
    }
}
