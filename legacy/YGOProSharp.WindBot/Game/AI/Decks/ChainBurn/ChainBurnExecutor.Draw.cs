namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    private bool PotOfDualityeff()
    {
        noSpecialSummons = true;

        AI.SelectCard(pot_list());
        return true;
    }

    private bool RecklessGreedeff()
    {
        if (lethalWithStrike) return UniqueFaceupSpell();
        bool multiple = Bot.GetSpells().Count(c => c.IsCode(CardId.RecklessGreed)) > 1;
        if (DefaultOnBecomeTarget() && multiple) return true;
        if (Util.ChainContainsCard(CardId.CardOfDemise)) return false;
        return multiple || Bot.LifePoints <= 3000
            || (Bot.GetHandCount() == 0 && Duel.Player == 0 && Duel.Phase != DuelPhase.Standby);
    }

    private bool BalanceOfJudgmenteff()
    {
        if (DefaultOnBecomeTarget()) return true;
        int count = (Enemy.GetFieldCount() - Bot.GetFieldHandCount());
        if (count >= 2) return true;
        return false;
    }

    private bool CardOfDemiseeff()
    {
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card.IsCode(CardId.CardcarD) && card.IsFaceup())
                return false;
        }
        if (Bot.GetHandCount() == 1 && Bot.GetSpellCountWithoutField() <= 3)
        {
            noSpecialSummons = true;
            return true;
        }
        return false;
    }
}
