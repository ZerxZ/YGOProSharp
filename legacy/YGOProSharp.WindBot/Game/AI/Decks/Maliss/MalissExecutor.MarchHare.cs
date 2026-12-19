namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool ssFromHandMH()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Hand) return false;
        if (GetMMZCount() > 3) return false;
        if (enemyActivateLancea) return false;

        if (Duel.Player == 0)
        {
            var gy = Bot.Graveyard.GetMatchingCards(c => c != null && c.HasSetcode(0x1bf) && c != Card).ToList();

            Func<IEnumerable<ClientCard>, ClientCard> pickP1 = (src) =>
            {
                int[] pref = {
                                CardId.MalissQ_WhiteBinder,
                                CardId.MalissQ_HeartsCrypter,
                                CardId.MalissQ_RedRansom
                             };
                foreach (var id in pref)
                {
                    var c = src.FirstOrDefault(x => x.HasType(CardType.Monster) && x.Id == id && QueenSelfSS_AvailableId(x.Id));
                    if (c != null) return c;
                }
                return src.FirstOrDefault(x => x.HasType(CardType.Monster) && QueenSelfSS_AvailableId(x.Id));
            };
            ClientCard pick = pickP1(gy);
            if (pick == null) return false;
            AI.SelectCard(pick);
            ssMarchHare = true;
            return DontSelfNG();
        }
        else
        {
            if (Bot.HasInGraveyard(CardId.MalissQ_WhiteBinder) && !ssWBThisTurn)
            {
                var Target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissQ_WhiteBinder));
                if (Target == null) return false;
                AI.SelectCard(Target);
            }
            else if (Bot.HasInGraveyard(CardId.MalissQ_HeartsCrypter) && !ssHCThisTurn)
            {
                var Target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissQ_HeartsCrypter));
                if (Target == null) return false;
                AI.SelectCard(Target);
            }
            else if (Bot.HasInGraveyard(CardId.MalissQ_RedRansom) && !ssRRThisTurn)
            {
                var Target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissQ_RedRansom));
                if (Target == null) return false;
                AI.SelectCard(Target);
            }
            else
            {
                return false;
            }

            ssMarchHare = true;
            return DontSelfNG();
        }
    }

    private bool Step1_MH_FromHand()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Hand) return false;
        if (Bot.GetMonsterCount() > 1) return false;
        if (enemyActivateLancea) return false;

        if (Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit) && Bot.HasInGraveyard(CardId.MalissC_MTP07))
        {
            var target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissC_MTP07));
            if (target == null) return false;
            AI.SelectCard(target);
            ssMarchHare = true;
            return DontSelfNG();
        }
        if (Bot.HasInMonstersZone(CardId.LinkDecoder) && Bot.HasInGraveyard(CardId.MalissP_Dormouse))
        {
            var target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissP_Dormouse));
            if (target == null) return false;
            AI.SelectCard(target);
            ssMarchHare = true;
            return DontSelfNG();
        }
        if (Bot.HasInMonstersZone(CardId.LinkDecoder) && Bot.HasInGraveyard(CardId.MalissP_WhiteRabbit))
        {
            var target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissP_WhiteRabbit));
            if (target == null) return false;
            AI.SelectCard(target);
            ssMarchHare = true;
            return DontSelfNG();
        }
        if (Bot.HasInMonstersZone(CardId.LinkDecoder) && Bot.HasInGraveyard(CardId.MalissP_ChessyCat))
        {
            var target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissP_ChessyCat));
            if (target == null) return false;
            AI.SelectCard(target);
            ssMarchHare = true;
            return DontSelfNG();
        }
        if (Bot.HasInMonstersZone(CardId.Linguriboh) && Bot.HasInGraveyard(CardId.MalissP_MarchHare))
        {
            var target = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(CardId.MalissP_MarchHare));
            if (target == null) return false;
            AI.SelectCard(target);
            ssMarchHare = true;
            return DontSelfNG();
        }

        return false;
    }

    private bool returnFromBanish()
    {
        if (Bot.LifePoints <= 300) return false;
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Removed) return false;

        var mh = Bot.Banished.GetFirstMatchingCard(
            c => c.IsFaceup() && c.IsCode(CardId.MalissP_MarchHare));

        if (mh == null) return false;

        AI.SelectCard(mh);
        ActiveMarchHare = true;
        return true;
    }
}
