namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool GeniusFunction()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.Genius, 1))
        {
            AI.SelectCard(CardId.Regulus);
            turn.GeniusUsed = true;
            return true;
        }
        return false;
    }

    private bool ElfFunction()
    {
        if (Duel.Player != 0)
        {
            if (Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() < 3) return false;
            if (Bot.HasInExtra(CardId.Unicorn) && Bot.HasInGraveyard(CardId.IP))
            {
                AI.SelectCard(CardId.IP);
                return true;
            }
        }
        if (!Bot.HasInGraveyard(CardId.Motorbike)) return false;
        AI.SelectCard(CardId.Motorbike);
        if (Duel.Player != 0) AI.SelectPosition(CardPosition.FaceUpDefence);
        turn.RaiseMotorbikeLevel = true;
        return true;
    }

    private bool IPFunction()
    {
        if (Duel.LastChainPlayer == 0 || !Bot.HasInExtra(CardId.Unicorn) || Bot.Hand.Count == 0) return false;
        if (TargetableEnemyCards(turn.SarutobiUsed).Count == 0) return false;
        var partner = Bot.GetFaceupMonsters().FirstOrDefault(card => card != Card && IsMasquerenaMaterial(card));
        if (partner == null) return false;

        AI.SelectCard(CardId.Unicorn);
        AI.SelectMaterials(new[] { Card, partner });
        turn.UnicornPending = true;
        return true;
    }
}
