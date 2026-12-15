namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private IList<ClientCard> SelectUndergroundBanish(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        bool canSummon = Count.CheckSummon();
        int[] priority = [CardId.Maliss_Dormouse, CardId.Maliss_White_Rabbit, CardId.Maliss_March_Hare, CardId.Maliss_Chessy_Cat];
        foreach (int id in priority)
        {
            if (!cards.Any(c => c.Id == id && c.Location == CardLocation.Deck)) continue;
            if (id == CardId.Maliss_March_Hare)
            {
                if (Check_Maliss_March_Hare(CardLocation.Removed) && Count.CheckCard(id))
                    return SelectFirstGroup(prompt, c => c.Id == id);
                continue;
            }
            if (canSummon && Bot.HasInHand(id)) continue;
            if (!Count.CheckCardRemoved(id)) continue;
            if (id == CardId.Maliss_Dormouse && !Check_Maliss_Dormouse()) continue;
            if (id == CardId.Maliss_White_Rabbit && !Check_Maliss_White_Rabbit()) continue;

            // 通召尚可用时，只除外卡组中的同名卡。
            return SelectFirstGroup(prompt, c => c.Id == id && (!canSummon || c.Location == CardLocation.Deck));
        }
        return Util.CheckSelectCount(cards.Where(c => c.Location == CardLocation.Deck).ToList(), cards, min, max);
    }

    private IList<ClientCard> SelectStarterBanish(CardSelectionPrompt prompt, int sourceId)
    {
        var cards = prompt.Cards;
        bool canSummon = Count.CheckSummon();
        bool Available(int id) => cards.Any(c => c.Id == id) && (!canSummon || !Bot.HasInHand(id)) && Count.CheckCardRemoved(id);

        if (sourceId == CardId.Gold_Sarcophagus && Available(CardId.Maliss_Dormouse) && Check_Maliss_Dormouse())
            return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_Dormouse);
        if (Available(CardId.Maliss_White_Rabbit) && Check_Maliss_White_Rabbit())
            return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_White_Rabbit);
        if (Available(CardId.Maliss_Chessy_Cat) && Check_Maliss_Chessy_Cat(cards.FirstOrDefault(c => c.IsCode(CardId.Maliss_Chessy_Cat))))
            return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_Chessy_Cat);
        if (Check_Maliss_March_Hare(CardLocation.Removed))
            return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_March_Hare);
        return null;
    }

    private IList<ClientCard> SelectChessyCatCost(CardSelectionPrompt prompt)
    {
        if (CanUseShifterBanish())
        {
            bool IsAvailableMonster(ClientCard c) =>
                c.HasSetcode(SetCode.Maliss) && c.HasType(CardType.Monster) && Count.CheckCardRemoved(c.Id);

            if (!Bot.Graveyard.Any(c => c.HasSetcode(SetCode.Maliss)) && !Bot.Hand.Any(IsAvailableMonster)
                && SelectFirstGroup(prompt, c => c.IsCode(CardId.Maliss_March_Hare)) is { } hare)
                return hare;
            var monster = SelectFirstGroup(prompt,
                c => IsAvailableMonster(c) && Count.CheckCard(c.Id) && !c.IsCode(CardId.Maliss_March_Hare),
                c => IsAvailableMonster(c) && !c.IsCode(CardId.Maliss_March_Hare),
                IsAvailableMonster);
            if (monster != null) return monster;
        }

        if (Check_Maliss_in_the_Mirror(CardLocation.Grave)
            && SelectFirstGroup(prompt, c => Count.CheckCardRemoved(c.Id) && c.IsCode(CardId.Maliss_in_the_Mirror)) is { } mirror)
            return mirror;
        return SelectFirstGroup(prompt, c => Count.CheckCardRemoved(c.Id));
    }

    private IList<ClientCard> SelectMarchHareCard(CardSelectionPrompt prompt)
    {
        if (prompt.Hint == HintMsg.AddToHand)
            return SelectFirstGroup(prompt,
                c => Count.CheckCard(c.Id) && c.IsCode(CardId.Maliss_March_Hare),
                c => Count.CheckCard(c.Id) && !c.HasType(CardType.Link),
                c => !c.HasType(CardType.Link));

        if (prompt.Hint != HintMsg.Remove) return null;
        if (Duel.Player == 1)
        {
            // 对方回合我方主怪兽区拥挤时优先除外魔法，否则尝试触发连接怪兽。
            var preferred = Bot.GetMonstersInMainZone().Count > 3
                ? SelectFirstGroup(prompt,
                    c => c.Location == CardLocation.Grave && c.HasType(CardType.Spell),
                    c => c.Location == CardLocation.Grave && !c.HasType(CardType.Link))
                : SelectFirstGroup(prompt,
                    c => c.Location == CardLocation.Grave && Count.CheckCardRemoved(c.Id) && c.HasType(CardType.Link));
            if (preferred != null) return preferred;
        }
        return SelectFirstGroup(prompt,
            c => c.Location == CardLocation.Grave && Count.CheckCardRemoved(c.Id) && !c.HasType(CardType.Trap),
            c => c.Location == CardLocation.Grave && !c.HasType(CardType.Trap),
            c => Count.CheckCardRemoved(c.Id) && !c.HasType(CardType.Trap));
    }
}
