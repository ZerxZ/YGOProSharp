namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    private bool MetalSnakesp()
    {
        if (ActivateDescription == Util.GetStringId(CardId.MetalSnake, 0) && !Bot.HasInMonstersZone(CardId.MetalSnake))
        {
            if (Duel.Player == 1 && Duel.Phase >= DuelPhase.BattleStart)
                return Bot.Deck.Count >= 12;
            if (Duel.Player == 0 && Duel.Phase >= DuelPhase.Main1)
                return Bot.Deck.Count >= 12;
        }
        return false;
    }

    private bool MetalSnakeeff()
    {
        ClientCard target = Util.GetOneEnemyBetterThanMyBest(true, true);
        if (ActivateDescription == Util.GetStringId(CardId.MetalSnake, 1) && target != null)
        {
            AI.SelectCard(new[]
            {
            CardId.LynaP,
            CardId.HiitaP,
            CardId.WynnP,
            CardId.EriaP,
            CardId.KnightmareGryphon
            });
            AI.SelectNextCard(target);
            return true;
        }
        return false;

    }
}
