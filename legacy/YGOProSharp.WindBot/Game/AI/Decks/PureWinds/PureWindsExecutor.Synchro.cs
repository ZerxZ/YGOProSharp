namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool OldEntityHastorreff()
    {
        AI.SelectCard(Util.GetBestEnemyMonster());
        return true;
    }

    private bool DaigustoSphreezsp()
    {

        AI.SelectCard(CardId.WindwitchSnowBell, CardId.PilicaDescendantOfGusto, CardId.WindaPriestessOfGusto);
        AI.SelectCard(CardId.SpeedroidRedEyedDice, CardId.PilicaDescendantOfGusto, CardId.WindaPriestessOfGusto);
        AI.SelectCard(CardId.GustoGulldo, CardId.PilicaDescendantOfGusto);
        AI.SelectCard(CardId.WindwitchSnowBell, CardId.DaigustoGulldos);
        AI.SelectCard(CardId.SpeedroidRedEyedDice, CardId.DaigustoGulldos);
        AI.SelectPosition(CardPosition.Attack);
        return true;
    }

    private bool DaigustoSphreezeff()
    {
        if (normalSummonUsed == true)
        {
            AI.SelectCard(CardId.PilicaDescendantOfGusto, CardId.GustoGulldo, CardId.GustoEgul, CardId.WindaPriestessOfGusto);
            return true;
        }
        AI.SelectCard(CardId.GustoGulldo, CardId.PilicaDescendantOfGusto, CardId.GustoEgul, CardId.WindaPriestessOfGusto);
        return true;
    }

    private bool WindwitchWinterBelleff()
    {
        AI.SelectCard(CardId.WindwitchGlassBell);
        return true;
    }

    private bool WindwitchWinterBellsp()
    {
        if (Bot.HasInHandOrInSpellZone(CardId.SuperTeamBuddyForceUnite) ||
            Bot.HasInHandOrInSpellZone(CardId.MonsterReborn))
            return false;
        if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
             Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
             Bot.HasInMonstersZone(CardId.WindwitchSnowBell))
        {

            AI.GetSelectedPosition();
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectCard(CardId.WindwitchIceBell, CardId.WindwitchGlassBell);
            return true;
        }

        return false;
    }

    private bool ClearWingSynchroDragonsp()
    {
        if (Bot.HasInMonstersZone(CardId.DaigustoSphreez))
            return false;
        AI.SelectPosition(CardPosition.Attack);
        return true;
    }

    private bool ClearWingSynchroDragoneff() => Duel.LastChainPlayer == 1;

    private bool CrystalWingSynchroDragonsp()
    {
        if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell) && Bot.HasInMonstersZone(LevelSevenSynchros))
            crystalWingSummonedWithSnowBell = true;
        return true;
    }

    private bool CrystalWingSynchroDragoneff() => Duel.LastChainPlayer == 1;
}
