namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (hint == HintMsg.Remove && min == max)
        {
            if (min == 1 && cards.Any(c => c?.Location == CardLocation.Extra))
            {
                // 对手额外卡组的里侧卡没有公开身份，只按本次候选随机选择。
                return [cards[WindBotRuntime.Random.Next(cards.Count)]];
            }
            if (min is 1 or 3 && cards.Any(c => c is { Controller: 1, Location: CardLocation.Grave }))
                return SelectEnemyGraveBanish(prompt);
            if (min == 3 && cards.Any(c => c is { Controller: 0, Location: CardLocation.Extra }))
                return SelectProsperityCost(prompt);
            if (min == 1 && cards.Any(c => c is { Controller: 0, Location: CardLocation.Hand or CardLocation.Grave }))
                return SelectKashtiraCost(prompt);
        }
        if (prompt is { Hint: HintMsg.XyzMaterial, Min: 1, Max: 1 } && cards.Any(c => c?.Location == CardLocation.Removed))
            return SelectAriseHeartMaterial(prompt);
        if (hint == HintMsg.Release && cards.Any(c => c?.Location == CardLocation.MonsterZone))
            return SelectAuroradonTributes(prompt);
        if (prompt is { Hint: HintMsg.Destroy, Min: 1, Max: 1 } && cards.Any(c => c?.Controller == 1 && (c.Location & CardLocation.Onfield) != 0))
            return SelectDestroyTarget(prompt);
        if (pendingPlanetSearch) return SelectPlanetSearch(prompt);
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectAriseHeartMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var own = cards.Where(c => c?.Controller == 0).ToList();
        var materials = cards.Where(c => c?.Controller == 1 && c.IsFaceup()).ToList();
        materials.Sort(CardContainer.CompareCardAttack);
        materials.Reverse();

        var preferred = CardsIdToClientCards([CardId.KashtiraBigBang, CardId.KashtiraPapiyas], own, uniqueId: false);
        materials.AddRange(preferred.Count > 0 ? preferred : own);
        materials.AddRange(cards.Where(c => c?.Controller == 1 && c.IsFacedown()));
        return materials.Count == 0 ? null : Util.CheckSelectCount(materials, cards, min, max);
    }

    private IList<ClientCard> SelectDestroyTarget(CardSelectionPrompt prompt)
    {
        var best = Util.GetBestEnemyCard();
        if (best != null && prompt.Cards.Contains(best)) return [best];
        var enemies = prompt.Cards.Where(c => c?.Controller == 1).ToList();
        enemies.Sort(CardContainer.CompareCardAttack);
        return enemies.Count == 0 ? null : [enemies[^1]];
    }

    private IList<ClientCard> SelectPlanetSearch(CardSelectionPrompt prompt)
    {
        pendingPlanetSearch = false;
        List<int> priorities = [];
        void Prefer(int id, bool spent)
        {
            if (!spent && !Bot.HasInHand(id) && Bot.HasInDeck(id)) priorities.Add(id);
        }
        Prefer(CardId.KashtiraUnicorn, activate_KashtiraUnicorn_1);
        Prefer(CardId.KashtiraFenrir, activate_KashtiraFenrir_1);
        Prefer(CardId.KashtiraScareclaw, activate_KashtiraScareclaw_1);
        Prefer(CardId.KashtiraTearlaments, activate_KashtiraTearlaments_1);
        Prefer(CardId.KashtiraRiseheart, activate_KashtiraRiseheart_1 && activate_KashtiraRiseheart_2);
        var choices = CardsIdToClientCards(priorities, prompt.Cards);
        return choices.Count == 0 ? null : Util.CheckSelectCount(choices, prompt.Cards, prompt.Min, prompt.Max);
    }
}
