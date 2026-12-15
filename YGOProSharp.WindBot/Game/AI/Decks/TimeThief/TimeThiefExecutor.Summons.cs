namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private bool SummonToDef()
    {
        AI.SelectPosition(CardPosition.Defence);
        return true;
    }

    private bool RegulatorEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            return true;
        }

        if (Card.Location == CardLocation.Grave)
        {
            return true;
        }

        return false;
    }

    private bool TimeThiefPerpetuaSummon()
    {
        return Bot.HasInMonstersZone(XYZs.TimeThiefRedoer);
    }

    private bool TimeThiefRedoerSummon()
    {
        return !Bot.HasInMonstersZone(XYZs.TimeThiefRedoer);
    }

    private bool TrickClownEffect()
    {
        if (Bot.LifePoints <= 1000)
        {
            return false;
        }
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool GagagaCowboySummon()
    {
        if (Enemy.LifePoints <= 800 || (Bot.GetMonsterCount() >= 4 && Enemy.LifePoints <= 1600))
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool DarkRebellionXyzDragonSummon()
    {
        int selfBestAttack = Util.GetBestAttack(Bot);
        int oppoBestAttack = Util.GetBestAttack(Enemy);
        return selfBestAttack <= oppoBestAttack;
    }

    private bool DarkRebellionXyzDragonEffect()
    {
        return Enemy.GetMonsters().Any(card =>
            card.IsFaceup() && !card.IsShouldNotBeTarget());
    }

    private bool ThunderKingRaiOhsummon()
    {
        if (Bot.MonsterZone[0] == null)
            AI.SelectPlace(Zones.z0);
        else
            AI.SelectPlace(Zones.z4);
        return true;
    }

    private bool ThunderKingRaiOheff()
    {
        if (DefaultOnlyHorusSpSummoning()) return false;
        ClientCard summonedCard = Duel.SummoningCards
            .FirstOrDefault(card => card.Controller == 1);
        return summonedCard != null &&
            (summonedCard.IsExtraCard() ||
                summonedCard.IsMonsterDangerous() ||
                summonedCard.Attack >= Card.Attack);
    }
}
