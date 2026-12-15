namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    public bool MonsterRepos()
    {
        if (Card.IsCode(CardId.CrystalWingSynchroDragon, CardId.DaigustoSphreez))
            return !Card.IsAttack();
        if (Card.IsCode(SynchroMonsters) && (Card.IsFacedown() || Card.IsDefense()))
            return true;
        if (Bot.HasInMonstersZone(CardId.DaigustoSphreez) && Card.IsCode(GustoMonsters))
            return Card.IsFacedown() || Card.IsDefense();
        return Card.IsFacedown() ? CanFlipForSynchro() : DefaultMonsterRepos();
    }

    private bool CanFlipForSynchro()
    {
        int count = Bot.GetMonstersInMainZone().Count;
        if (count < 2 || Util.GetBotAvailZonesFromExtraDeck() == 0)
            return false;

        bool hasGlassBell = Bot.HasInMonstersZone(CardId.WindwitchGlassBell);
        bool hasWinda = Bot.HasInMonstersZone(CardId.WindaPriestessOfGusto);
        bool hasLevelThree = Bot.HasInMonstersZone(LevelThreeMonsters);
        return Bot.HasInMonstersZone(Tuners) && (hasLevelThree || hasGlassBell) ||
            hasWinda && (Bot.HasInMonstersZone(CardId.GustoGulldo) || hasGlassBell) ||
            count >= 3 && Bot.HasInMonstersZone(LevelOneTuners) && (hasWinda || hasLevelThree);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (attacker.IsCode(CardId.CrystalWingSynchroDragon))
        {
            if (defender.Level >= 5)
                attacker.RealPower = attacker.Attack + defender.Attack;
            return true;
        }
        if (attacker.IsCode(CardId.DaigustoSphreez) ||
            Bot.HasInMonstersZone(CardId.DaigustoSphreez) && attacker.IsCode(GustoMonsters))
        {
            attacker.RealPower = attacker.Attack + defender.Attack + defender.Defense;
            return true;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }
}
