namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private IList<ClientCard> SelectCakeSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(i => i.IsCode(CardId.Neko_Quick)) && !Bot.HasInHand(CardId.Neko_Quick))
            return Util.CheckSelectCount(cards.Where(i => i.IsCode(CardId.Neko_Quick)).ToList(), cards, min, max);
        if (cards.Any(i => i.HasType(CardType.Monster) && Count.CheckActivate(i.Id + 1)) && !Bot.Hand.Any(i => i.HasType(CardType.Monster) && i.HasSetcode(SetCode.Neko) && Count.CheckActivate(i.Id)))
            return Util.CheckSelectCount(cards.Where(i => i.HasType(CardType.Monster) && Count.CheckActivate(i.Id + 1)).ToList(), cards, min, max);
        if (cards.Any(i => i.IsCode(CardId.Neko_Field_II)) && !Bot.HasInHand(CardId.Neko_Field_II))
            return Util.CheckSelectCount(cards.Where(i => i.IsCode(CardId.Neko_Field_II)).ToList(), cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectFieldCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.SpSummon)
            return Util.CheckSelectCount(cards.Where(i => Count.CheckActivate(i.Id)).ToList(), cards, min, max);
        else if (hint == HintMsg.ToDeck)
            return Util.CheckSelectCount(cards.Where(i => i.Location == CardLocation.Removed).ToList(), cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectQuickSummon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(i => i.Location == CardLocation.Grave && i.Id == CardId.Neko_Marshmallow))
            return Util.CheckSelectCount(cards.Where(i => i.Location == CardLocation.Grave && i.Id == CardId.Neko_Marshmallow).ToList(), cards, min, max);
        if (cards.Any(i => i.Location == CardLocation.Grave))
            return Util.CheckSelectCount(cards.Where(i => i.Location == CardLocation.Grave).ToList(), cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectOneForOne(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> result = cards.Where(i => Count.CheckActivate(i.Id) && i.HasSetcode(SetCode.Neko)).ToList();
        result = result.Where(i => i.IsCode(CardId.Neko_Cake))
            .Concat(result.Where(i => i.IsCode(CardId.Neko_Marshmallow)))
            .Concat(result.Where(i => !i.IsCode(new[] { CardId.Neko_Marshmallow, CardId.Neko_Cake })))
            .ToList();
        return Util.CheckSelectCount(result, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (AI.HaveSelectedCards()) return null;

        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (hint == HintMsg.Discard) return SelectDiscard(prompt);
        if (hint is HintMsg.LinkMaterial or HintMsg.SynchroMaterial)
            return SelectMaterials(prompt);
        if (hint is HintMsg.Destroy or HintMsg.Target or HintMsg.ReturnToHand
            && SelectTarget(prompt) is { } target)
            return target;

        // 处理中的效果优先使用发动快照；发动时的选择使用最新连锁卡。
        ChainInfo chainInfo = Duel.GetCurrentSolvingChainInfo();
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        int solvingId = chainInfo != null && chainInfo.ActivatePlayer == 0
            ? chainInfo.ActivateId
            : currentChainCard != null && currentChainCard.Controller == 0 ? currentChainCard.Id : 0;
        CardLocation solvingLocation = chainInfo != null && chainInfo.ActivatePlayer == 0
            ? chainInfo.ActivateLocation
            : currentChainCard != null && currentChainCard.Controller == 0 ? currentChainCard.Location : 0;

        var selected = solvingId switch
        {
            CardId.Neko_Cake => SelectCakeSearch(prompt),
            CardId.Neko_Link => SelectLinkSummonTarget(prompt),
            CardId.Neko_Field or CardId.Neko_Field_II => SelectFieldCard(prompt),
            CardId.Neko_Sycro_Cookie or CardId.Neko_Sycro_Cake => SelectSynchroCard(prompt),
            CardId.Neko_Quick when hint == HintMsg.SpSummon => SelectQuickSummon(prompt),
            CardId.One_for_One => SelectOneForOne(prompt),
            CardId.Neko_Sycro_Lollipop when solvingLocation == CardLocation.MonsterZone => SelectLollipopOnField(prompt),
            CardId.Neko_Sycro_Lollipop => SelectLollipopOffField(prompt),
            _ => null
        };
        return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
