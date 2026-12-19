namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    protected bool DefaultCheckWhetherCardIsNegated(ClientCard card)
    {
        if (card == null)
            return true;
        if (card.Data == null)
            return card.IsDisabled();
        int originId = card.Data.Alias == 0 ? card.Data.Id : card.Data.Alias;
        return DefaultCheckWhetherCardIdIsNegated(originId)
            || (card.IsDisabled() && (card.Location & CardLocation.Onfield) != 0);
    }

    protected bool DefaultCheckWhetherCardIdIsNegated(int cardId) => _restrictions.IsNegated(cardId);

    protected int GetCalledbytheGraveIdCount(int cardId) => _restrictions.CalledByTurns(cardId);

    protected bool DefaultCheckWhetherNumber41IsActive()
    {
        return Bot.MonsterZone.Concat(Enemy.MonsterZone).Any(card =>
            card != null && card.IsFaceup() && card.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir)
            && card.IsDefense() && !card.IsDisabled());
    }

    protected virtual bool DefaultSetForDiabellze()
    {
        if (Card == null || Card.Id == _CardId.PotOfExtravagance
            || !Card.HasType(CardType.Spell) || Card.HasType(CardType.QuickPlay)
            || !Enemy.HasInMonstersZone(_CardId.DiabellzeOfTheOriginalSin, true, faceUp: true))
            return false;

        if (Bot.SpellZone.Any(c => c != null && Duel.MainPhase.ActivableCards.Contains(c)
            && c.HasType(CardType.Spell) && c.IsFacedown()))
            return false;

        // 这里只判断是否值得盖放，真正发动时才登记卡片、位置等预选。
        foreach (var rule in Executors)
            if (rule.Type == ExecutorType.Activate && Card.IsOriginalCode(rule.CardId)
                && DeckRuleDispatcher.Evaluate(this, rule, preview: true))
                return true;
        return false;
    }

    protected bool DefaultCheckAllAvailableSpellColumnNegated()
    {
        for (int i = 0; i < 5; i++)
            if (Bot.SpellZone[i] == null && !infiniteImpermanenceNegatedColumns.Contains(i))
                return false;
        return true;
    }

    protected bool DefaultCheckWhetherSpellActivateWillBeNegated(ClientCard card) =>
        card != null && (card.Location == CardLocation.SpellZone
            ? infiniteImpermanenceNegatedColumns.Contains(card.Sequence)
            : DefaultCheckAllAvailableSpellColumnNegated());

    protected bool DefaultCheckWhetherBotCanSearch()
    {
        if (resolvedEffectIdList.Contains(_CardId.LockBird))
            return false;
        if (_restrictions.MistakenArrestActive)
            return false;
        if (Bot.HasInMonstersZone(_CardId.ThunderKingRaiOh, notDisabled: true, faceUp: true)
            || Enemy.HasInMonstersZone(_CardId.ThunderKingRaiOh, notDisabled: true, faceUp: true))
            return false;
        if (Enemy.HasInMonstersZone(_CardId.ThunderDragonColossus, notDisabled: true, faceUp: true))
            return false;
        if (Bot.HasInSpellZone(_CardId.DeckLockdown, notDisabled: true, faceUp: true)
            || Enemy.HasInSpellZone(_CardId.DeckLockdown, notDisabled: true, faceUp: true)
            || Bot.HasInSpellZone(_CardId.Mistake, notDisabled: true, faceUp: true)
            || Enemy.HasInSpellZone(_CardId.Mistake, notDisabled: true, faceUp: true))
            return false;
        if (Enemy.HasInSpellZone(_CardId.DoomZDestruction, notDisabled: true, faceUp: true))
            return false;
        return true;
    }

    protected bool DefaultCheckWhetherBotCanDraw() => !resolvedEffectIdList.Contains(_CardId.LockBird);

    protected bool DefaultCheckWhetherEnemyCanDraw() => !resolvedEffectIdList.Contains(_CardId.LockBird);
}
