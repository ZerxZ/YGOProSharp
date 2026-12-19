namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    private bool UpstartGoblineff()
    {
        return !DefaultSpellWillBeNegated();
    }

    private bool PotOfDualityeff()
    {
        if (DefaultSpellWillBeNegated()) return false;
        if (Util.GetBestEnemyMonster()?.Attack >= 1900)
        {
            AI.SelectCard(CardId.EaterOfMillions, CardId.PotOfDesires, CardId.GrenMajuDaEizo, CardId.InspectBoarder,
                CardId.ThunderKingRaiOh, CardId.Scapegoat, CardId.SolemnJudgment, CardId.SolemnWarning,
                CardId.SolemStrike, CardId.InfiniteImpermanence);
        }
        else if (Bot.GetMonsterCount() == 0 && !Bot.Hand.Any(c => c.IsMonster()))
        {
            AI.SelectCard(CardId.PotOfDesires, CardId.InspectBoarder, CardId.ThunderKingRaiOh,
                CardId.EaterOfMillions, CardId.GrenMajuDaEizo, CardId.Scapegoat);
        }
        else
        {
            AI.SelectCard(CardId.PotOfDesires, CardId.CardOfDemise, CardId.SolemnJudgment, CardId.SolemnWarning,
                CardId.SolemStrike, CardId.InfiniteImpermanence, CardId.Scapegoat);
        }
        return true;
    }

    private bool PotOfDesireseff()
    {
        if (CardOfDemiseeff_used) return false;
        return Bot.Deck.Count > 14 && !DefaultSpellWillBeNegated();
    }

    private bool CardOfDemiseeff()
    {
        if (Bot.Hand.Count == 1 && Bot.GetSpellCountWithoutField() <= 3 && !DefaultSpellWillBeNegated())
        {
            CardOfDemiseeff_used = true;
            return true;
        }
        return false;
    }

    private bool Crackdowneff()
    {
        if (Util.GetOneEnemyBetterThanMyBest(true, true) != null && Bot.UnderAttack)
            AI.SelectCard(Util.GetOneEnemyBetterThanMyBest(true, true));
        return Util.GetOneEnemyBetterThanMyBest(true, true) != null && Bot.UnderAttack;
    }

    private bool MoonMirrorShieldeff()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Bot.GetMonsterCount() == 0) return false;
            return !DefaultSpellWillBeNegated();
        }
        if (Card.Location == CardLocation.Grave)
        {
            return true;
        }
        return false;
    }

    private bool PhatomKnightsSwordeff()
    {
        if (Card.IsFaceup()) return true;
        if (Duel.Phase != DuelPhase.BattleStart || Bot.BattlingMonster is not { } attacker
            || Enemy.BattlingMonster is not { } defender || attacker.Attack + 800 < defender.GetDefensePower()
            || !DefaultUniqueTrap()) return false;
        AI.SelectCard(attacker);
        return true;
    }
}
