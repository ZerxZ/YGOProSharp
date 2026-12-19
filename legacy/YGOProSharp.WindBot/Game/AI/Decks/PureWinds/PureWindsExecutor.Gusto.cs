namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool DaigustoGulldoseff()
    {
        AI.SelectCard();
        AI.SelectNextCard(Util.GetBestEnemyMonster());
        return true;
    }

    private bool PilicaDescendantOfGustoeff()
    {
        AI.SelectCard(CardId.GustoGulldo, CardId.WindwitchGlassBell, CardId.WindwitchSnowBell, CardId.GustoEgul, CardId.SpeedroidRedEyedDice);
        pilicaUsed = true;
        return true;
    }

    private bool ShouldKeepMonsterZoneEmptyAfterLosingLastMonster()
    {
        if (Duel.Player != 1 || Bot.GetMonsterCount() != 0 ||
            !(Bot.HasInHand(CardId.SpeedroidTerrortop) || Bot.HasInHand(CardId.WindwitchIceBell)))
            return false;
        int enemyMonsters = Enemy.GetMonsters().Count(card => card.IsAttack());
        ClientCard bestEnemyMonster = Enemy.MonsterZone.GetHighestAttackMonster();
        return enemyMonsters <= 1 || bestEnemyMonster == null ||
            (enemyMonsters == 2 && Bot.LifePoints > bestEnemyMonster.Attack);
    }

    private bool GustoGulldoeff() => RecruitGusto(CardId.GustoEgul, CardId.WindaPriestessOfGusto);

    private bool GustoEguleff() => RecruitGusto(CardId.WindaPriestessOfGusto, CardId.PilicaDescendantOfGusto);

    private bool WindaPriestessOfGustoeff() => RecruitGusto(CardId.GustoGulldo, CardId.GustoEgul);

    private bool RecruitGusto(int preferred, int backup)
    {
        if (ShouldKeepMonsterZoneEmptyAfterLosingLastMonster())
            return false;
        AI.SelectCard(preferred, backup);
        AI.SelectPosition(Bot.HasInMonstersZone(CardId.DaigustoSphreez)
            ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence);
        return true;
    }
}
