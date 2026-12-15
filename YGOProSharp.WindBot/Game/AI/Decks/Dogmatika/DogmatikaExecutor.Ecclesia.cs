namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DogmatikaEcclesiaSummon()
    {
        if (!DefaultCheckWhetherBotCanSearch()) return false;
        if (CheckWhetherNegated()) return false;
        if (activatedCardIdList.Contains(Card.Id)) return false;

        summoned = true;
        return true;
    }

    public bool DogmatikaEcclesiaActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (activatedCardIdList.Contains(Card.Id)) return false;
            bool enableFleurdelis = Bot.HasInHand(CardId.DogmatikaFleurdelis)
                && !Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasSetcode(SetcodeDogmatika));
            return enableFleurdelis || (!CheckShouldNoMoreSpSummon(CardLocation.Hand) && DefaultCheckWhetherBotCanSearch());
        }
        if (Card.Location != CardLocation.MonsterZone) return false;
        int search = ChooseEcclesiaSearch();
        if (search == 0) return false;

        AI.SelectCard(search);
        activatedCardIdList.Add(Card.Id);
        UpdateBanSpSummonFromExTurn(1);
        return true;
    }

    private int ChooseEcclesiaSearch()
    {
        if (((Duel.Player == 0 && Duel.Phase == DuelPhase.End) || (Duel.Player == 1 && Duel.Phase < DuelPhase.End))
            && !Bot.HasInHand(CardId.DogmatikaFleurdelis) && Bot.HasInDeck(CardId.DogmatikaFleurdelis))
            return CardId.DogmatikaFleurdelis;

        // 对方可藉特殊召唤抽牌时，优先把干扰拿到手。
        int fallback = EcclesiaSearchPriority().FirstOrDefault(id => !Bot.HasInHandOrInSpellZone(id) && Bot.HasInDeck(id));
        if (CheckAtAdvantage() && DefaultCheckWhetherEnemyCanDraw() && fallback != 0
            && enemyResolvedEffectIdList.Any(id => id is _CardId.MaxxC or _CardId.MulcharmyPurulia or _CardId.MulcharmyFuwalos))
            return fallback;

        bool matrix = DogmatikaMatrixCanActivate() && !activatedCardIdList.Contains(CardId.DogmatikaMatrix)
            && Bot.HasInDeck(CardId.DogmatikaMatrix) && !Bot.HasInHand(CardId.DogmatikaMatrix);
        if (matrix && (Enemy.GetMonsterCount() > 0 || GetNeedSearchRitualCardIdList().Count > 0)) return CardId.DogmatikaMatrix;

        if (Bot.HasInDeck(CardId.DogmatikaMaximus) && !activatedCardIdList.Contains(CardId.DogmatikaMaximus)
            && Bot.Graveyard.Any(c => c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
            return CardId.DogmatikaMaximus;
        return fallback;
    }

    private IEnumerable<int> EcclesiaSearchPriority()
    {
        yield return CardId.DogmatikaPunishment;
        yield return CardId.DogmatikaFleurdelis;
        bool matrix = DogmatikaMatrixCanActivate();
        if (matrix) yield return CardId.DogmatikaMatrix;
        yield return CardId.DogmatikaMaximus;
        yield return CardId.DogmatikaAlbaZoa;
        yield return CardId.DogmatikaMacabre;
        yield return CardId.DogmatikaLamity;
        if (!matrix) yield return CardId.DogmatikaMatrix;
    }
}
