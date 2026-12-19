namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private IList<ClientCard> SelectDustshootTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> targets = cards
            .Where(card => card.IsMonster())
            .OrderByDescending(card => card.IsCode(CardId.GorzTheEmissaryOfDarkness))
            .ThenByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.Level)
            .ThenByDescending(card => card.Attack)
            .ToList();
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private IList<ClientCard> SelectRaizaTarget(CardSelectionPrompt prompt, ClientCard currentChainCard)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> targets = [];
        var problem = Util.GetProblematicEnemyCard(0, true);
        if (problem != null && cards.Contains(problem) && !problem.HasType(CardType.Token)
            && CanTargetByEffect(problem, true, CardType.Monster)) targets.Add(problem);

        var floodgate = Enemy.SpellZone.GetFloodgate();
        if (floodgate != null && cards.Contains(floodgate) && CanTargetByEffect(floodgate, true, CardType.Monster)
            && !targets.Contains(floodgate)) targets.Add(floodgate);

        bool Available(ClientCard card) => card.Controller == 1 && CanTargetByEffect(card, true, CardType.Monster)
            && !targets.Contains(card);
        targets.AddRange(cards.Where(card => Available(card) && card.IsSpell() && card.IsFacedown()));
        targets.AddRange(cards.Where(card => Available(card) && card.IsMonster() && !card.HasType(CardType.Token))
            .OrderByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.IsFaceup())
            .ThenByDescending(card => card.GetDefensePower()));
        targets.AddRange(cards.Where(card => Available(card) && card.IsSpell()));

        // 风帝的效果是必发；对方仍有合法候选时，宁可选通常不建议
        // 取对象的卡，也不能提前落入己方卡兜底。
        targets.AddRange(cards
            .Where(card =>
                card.Controller == 1 &&
                !targets.Contains(card))
            .OrderByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.IsFacedown())
            .ThenByDescending(card => card.GetDefensePower()));
        targets.AddRange(cards
            .Where(card =>
                card.Controller == 0 &&
                card.IsSpell() &&
                !targets.Contains(card))
            .OrderBy(card => card.IsFaceup())
            .ThenBy(card => card.Id));
        targets.AddRange(cards
            .Where(card =>
                card.Controller == 0 &&
                card != currentChainCard &&
                card.IsMonster() &&
                !targets.Contains(card))
            .OrderBy(card => card.GetDefensePower()));
        if (cards.Contains(currentChainCard))
            targets.Add(currentChainCard);

        return Util.CheckSelectCount(targets, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        // 发动时按当前连锁选对象，结算时按正在处理的连锁环节选卡。
        var current = Duel.GetCurrentChainCard();
        if (current?.Controller == 0)
        {
            if (hint == HintMsg.SpSummon && current.IsCode(CardId.LightAndDarknessDragon))
                return Util.CheckSelectCount(GetReviveTargets().Where(cards.Contains).ToList(), cards, min, max);
            if (hint == HintMsg.SpSummon && current.IsCode(CardId.DestinyHEROFearMonger))
                return SelectFearMongerRevival(prompt);
            if (hint == HintMsg.ToDeck && current.IsCode(CardId.RaizaTheStormMonarch))
                return SelectRaizaTarget(prompt, current);
        }

        var solving = Duel.GetCurrentSolvingChainInfo();
        if (solving?.ActivatePlayer == 0)
        {
            if (hint == HintMsg.ToDeck && solving.IsActivateCode(CardId.TrapDustshoot))
                return SelectDustshootTarget(prompt);
            if (hint == HintMsg.SpSummon && solving.IsActivateCode(CardId.GravekeepersSpy))
                return Util.CheckSelectCount(cards.Where(c => c.IsCode(CardId.GravekeepersSpy)).ToList(), cards, min, max);
            if (hint == HintMsg.AddToHand && solving.IsActivateCode(CardId.Sangan))
                return SelectSanganSearch(prompt);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
