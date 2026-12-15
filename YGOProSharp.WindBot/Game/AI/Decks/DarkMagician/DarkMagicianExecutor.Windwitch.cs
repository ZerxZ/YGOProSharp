namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool WindwitchIceBelleff()
    {
        if (lockbird_used) return false;
        if (Enemy.HasInMonstersZone(CardId.ElShaddollWinda)) return false;
        if (maxxc_used) return false;
        if (WindwitchGlassBelleff_used) return false;
        //AI.SelectPlace(Zones.z2, 1);
        if (Bot.HasInDeck(CardId.WindwitchGlassBell))
            AI.SelectCard(CardId.WindwitchGlassBell);
        else if (Bot.HasInHand(CardId.WindwitchGlassBell))
            AI.SelectCard(CardId.WindwitchSnowBell);
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool WindwitchGlassBelleff()
    {
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell))
        {
            int ghost_count = 0;
            foreach (ClientCard check in Enemy.Graveyard)
            {
                if (check.IsCode(CardId.Ghost))
                    ghost_count++;
            }
            if (ghost_count != ghost_done)
                AI.SelectCard(CardId.WindwitchIceBell);
            else
                AI.SelectCard(CardId.WindwitchSnowBell);
        }
        else
            AI.SelectCard(CardId.WindwitchIceBell);
        WindwitchGlassBelleff_used = true;
        return true;
    }

    private bool WindwitchSnowBellsp()
    {
        if (maxxc_used) return false;
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
            Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool WindwitchWinterBellsp()
    {
        if (maxxc_used) return false;
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
             Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
             Bot.HasInMonstersZone(CardId.WindwitchSnowBell))
        {
            //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
            AI.SelectCard(CardId.WindwitchIceBell, CardId.WindwitchGlassBell);
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }

        return false;
    }

    private bool WindwitchWinterBelleff()
    {
        AI.SelectCard(CardId.WindwitchGlassBell);
        return true;
    }

    private bool ClearWingFastDragonsp()
    {
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
            Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }

        return false;
    }

    private bool ClearWingFastDragoneff()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player == 1)
                return DefaultTrap();
            return true;
        }
        return false;
    }

    private bool CrystalWingSynchroDragonsp()
    {
        if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell) && Bot.HasInMonstersZone(CardId.WindwitchWinterBell))
        {
            //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
            plan_A = true;
            return true;
        }
        return false;
    }

    private bool WindwitchGlassBellsummonfirst()
    {
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
            Bot.HasInMonstersZone(CardId.WindwitchSnowBell) &&
            !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            return true;
        return false;
    }

    private bool WindwitchGlassBellsummon()
    {
        if (lockbird_used) return false;
        if (!plan_A && (Bot.HasInGraveyard(CardId.WindwitchGlassBell) || Bot.HasInMonstersZone(CardId.WindwitchGlassBell)))
            return false;
        //AI.SelectPlace(Zones.z2, 1);
        if (GlassBell_summon && Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
            !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            return true;
        if (WindwitchGlassBelleff_used) return false;
        if (GlassBell_summon) return true;
        return false;
    }
}
