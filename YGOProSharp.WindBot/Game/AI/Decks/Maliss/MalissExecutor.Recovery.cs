namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool T3Allow()
    {
        if (Duel.Player != 0) return false;
        if (myTurnCount < 2) return false;
        if (!HaveBackupOrWizardInHand() || !Bot.HasInHand(CardId.MalissP_MarchHare)) return false;
        return true;
    }

    private bool NSBackup()
    {
        if (Bot.GetMonsterCount() != 0) return false;
        if (usedNormalSummon) return false;
        if (Bot.HasInHand(CardId.MalissP_Dormouse) || Bot.HasInHand(CardId.MalissP_WhiteRabbit) || Bot.HasInHand(CardId.MalissP_ChessyCat) ||
            Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInHand(CardId.TERRAFORMING) ||
            Bot.HasInHand(CardId.GoldSarcophagus)) return false;
        nsBackupplan = true;
        return true;
    }

    private bool NSMH()
    {
        int mhCount = Bot.Hand.GetMatchingCards(c => c != null && c.IsCode(CardId.MalissP_MarchHare)).Count;
        if (mhCount < 2) return false;
        if (Bot.GetMonsterCount() != 0) return false;
        if (usedNormalSummon) return false;
        if (Bot.HasInHand(CardId.MalissP_Dormouse) || Bot.HasInHand(CardId.MalissP_WhiteRabbit) || Bot.HasInHand(CardId.MalissP_ChessyCat) ||
            Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInHand(CardId.TERRAFORMING) ||
            Bot.HasInHand(CardId.GoldSarcophagus)) return false;
        return true;
    }

    private bool LinguribohMHLine()
    {
        if (!(Bot.HasInHand(CardId.MalissP_MarchHare) && Bot.HasInMonstersZone(CardId.MalissP_MarchHare))) return false;
        if (Bot.GetMonsterCount() != 1) return false;
        return true;
    }

    private bool EmerTranscode()
    {
        if (!enemyActivateLancea) return false;
        if (Bot.GetMonsterCount() < 3) return false;
        var mats = PickLinkMatsMinCount(
            targetLink: 3,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 2,
            maxCount: 2
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);
        return true;
    }

    private int ScoreMalissMurakumoDiscard(ClientCard card)
    {
        if (card == null)
            return int.MaxValue;

        int score = 1000;

        int copiesInHand = Bot.Hand.Count(c =>
            c != null && c.IsCode(card.Id));

        if (copiesInHand > 1)
            score -= 600;

        bool undergroundActive = Bot.SpellZone.Any(c =>
            c != null &&
            c.IsFaceup() &&
            c.IsCode(CardId.MalissInUnderground));

        if (card.IsCode(CardId.TERRAFORMING) &&
            (undergroundActive ||
             !Bot.HasInDeck(CardId.MalissInUnderground)))
        {
            score -= 500;
        }

        if (card.IsCode(CardId.MalissInUnderground) &&
            undergroundActive)
        {
            score -= 400;
        }

        if (card.IsCode(
            CardId.MalissP_Dormouse,
            CardId.MalissP_WhiteRabbit,
            CardId.GoldSarcophagus))
        {
            score += 500;
        }

        return score;
    }
}
