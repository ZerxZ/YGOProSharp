namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private IList<ClientCard> SelectSulliekTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (sulliekTarget != null && cards.Contains(sulliekTarget))
        {
            List<ClientCard> res = [sulliekTarget];
            return Util.CheckSelectCount(res, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectDragostapeliaTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (dragostapeliaTarget != null && cards.Contains(dragostapeliaTarget))
        {
            List<ClientCard> res = [dragostapeliaTarget];
            dragostapeliaTargets.Add(dragostapeliaTarget);
            return Util.CheckSelectCount(res, cards, min, max);
        }
        return null;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.FusionMaterial || (AI.HaveSelectedCards()
            && fusionPlans.All(plan => plan.Target == null && !plan.ChooseTargetLater))) return null;

        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (pendingPerlereinoSearch)
        {
            pendingPerlereinoSearch = false;
            return Util.CheckSelectCount(CardsIdToClientCards(RankSearchTargets(), cards, false), cards, min, max);
        }
        if ((isYgoPro && hint == HintMsg.OperateCard) || (!isYgoPro && pendingKitkallosSearch && hint == HintMsg.AddToHand))
            return SelectForKitkallos(prompt);

        // 不同区域可出现在同一次询问里。场上送墓优先于手牌，手牌优先于卡组。
        bool From(CardLocation location) => cards.Any(c => c?.Location == location);
        return hint switch
        {
            HintMsg.Remove when cards.Any(c => c != null && ((c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.Fairy))
                || c.Controller == 1)) => SelectBanishTargets(prompt),
            HintMsg.AddToHand when From(CardLocation.Deck) => SelectSearchTargets(prompt),
            HintMsg.ToGrave when min == 1 && max == 1 && From(CardLocation.MonsterZone) => SelectFieldCost(prompt),
            HintMsg.ToGrave when min == 1 && max == 1 && From(CardLocation.Hand) => SelectHandCost(prompt),
            HintMsg.ToGrave when min == 1 && max == 1 && (From(CardLocation.Deck) || From(CardLocation.Extra)) => SelectMillTarget(prompt),
            HintMsg.ToDeck when From(CardLocation.Grave) => SelectShuffleTargets(prompt),
            HintMsg.SpSummon when cards.Any(c => c != null && (c.Level == 2 || c.LinkCount == 2)
                && c.Location == CardLocation.Grave) => SelectSprightElfTarget(prompt),
            HintMsg.Disable when isYgoPro => SelectSulliekTarget(prompt),
            HintMsg.Faceup when cards.Any(c => c?.Controller == 1) => SelectDragostapeliaTarget(prompt),
            _ => SelectFusionTarget(prompt)
        };
    }
}
