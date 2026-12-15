using WindBot.Game.AI.Decks.Yubel;

namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private bool MonsterRepos()
    {
        if (YubelMaterials.IsYubel(Card.Id))
        {
            if (!Card.IsDefense()) return false;
            AI.SelectPosition(CardPosition.Attack);
            return true;
        }
        if (Card.IsFacedown()) return true;

        int enemyAttack = Util.GetTotalAttackingMonsterAttack(1);
        if (Duel.Phase == DuelPhase.Main1 && enemyAttack >= Bot.LifePoints
            && enemyAttack > Util.GetTotalAttackingMonsterAttack(0))
            return Card.IsAttack();

        return DefaultMonsterRepos();
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player != 0 || location != CardLocation.MonsterZone || cardId != CardId.UNCHAINED_SOUL_OF_RAGE)
            return base.OnSelectPlace(cardId, player, location, available);

        int mainZones = available & 0x1f;
        int linked = 0;
        foreach (var card in Bot.GetMonsters())
            if (card.IsFaceup() && card.HasType(CardType.Link))
                linked |= card.GetLinkedZones() & mainZones;

        int choices = linked != 0 ? linked : mainZones;
        return choices & -choices;
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        YubelMaterials.IsYubel(cardId) && positions.Contains(CardPosition.FaceUpAttack)
            ? CardPosition.FaceUpAttack
            : base.OnSelectPosition(cardId, positions);

    public override bool OnSelectYesNo(int desc)
    {
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link == null) return base.OnSelectYesNo(desc);
        if (link.ActivatePlayer == 1)
            return link.IsActivateCode(CardId.AME_NO_MURAKUMO_NO_MITSURUGI) && Bot.Hand.Count >= 2;

        if (link.IsActivateCode(CardId.NIGHTMARE_THRONE))
        {
            if (desc == Util.GetStringId(CardId.NIGHTMARE_THRONE, 3)) return true;
            return _throne.ConfirmSearch(link);
        }

        if (link.IsActivateCode(CardId.VARUDASN_FINAL_BRINGER))
        {
            if (desc == Util.GetStringId(CardId.VARUDASN_FINAL_BRINGER, 1))
                return ShouldVarudrasDetachForPop(GetBestEnemyCard());
            if (Duel.CurrentChain.Count > 0)
                return ShouldVarudrasDetachForPop(GetNormalEnemyTargetList(true, true).FirstOrDefault(c => c.Controller == 1));
        }

        if (link.IsActivateCode(CardId.YUBEL) && desc == Util.GetStringId(CardId.YUBEL, 2))
        {
            _tributeLink = Bot.HasInMonstersZone(CardId.SAMSARA_D_LOTUS) ? link : null;
            return _tributeLink != null;
        }
        return base.OnSelectYesNo(desc);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (cards is not { Count: > 0 })
            return base.OnSelectCard(cards, min, max, hint, cancelable);

        var link = Duel.GetCurrentSolvingChainInfo();
        if (link is { ActivatePlayer: 1 } && link.IsActivateCode(CardId.AME_NO_MURAKUMO_NO_MITSURUGI)
            && hint is HintMsg.Discard or HintMsg.ToGrave
            && cards.All(c => c is { Controller: 0, Location: CardLocation.Hand }))
        {
            // 对方要求弃牌时，优先丢掉重复的手牌。
            var order = cards.OrderByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                .ThenBy(YubelMaterials.Cost).ToList();
            return Util.CheckSelectCount(order, cards, min, max);
        }

        if (min <= 1 && max >= 1)
        {
            var pick = PickSingle(link, cards, hint);
            if (pick != null) return [pick];
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private ClientCard PickSingle(ChainInfo link, IList<ClientCard> cards, int hint)
    {
        // 解门的弃牌代价在入链前支付。对方连锁期间不能消耗本方的预选。
        if (link == null)
            return Duel.CurrentChain.Count == 0 && hint == HintMsg.Discard ? _gates.PickDiscard(cards) : null;
        if (link.ActivatePlayer != 0 || Duel.IsCurrentSolvingChainNegated()) return null;

        if (link.IsActivateCode(CardId.NIGHTMARE_THRONE))
            return _throne.Pick(link, cards);
        if (_gates.Matches(link))
            return hint == HintMsg.Discard ? _gates.PickDiscard(cards) : _gates.PickFromGrave(cards, _moonSummoned);

        if (ReferenceEquals(link, _tributeLink) && hint == HintMsg.Release)
        {
            _tributeLink = null;
            return cards.FirstOrDefault(c => c.Controller == 0 && c.Id == CardId.SAMSARA_D_LOTUS);
        }

        if (hint == HintMsg.Destroy && link.ActivateId is CardId.VARUDASN_FINAL_BRINGER or CardId.UNCHAINDEDABOMINATION)
            return cards.Where(c => c.Controller == 1).MaxBy(YubelMaterials.RemovalPriority) ?? cards[0];

        if (link.IsActivateCode(CardId.UNCHAINED_SOUL_OF_RAGE) && cards.Any(c => c.Location == CardLocation.Extra))
        {
            return cards.FirstOrDefault(c => c.Id == CardId.SP_LITTLE_KNIGHT)
                ?? (HasFreeEMZ() ? cards.FirstOrDefault(c => c.Id == CardId.GORGONOFZIL) : null)
                ?? cards[0];
        }
        return null;
    }
}
