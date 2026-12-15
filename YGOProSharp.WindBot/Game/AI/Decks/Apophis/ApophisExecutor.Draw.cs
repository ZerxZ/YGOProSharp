namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public int GetSpecialSummonDrawCount(CardLocation loc) =>
        CountDrawsOnSpecialSummon(loc);

    public int GetBotBestPower(bool onlyATK = false)
    {
        return Bot.MonsterZone.GetMonsters()
            .Where(card => !onlyATK || (!summonThisTurn.Contains(card) && Duel.Player == 0) || card.IsAttack())
            .Max(card => (int?)card.GetDefensePower()) ?? -1;
    }
}
