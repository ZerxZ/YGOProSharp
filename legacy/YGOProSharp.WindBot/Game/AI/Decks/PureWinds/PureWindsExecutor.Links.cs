namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    private bool GreatFlysp() => CanUseWindLinkMaterials();

    private bool WynnTheWindCharmerVerdantsp() => CanUseWindLinkMaterials();

    private bool CanUseWindLinkMaterials() =>
        !Bot.HasInMonstersZone(ProtectedExtraMonsters) && !Bot.HasInMonstersZone(CardId.HiSpeedroidChanbara);

    private bool GreatFlyeff() => SelectWindMonster();

    private bool WynnTheWindCharmerVerdanteff() => SelectWindMonster();

    private bool SelectWindMonster()
    {
        AI.SelectCard(CardId.PilicaDescendantOfGusto, CardId.WindwitchIceBell, CardId.SpeedroidTerrortop,
            CardId.GustoGulldo, CardId.GustoEgul, CardId.WindaPriestessOfGusto);
        return true;
    }
}
