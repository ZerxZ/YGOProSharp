namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        return true;
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (Util.IsTurn1OrMain2())
            {
                bool turnDefense = false;
                if (cardId == CardId.DivineArsenalAAZEUS_SkyThunder || cardId == CardId.ExosistersMagnifica)
                {
                    turnDefense = true;
                }
                if (!cardData.HasType(CardType.Xyz))
                {
                    turnDefense = true;
                }
                if (turnDefense)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            if (Duel.Player == 1)
            {
                if (!cardData.HasType(CardType.Xyz) || cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            int bestBotAttack = Math.Max(Util.GetBestAttack(Bot), cardData.Attack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }

    /// <summary>
    /// override for magnifica's spsummon
    /// </summary>
    public override bool OnSelectYesNo(int desc)
    {
        // magnifica spsummon
        if (desc == Util.GetStringId(CardId.ExosistersMagnifica, 2))
        {
            return true;
        }
        // pax spsummon
        if (desc == Util.GetStringId(CardId.ExosisterPax, 1))
        {
            return paxCallToField;
        }

        return base.OnSelectYesNo(desc);
    }

    /// <summary>
    /// override for returnia's option
    /// </summary>
    public override int OnSelectOption(IList<int> options)
    {
        int summon = options.IndexOf(Util.GetStringId(CardId.ExosisterReturnia, 0));
        int banish = options.IndexOf(Util.GetStringId(CardId.ExosisterReturnia, 1));
        int skip = options.IndexOf(Util.GetStringId(CardId.ExosisterReturnia, 2));
        if (summon < 0 && banish < 0 && skip >= 0) return skip;
        if (banish >= 0 && (GetProblematicEnemyCard(true) ?? GetBestEnemyCard(false, false)) is { } target)
        {
            AI.SelectCard(target);
            return banish;
        }

        int three = options.IndexOf(Util.GetStringId(CardId.PotofExtravagance, 0));
        int six = options.IndexOf(Util.GetStringId(CardId.PotofExtravagance, 1));
        if (three < 0 && six < 0) return base.OnSelectOption(options);
        return Bot.ExtraDeck.Count > 9 && six >= 0 ? six : three;
    }
}
