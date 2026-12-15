namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private const int SamuraiSetcode = 0x9a;

    private static bool IsPendulumCandidate(ClientCard card) =>
        card != null && card.HasSetcode(SamuraiSetcode) && card.Level is >= 2 and <= 7;

    private bool NeedsWakaushi() => !turn.WakaushiUsed &&
        !Bot.HasInHandOrInSpellZone(CardId.Wakaushi) && !Bot.HasInMonstersZone(CardId.Wakaushi);
    private static bool IsEndBoardMonster(int id) =>
        id is CardId.Masurawo or CardId.Fleur or CardId.SavageDragon or CardId.Sarutobi or CardId.Regulus or CardId.IP;
    private static bool IsComboTuner(ClientCard card) =>
        card.Id is CardId.PsyFramegearGamma or CardId.Wakaushi or CardId.Motorbike;
}
