namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (SelectEvenlyMatched(prompt, CardType.Ritual) is { } banish) return banish;
        if (prompt is { Min: 1, Max: 1, Hint: HintMsg.ToGrave })
        {
            if (SelectExtraDeckDiscard(cards) is { } target) return [target];
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard SelectExtraDeckDiscard(IList<ClientCard> cards)
    {
        // 大神祇官分两次送墓。第二次只考虑仍在本次候选中的卡。
        foreach (int id in maximusDiscardExtraIdList)
        {
            if (cards.FirstOrDefault(c => c.IsCode(id)) is not { } choice) continue;
            discardExtraThisTurn.Add(choice.Id);
            return choice;
        }

        if (!matrixActivating || cards.Count == 0) return null;
        int side = cards[0].Controller;
        if (cards.Any(c => c.Location != CardLocation.Extra || c.Controller != side)) return null;
        if (side == 1) return SelectMatrixOpponentCard(cards);
        var target = SelectMatrixOwnCard(cards);
        if (target != null) discardExtraThisTurn.Add(target.Id);
        return target;
    }

    private ClientCard SelectMatrixOwnCard(IList<ClientCard> cards)
    {
        ClientCard Offered(int id) => cards.LastOrDefault(c => c.Id == id);
        var destroy = GetNormalEnemyTargetList(true, true, true);
        if (destroy.Count > 0 && Offered(CardId.ElderEntityNtss) is { } elder) return elder;
        if (Offered(CardId.TitanikladTheAshDragon) is { } dragon && !activatedCardIdList.Contains(dragon.Id)
            && !discardEnemyExtraIdList.Contains(dragon.Id))
        {
            bool ecclesia = !activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && Bot.HasInDeck(CardId.DogmatikaEcclesia)
                && CheckCalledbytheGrave(CardId.DogmatikaEcclesia) == 0;
            bool fleurdelis = Bot.HasInDeck(CardId.DogmatikaFleurdelis) && !Bot.HasInHand(CardId.DogmatikaFleurdelis)
                && DefaultCheckWhetherBotCanSearch();
            if (ecclesia || fleurdelis) return dragon;
        }
        if (Offered(CardId.GaruraWingsOfResonantLife) is { } garura
            && !activatedCardIdList.Contains(garura.Id) && DefaultCheckWhetherBotCanDraw()) return garura;
        if (Offered(CardId.HeraldOfTheArcLight) is { } herald && GetNeedSearchRitualCardIdList().Count > 0) return herald;
        if (Offered(CardId.PSYFramelordOmega) is { } omega) return omega;
        if (Offered(CardId.GranguignolTheDuskDragon) is { } dusk) return dusk;
        if (Offered(CardId.DespianLuluwalilith) is { } lilith && !activatedCardIdList.Contains(lilith.Id)
            && !discardEnemyExtraIdList.Contains(lilith.Id)) return lilith;
        return null;
    }

    private ClientCard SelectMatrixOpponentCard(IList<ClientCard> cards)
    {
        // 仅评估效果当前展示的候选。先记录对手能否用少量怪兽展开，再判断伊娃力丝封锁。
        checkedEnemyExtra = true;
        avoid2Monster = false;
        confirmLink2 = false;
        bool iblee = Enemy.HasInMonstersZone(CardId.KnightmareCorruptorIblee);
        int[] answers = [96380700, 48068378, 14812471, 32995276, 30342076, CardId.Linguriboh, 3679218];
        List<ClientCard> counters = [];
        ClientCard link = null;
        foreach (var card in cards)
        {
            var data = CardDatabase.Get(card.Id);
            if (data == null) continue;
            bool smallLink = data.HasType(CardType.Link) && data.Level <= 2;
            confirmLink2 |= smallLink;
            avoid2Monster |= smallLink || data.HasType(CardType.Synchro | CardType.Xyz);
            if (!iblee) continue;
            if (answers.Contains(card.Id)) counters.Add(card);
            if (data.HasType(CardType.Link) && data.Level <= Enemy.GetMonsterCount()) link ??= card;
        }
        Util.ShuffleListInPlace(counters);
        return counters.FirstOrDefault() ?? link ?? cards.FirstOrDefault(c => discardEnemyExtraIdList.Contains(c.Id))
            ?? cards.OrderBy(c => cards.Any(other => c != other && c.IsCode(other.Id)))
                .ThenByDescending(c => CardDatabase.Get(c.Id)?.Attack ?? 0).FirstOrDefault();
    }
}
