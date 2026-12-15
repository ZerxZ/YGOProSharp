namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private bool IsHandMonster(ClientCard card) =>
        card?.Controller == 0 && card.Location == CardLocation.Hand && IsEnneacraftMonster(card);

    private IList<ClientCard> SelectReverthGrave(IList<ClientCard> cards, int min, int max)
    {
        if (cards.Any(IsHandMonster))
            return SelectFaceDownSPSummonMonster(cards, min, max);
        if (cards.Any(c => c?.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsFacedown()))
            return SelectReverthFlipTarget(cards, min, max);
        return null;
    }

    private IList<ClientCard> ConsumePlannedSelection(IList<ClientCard> cards, int min, int max)
    {
        var result = selectionMode switch
        {
            SelectionMode.RevealThree => SelectRevealThree(cards, min, max),
            SelectionMode.SearchOne => SelectSearchOne(cards, min, max),
            SelectionMode.ScaleFromDeck => SelectScaleFromDeck(cards, min, max),
            SelectionMode.RecoverFromExtra => SelectRecoverFromExtra(cards, min, max),
            SelectionMode.SpecialSet => SelectFaceDownSPSummonMonster(cards, min, max),
            SelectionMode.ReverthShuffle => SelectReverthShuffle(cards, min, max),
            SelectionMode.EnneapolisOpeningReturn => SelectOpeningPolisReturn(cards, min, max),
            SelectionMode.EnneapolisRecoveryReturn => SelectRecoveryPolisReturn(cards, min, max),
            SelectionMode.EnneapolisFromDeckOrGrave => SelectByPriority(cards, new[] { CardId.Enneapolis }, min, max),
            SelectionMode.ResetSetFaceup => SelectResetSetTargets(cards, min, max),
            SelectionMode.ReverthFlip => SelectReverthFlipTarget(cards, min, max),
            SelectionMode.EnemyMonster => SelectEnemyMonster(cards, min, max),
            SelectionMode.EnemySpellTrap => SelectEnemySpellTrap(cards, min, max),
            SelectionMode.EnemyGraveOrBanished => SelectEnemyGraveOrBanished(cards, min, max),
            SelectionMode.AizaReturn => SelectAizaReturn(cards, min, max),
            _ => null
        };
        selectionMode = SelectionMode.None;
        desiredSearchId = 0;

        return Checked(result, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
        int hint, bool cancelable)
    {
        if (cards == null || cards.Count == 0)
            return base.OnSelectCard(cards, min, max, hint, cancelable);

        // 翻转效果可能插入另一张卡的选卡流程，只有消费本次计划时才清空模式。
        var solvingCard = Duel.GetCurrentSolvingChainCard();
        if (solvingCard?.Controller == 0)
        {
            if (solvingCard.IsCode(CardId.Enneapolis))
                return Checked(SelectEnneapolisFlippedMonster(cards, min, max), cards, min, max);
            var flip = SelectFlipEffectCards(solvingCard, cards, min, max);
            if (flip != null)
                return Checked(flip, cards, min, max);
            if (solvingCard.IsCode(CardId.Trito) && pendingTritoSpecialSet && cards.Any(IsHandMonster))
            {
                var set = SelectFaceDownSPSummonMonster(cards, min, max);
                pendingTritoSpecialSet = false;
                return Checked(set, cards, min, max);
            }
        }

        if (selectionMode != SelectionMode.None)
            return ConsumePlannedSelection(cards, min, max);
        if (reverthGravePending && SelectReverthGrave(cards, min, max) is { } grave)
        {
            reverthGravePending = false;
            return Checked(grave, cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectByPriority(IList<ClientCard> cards, IEnumerable<int> priority,
        int min, int max)
    {
        List<int> ids = priority.ToList();
        return cards.Where(c => c != null)
            .OrderBy(c => PriorityIndex(ids, c.Id))
            .Take(Math.Max(min, 1))
            .ToList();
    }

    private int PriorityIndex(IList<int> priority, int id)
    {
        int index = priority.IndexOf(id);
        return index >= 0 ? index : 10000;
    }

    private void AddUnique(IList<int> list, int id)
    {
        if (id != 0 && !list.Contains(id))
            list.Add(id);
    }

    private IList<ClientCard> Checked(IList<ClientCard> selected, IList<ClientCard> cards,
        int min, int max)
    {
        if (selected == null)
            return null;
        return Util.CheckSelectCount(selected, cards, min, max);
    }
}
