namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private List<ClientCard> RankSelection(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        var ids = new List<int>();
        if (hint == HintMsg.AddToHand)
            RankSearch(cards, ids);
        else if (hint == HintMsg.ToDeck && min == 3 && max == 3 && AllCards(cards, it => it.Location == CardLocation.Hand))
            return CardsIdToClientCards(GetSendToDeckIds(), cards);
        else if (hint == HintMsg.ToGrave && AllCards(cards, it => it.Location == CardLocation.Deck))
            RankSendToGrave(ids);
        else if (hint == Util.GetStringId(CardId.Zefraath, 1))
            RankZefraathScale(ids);
        else if (hint == Util.GetStringId(CardId.HeavymetalfoesElectrumite, 3))
            HeavymetalfoesElectrumiteAddIds(ids);
        else if ((!IS_YGOPRO || hint == HintMsg.SpSummon)
            && AllCards(cards, card => card.IsCode(CardId.TheMightyMasterofMagic, CardId.MythicalBeastJackalKing)))
            ids.AddRange([CardId.MythicalBeastJackalKing, CardId.TheMightyMasterofMagic]);
        else if (hint == HintMsg.Destroy)
            return RankDestruction(prompt);
        else if (hint == HintMsg.SpSummon)
            RankSpecialSummon(cards, ids);
        else if (hint == HintMsg.Release && AnyCard(cards, it => it.Location == CardLocation.MonsterZone))
            return RankTributes(cards);

        return CardsIdToClientCards(ids, cards);
    }

    private List<ClientCard> RankDestruction(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (AllCards(cards, c => c.Controller == 0 && c.IsFaceup()))
        {
            should_destory = true;
            if (AllCards(cards, c => c.HasSetcode(0x9e)))
                return RankYangZingDestruction(cards);

            static bool Preserve(ClientCard c) => c.IsCode(CardId.OracleofZefra, CardId.DarkContractwiththGate);
            var spells = FilterCards(cards, c => c.Location == CardLocation.SpellZone);
            spells.Sort((a, b) => Preserve(a).CompareTo(Preserve(b)));
            return spells;
        }
        if (min != 1 || max != 1 || !AnyCard(cards, c => c.Controller == 1 && (c.Location & CardLocation.Onfield) != 0))
            return [];

        var best = Util.GetBestEnemyCard();
        if (best != null && cards.Contains(best)) return [best];
        var opponents = FilterCards(cards, c => c.Controller == 1);
        opponents.Sort(CardContainer.CompareCardAttack);
        opponents.Reverse();
        return opponents;
    }

    private List<ClientCard> RankYangZingDestruction(IList<ClientCard> cards)
    {
        List<ClientCard> result = [];
        if (!activate_SecretoftheYangZing)
            result.AddRange(CardsIdToClientCards([CardId.SecretoftheYangZing],
                FilterCards(cards, c => c.Location == CardLocation.MonsterZone)));
        result.AddRange(CardsIdToClientCards([CardId.SecretoftheYangZing, CardId.Zefraxi_TreasureoftheYangZing],
            FilterCards(cards, c => c.Location != CardLocation.MonsterZone)));
        return result;
    }

    private List<ClientCard> RankTributes(IList<ClientCard> cards)
    {
        List<ClientCard> preferred = [];
        List<ClientCard> others = [];
        foreach (var card in cards)
        {
            if (card == null || IsNoLinkCards(card)) continue;
            if (card.Id == CardId.MechaPhantomBeastToken) preferred.Add(card);
            else if (card.Id == CardId.Raidraptor_WiseStrix) preferred.Insert(0, card);
            else others.Add(card);
        }
        preferred.AddRange(others);
        return preferred;
    }

    public override IList<ClientCard> OnSelectPendulumSummon(IList<ClientCard> cards, int min, int max)
    {
        if (p_count >= 3 && !Bot.HasInExtra(CardId.SaryujaSkullDread) && Bot.HasInExtra(CardId.MechaPhantomBeastAuroradon))
            return null;
        List<int> ids = [];
        var scales = GetZoneCards(Bot, CardLocation.PendulumZone, true);
        if (scales.Any(c => c.HasSetcode(0xc4) && !c.IsCode(CardId.Zefraath))
            && AnyCard(cards, c => c.Location == CardLocation.Extra && c.IsCode(CardId.ShaddollZefracore)))
            ids.Add(CardId.ShaddollZefracore);

        var result = CardsIdToClientCards(ids, cards);
        result.AddRange(FilterCards(cards, c => !c.IsCode(CardId.MaxxC)));
        if (result.Count == 0) return null;
        if (result[0].Location != CardLocation.Extra) ++p_count;
        return Util.CheckSelectCount(result, cards, max, max);
    }

    private IList<ClientCard> CheckPriorities(IList<ClientCard> priorities, IList<ClientCard> cards, int min, int max) =>
        priorities.Count == 0 ? null : Util.CheckSelectCount(priorities, cards, min, max);

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (AI.HaveSelectedCards()) return null;

        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var priorities = RankSelection(prompt);
        return CheckPriorities(priorities, cards, min, max)
            ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
