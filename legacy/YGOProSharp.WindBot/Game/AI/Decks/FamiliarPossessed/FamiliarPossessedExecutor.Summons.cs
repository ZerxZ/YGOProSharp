namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    private bool InspectBoardersummon() =>
        PreferOuterMonsterZone();
    private bool GrenMajuDaEizosummon() =>
        Duel.Turn > 1 && Bot.Banished.Count >= 6
            && !Bot.HasInSpellZone(CardId.SkillDrain, true, true) && !Enemy.HasInSpellZone(CardId.SkillDrain, true, true)
            && PreferOuterMonsterZone();
    private bool FamiliarPossessedsummon() =>
        PreferOuterMonsterZone();
    private bool GagagaCowboySummon() =>
        FinishWithGagagaCowboy();
}
