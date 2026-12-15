namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool OneForOne_activate()
    {
        if (!spell_trap_activate()) return false;
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Meluseek) && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Multifaker))
        {
            AI.SelectCard(
                CardId.GR_WC,
                CardId.MaxxC,
                CardId.Kunquery,
                CardId.GO_SR
                );
            if (Util.IsTurn1OrMain2()) AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        if (!summoned && !Meluseek_searched && !Bot.HasInHand(CardId.Marionetter))
        {
            AI.SelectCard(
                CardId.GR_WC,
                CardId.MaxxC,
                CardId.Kunquery,
                CardId.GO_SR
                );
            return true;
        }
        return false;
    }

    public bool Meluseek_summon()
    {
        if (EvenlyMatched_ready()) return false;
        if (Bot.HasInHand(CardId.Marionetter) && Bot.HasInGraveyard(CardId.Meluseek) && !Marionetter_reborn) return false;
        summoned = true;
        return true;
    }

    public bool Marionetter_summon()
    {
        if (EvenlyMatched_ready()) return false;
        summoned = true;
        return true;
    }

    public bool Silquitous_summon()
    {
        if (EvenlyMatched_ready()) return false;
        bool can_summon = false;
        if (Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 800) return true;
        foreach (ClientCard card in Bot.Hand)
        {
            if (isAltergeist(card) && card.IsTrap())
            {
                can_summon = true;
                break;
            }
        }
        foreach (ClientCard card in Bot.GetMonstersInMainZone())
        {
            if (isAltergeist(card))
            {
                can_summon = true;
                break;
            }
        }
        foreach (ClientCard card in Bot.GetSpells())
        {
            if (isAltergeist(card))
            {
                can_summon = true;
                break;
            }
        }
        if (can_summon)
        {
            summoned = true;
            return true;
        }
        else
        {
            return false;
        }
    }

    public bool Multifaker_summon()
    {
        if (EvenlyMatched_ready()) return false;
        if (Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 1200) return true;
        if (Bot.HasInMonstersZone(CardId.Silquitous) || Bot.HasInHandOrInSpellZone(CardId.Spoofing))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool tuner_summon()
    {
        if (EvenlyMatched_ready()) return false;
        foreach (ClientCard card in Bot.GetMonstersInExtraZone())
        {
            if (card != null && !card.HasType(CardType.Link)) return false;
        }
        if (!Enemy.HasInGraveyard(CardId.Raye))
        {
            ClientCard self_best = Util.GetBestBotMonster(true);
            int self_power = (self_best != null) ? self_best.Attack : 0;
            ClientCard enemy_best = Util.GetBestEnemyMonster(true);
            int enemy_power = (enemy_best != null) ? enemy_best.GetDefensePower() : 0;
            Logger.DebugWriteLine("Tuner: enemy: " + enemy_power.ToString() + ", bot: " + self_power.ToString());
            if (enemy_power < self_power || enemy_power == 0) return false;
            int real_count = (Bot.HasInExtra(CardId.Needlefiber)) ? Bot.GetMonsterCount() + 2 : Bot.GetMonsterCount() + 1;
            if ((real_count <= 3 && enemy_power >= 2400)
                || !(Bot.HasInExtra(CardId.TripleBurstDragon) || Bot.HasInExtra(CardId.Borrelsword))) return false;
        }
        if (Multifaker_ssfromdeck) return false;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card.IsFaceup())
            {
                summoned = true;
                AI.SelectPlace(Zones.z5);
                return true;
            }
        }
        return false;
    }

    public bool MonsterSet()
    {
        if (Util.GetOneEnemyBetterThanMyBest() == null && Bot.GetMonsterCount() > 0) return false;
        if (Card.Level > 4) return false;
        int rest_lp = Bot.LifePoints;
        int count = Bot.GetMonsterCount();
        List<ClientCard> list = Enemy.GetMonsters();
        list.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard card in list)
        {
            if (!card.HasPosition(CardPosition.Attack)) continue;
            if (count-- > 0) continue;
            rest_lp -= card.Attack;
        }
        if (rest_lp < 1700)
        {
            AI.SelectPosition(CardPosition.FaceDownDefence);
            return true;
        }
        return false;
    }

    public bool MonsterSummon()
    {
        if (Enemy.GetMonsterCount() + Bot.GetMonsterCount() > 0) return false;
        return Card.Attack >= Enemy.LifePoints;
    }
}
