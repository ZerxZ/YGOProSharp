namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Yellow_sum()
    {
        NormalSummoned = true;
        return true;
    }

    public bool Red_sum()
    {
        if ((Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 1800) || (Duel.Turn == 1 && Bot.HasInHand(CardId.Re)))
        {
            NormalSummoned = true;
            return true;
        }
        return false;
    }

    public bool Pink_sum()
    {
        if (Enemy.LifePoints <= 1000)
        {
            NormalSummoned = true;
            return true;
        }
        else if (!Util.IsTurn1OrMain2() && (Bot.HasInGraveyard(CardId.Yellow) || Bot.HasInGraveyard(CardId.Red)))
        {
            NormalSummoned = true;
            return true;
        }
        return false;
    }

    public bool Tuner_ns()
    {
        if ((Card.IsCode(CardId.Tuner) && Bot.HasInExtra(CardId.Crystal) && !tuner_eff_used) || Tuner_ss())
        {
            NormalSummoned = true;
            return true;
        }
        return false;
    }

    public bool Tuner_ss()
    {
        if (crystal_eff_used || Bot.HasInMonstersZone(CardId.Crystal)) return false;
        if (Bot.GetMonsterCount() == 0 || !Bot.HasInExtra(CardId.Crystal)) return false;
        if (Card.IsCode(CardId.Ghost) && !Bot.HasInDeck(CardId.Ghost)) return false;
        int count = 0;
        if (!Card.IsCode(CardId.Urara)) count += 1;
        foreach (ClientCard hand in Bot.Hand)
        {
            if (hand.IsCode(Card.Id)) count += 1;
        }
        if (count < 2) return false;
        foreach (ClientCard m in Bot.GetFaceupMonsters())
        {
            if (!m.IsCode(CardId.Eater) && getLinkMarker(m.Id) <= 2) return true;
        }
        return false;
    }

    public bool Tuner_eff()
    {
        tuner_eff_used = true;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }
}
