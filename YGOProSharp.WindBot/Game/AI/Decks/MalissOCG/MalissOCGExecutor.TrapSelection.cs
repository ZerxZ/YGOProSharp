namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private IList<ClientCard> SelectTrapCard(CardSelectionPrompt prompt, int trapId)
    {
        var (cards, _, _, hint, _) = prompt;
        bool isMtp = trapId == CardId.Maliss_MTP_07;
        if (hint == HintMsg.Remove)
        {
            if (isMtp && cards.Any(c => c.Controller == 1))
                return SelectFirstGroup(prompt, c => c.Controller == 1);
            // 魔陷的除外代价需要先检查码丽丝是否可用，再按原始候选中的连接怪兽优先级取卡。
            bool Available(ClientCard c) => Count.CheckCardRemoved(c.Id) && c.HasSetcode(SetCode.Maliss);
            if (cards.Any(c => Available(c) && c.HasType(CardType.Link)))
                return SelectFirstGroup(prompt, c => Count.CheckCardRemoved(c.Id) && c.HasType(CardType.Link));
            if (cards.Any(Available))
                return SelectFirstGroup(prompt, c => Count.CheckCardRemoved(c.Id));
            return null;
        }

        if (isMtp && hint == HintMsg.AddToHand)
        {
            if (Duel.Player == 1 && Count.CheckCard(CardId.Maliss_March_Hare) && Check_Maliss_March_Hare(CardLocation.Hand)
                && cards.Any(c => c.Id == CardId.Maliss_March_Hare))
                return SelectFirstGroup(prompt, c => c.Id == CardId.Maliss_March_Hare);
        }
        else if (!isMtp && hint == HintMsg.SpSummon)
        {
            if (CanUseShifterBanish())
            {
                var preferred = SelectFirstGroup(prompt,
                    c => c.Id == CardId.Maliss_Dormouse && Count.CheckCardRemoved(c.Id),
                    c => c.Id == CardId.Maliss_White_Rabbit && Count.CheckCardRemoved(c.Id),
                    c => c.Id == CardId.Maliss_March_Hare && Count.CheckCardRemoved(c.Id),
                    c => Count.CheckCardRemoved(c.Id) && c.HasSetcode(SetCode.Maliss));
                if (preferred != null) return preferred;
            }
        }
        else return null;

        return SelectUnusedCard(prompt, CardId.Maliss_Dormouse, CardId.Maliss_White_Rabbit, CardId.Maliss_Chessy_Cat);
    }

    private IList<ClientCard> SelectMirrorCard(CardSelectionPrompt prompt)
    {
        switch (prompt.Hint)
        {
            case HintMsg.Remove when prompt.Cards.All(c => c.Location == CardLocation.Grave):
                if (Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.Maliss_GWC_06) || Bot.HasInBanished(CardId.Maliss_GWC_06))
                    return null;
                return SelectFirstGroup(prompt, c => c.HasType(CardType.Trap));
            case HintMsg.Remove:
                return SelectFirstGroup(prompt,
                    c => c.IsCode(CardId.Maliss_Red_Ransom) && Count.CheckCardRemoved(CardId.Maliss_Red_Ransom),
                    c => c.HasType(CardType.Link) && c.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(c.Id),
                    c => c.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(c.Id));
            case HintMsg.AddToHand:
                return SelectFirstGroup(prompt, c => c.IsCode(CardId.Maliss_GWC_06));
            case HintMsg.Disable:
                var last = Util.GetLastChainCard();
                if (prompt.Cards.Contains(last))
                    return Util.CheckSelectCount([last], prompt.Cards, prompt.Min, prompt.Max);
                break;
        }
        return null;
    }

    private IList<ClientCard> SelectGwcCard(CardSelectionPrompt prompt) => prompt.Hint switch
    {
        HintMsg.Remove => SelectFirstGroup(prompt, c => Count.CheckCardRemoved(c.Id)),
        HintMsg.SpSummon => SelectFirstGroup(prompt,
            c => c.IsCode(CardId.Maliss_White_Binder) && c.Location == CardLocation.Grave,
            c => c.HasType(CardType.Link) && !Count.CheckCardRemoved(c.Id) && c.Location == CardLocation.Grave),
        _ => null
    };
}
