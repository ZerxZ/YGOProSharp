namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private void EternalSoulSelect() => AI.SelectPosition(CardPosition.FaceUpAttack);

    private bool EternalSoulset()
    {
        if (Bot.GetHandCount() > 6) return true;
        if (!Bot.HasInSpellZone(CardId.EternalSoul))
            return true;
        return false;
    }

    private bool EternalSouleff()
    {
        if (Util.IsChainTarget(Card) && Bot.GetMonsterCount() == 0) return FlipSoulForProtection();
        if (Util.ChainCountPlayer(0) > 0) return false;
        if (Card.IsFacedown())
        {
            if (Enemy.HasInSpellZone(CardId.HarpiesFeatherDuster)) return false;
            if (Duel.ChainTargets.Any(c => c.IsCode(CardId.DarkMagician, CardId.DarkMagicianTheDragonKnight))
                || (Enemy.HasInSpellZone(CardId.DarkHole) && HasProtectedMagician()))
                return FlipSoulForProtection();
        }
        if (Bot.HasInGraveyard(CardId.DarkMagicianTheDragonKnight)
            && !Bot.HasInMonstersZone(CardId.DarkMagicianTheDragonKnight) && !plan_C)
        {
            EternalSoulSelect();
            AI.SelectCard(CardId.DarkMagicianTheDragonKnight);
            return true;
        }

        if (CanInterruptWithCircle()) return SummonWithSoul(fromGrave: true);
        bool battle = Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Enemy.GetMonsterCount() > 0;
        bool main = Duel.Player == 0 && Duel.Phase == DuelPhase.Main1;
        if (!battle && !main && Duel.Phase != DuelPhase.End) return false;
        if (main && Bot.HasInHand(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle)) return false;
        if (!main && Card.IsFacedown() && (Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika)
            || (battle && HasProtectedMagician()))) return FlipSoulForProtection();

        if (Bot.HasInGraveyard(CardId.DarkMagicianTheDragonKnight) || Bot.HasInGraveyard(CardId.DarkMagician))
            return SummonWithSoul(fromGrave: true);
        if (Bot.HasInHand(CardId.DarkMagician)) return SummonWithSoul(fromGrave: false);
        return Duel.Phase == DuelPhase.End;
    }

    private bool HasProtectedMagician() =>
        Bot.HasInMonstersZone(CardId.DarkMagician) || Bot.HasInMonstersZone(CardId.DarkMagicianTheDragonKnight);

    private bool CanInterruptWithCircle() => Duel.Player == 1 && Bot.HasInSpellZone(CardId.DarkMagicalCircle)
        && (Enemy.HasInMonstersZone(CardId.SummonSorceress) || Enemy.HasInMonstersZone(CardId.FirewallDragon));

    private bool FlipSoulForProtection()
    {
        AI.SelectYesNo(false);
        return true;
    }

    private bool SummonWithSoul(bool fromGrave)
    {
        soul_used = true;
        magician_sp = true;
        if (fromGrave) AI.SelectCard(Bot.Graveyard.Where(c => c.IsCode(CardId.DarkMagician)).ToList());
        else AI.SelectCard(CardId.DarkMagician);
        EternalSoulSelect();
        return true;
    }
}
