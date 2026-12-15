namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private bool Rage_activate()
    {
        bool canSendMonster = Bot.Hand.Any(c => c.IsMonster() && c.HasSetcode(0x119))
            || Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasSetcode(0x119));
        if (wasWolfSummonedUsingItself && Bot.HasInMonstersZone(CardId.SunlightWolf) && Enemy.GetFieldCount() > 1)
        {
            var targets = RageDestructionTargets().Distinct().Take(2).ToList();
            if (targets.Count == 0) return false;
            AI.SelectCard(CardId.SunlightWolf);
            AI.SelectOption(canSendMonster ? 1 : 0);
            AI.SelectNextCard(targets);
            return true;
        }

        if (!canSendMonster) return false;
        var target = Util.GetProblematicEnemyCard(canBeTarget: true);
        if (target == null) return false;
        if (Util.GetBestBotMonster(true) is { } attacker)
            target = Util.GetProblematicEnemyCard(attacker.Attack, canBeTarget: true) ?? target;

        AI.SelectOption(0);
        AI.SelectCard(CardId.Falco, CardId.Spinny, CardId.JackJaguar, CardId.Foxy, CardId.Fowl, CardId.Gazelle);
        AI.SelectNextCard(target);
        return true;
    }

    private IEnumerable<ClientCard> RageDestructionTargets()
    {
        if (Util.GetBestEnemyMonster(canBeTarget: true) is { } monster) yield return monster;
        if (Util.GetBestEnemySpell() is { } spell) yield return spell;
        foreach (var card in Enemy.GetMonsters()) yield return card;
        foreach (var card in Enemy.GetSpells()) yield return card;
    }
}
