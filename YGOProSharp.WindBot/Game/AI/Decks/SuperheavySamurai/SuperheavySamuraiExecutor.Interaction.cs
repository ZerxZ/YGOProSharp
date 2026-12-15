namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool MaxxCFunction()
    {
        if (turn.LockBirdUsed || !DefaultMaxxC()) return false;
        turn.MaxxCUsed = true;
        return true;
    }

    private bool FunctionInHand()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.LastChainPlayer == 1;
    }

    private bool LockBirdFunction()
    {
        if (Duel.Player == 0 || turn.LockBirdUsed || turn.MaxxCUsed || DefaultCheckWhetherCardIsNegated(Card))
            return false;
        turn.LockBirdUsed = true;
        return true;
    }

    private bool UnicornFunction()
    {
        turn.UnicornPending = false;
        if (Bot.Hand.Count == 0) return false;
        var targets = TargetableEnemyCards(includeSpells: true);
        if (targets.Count == 0) return false;
        AI.SelectCard(LinkDiscard());
        AI.SelectNextCard(targets);
        return true;
    }

    private List<ClientCard> TargetableEnemyCards(bool includeSpells)
    {
        var targets = Enemy.GetMonsters();
        if (includeSpells) targets.AddRange(Enemy.GetSpells());
        return targets.Where(card => !card.IsShouldNotBeTarget()).ToList();
    }

    private bool RegulusFunction()
    {
        if (Card.Location != CardLocation.Hand) return Duel.LastChainPlayer == 1;
        AI.SelectCard(CardId.Soulpiercer, CardId.Motorbike);
        turn.GeniusUsed = true;
        return true;
    }

    private bool FleurFunction()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Fleur, 1)) return Duel.LastChainPlayer == 1;
        if (ActivateDescription != Util.GetStringId(CardId.Fleur, 0)) return false;
        var target = Util.GetProblematicEnemyMonster(0, true) ?? Util.GetBestEnemySpell(true)
            ?? TargetableEnemyCards(includeSpells: true).FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool PSYFunction()
    {
        turn.OmegaUsed = true;
        return true;
    }

    private bool SarutobiFunction()
    {
        if (turn.UnicornPending) return false;
        var targets = Enemy.GetSpells().Where(card => !card.IsShouldNotBeTarget()).ToList();
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        turn.SarutobiUsed = true;
        return true;
    }
}
