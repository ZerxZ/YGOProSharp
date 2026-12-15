namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool SolemnStrikeeff()
    {
        if (Bot.LifePoints > 1500 && Duel.LastChainPlayer == 1)
            return true;
        if (DefaultOnlyHorusSpSummoning()) return false;
        return false;
    }

    private bool ChainEnemy()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Util.GetLastChainCard() != null &&
            Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
            return false;
        return Duel.LastChainPlayer == 1;
    }

    private bool CrystalWingSynchroDragoneff()
    {
        if (Duel.LastChainPlayer == 1)
        {
            CrystalWingSynchroDragon_used = true;
            return true;
        }
        return false;
    }

    private bool MaxxCeff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.Player == 1;
    }
}
