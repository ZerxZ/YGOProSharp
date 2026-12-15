namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    private bool MacroCosmoseff()
    {

        return (Duel.LastChainPlayer == 1 || Duel.LastSummonPlayer == 1 || Duel.Player == 0) && UniqueFaceupSpell();
    }

    private bool AntiSpellFragranceeff()
    {

        int spell_count = 0;
        foreach (ClientCard check in Bot.Hand)
        {
            if (check.HasType(CardType.Spell))
                spell_count++;
        }
        if (spell_count >= 2) return false;
        return Duel.Player == 1 && UniqueFaceupSpell();
    }

    private bool EvenlyMatchedeff()
    {
        return Enemy.GetFieldCount() - Bot.GetFieldCount() > 1;
    }

    private bool HeavyStormDustereff()
    {
        const CardType persistent = CardType.Continuous | CardType.Field;
        var spells = Enemy.GetSpells();
        var scales = new[] { Util.GetPZone(1, 0), Util.GetPZone(1, 1) }
            .Where(c => c != null && c.HasType(CardType.Pendulum)).Distinct().ToList();
        if (!DefaultOnBecomeTarget() && !(Duel.LastChainPlayer == 1 && Util.GetLastChainCard() is { } last
            && (last.HasType(persistent) || scales.Count == 2))) return false;

        var targets = spells.Where(c => c.HasType(persistent)).Concat(scales).Concat(spells).Distinct().ToList();
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool UnendingNightmareeff()
    {
        if (Card.IsDisabled())
        {
            return false;
        }
        ClientCard card = null;
        foreach (ClientCard check in Enemy.GetSpells())
        {
            if (check.HasType(CardType.Continuous) || check.HasType(CardType.Field))
                card = check;
            break;
        }
        int count = 0;
        foreach (ClientCard check in Enemy.GetSpells())
        {
            if (check.Type == 16777218)
                count++;
        }
        if (count == 2)
        {
            if (Util.GetPZone(1, 1) != null && Util.GetPZone(1, 1).Type == 16777218)
            {
                card = Util.GetPZone(1, 1);
            }
        }

        if (card != null && Bot.LifePoints > 1000)
        {
            AI.SelectCard(card);
            return true;
        }
        return false;
    }

    private bool DarkBribeeff()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
            return false;
        return true;

    }

    private bool ImperialOrderfirst()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
            return false;
        return DefaultOnBecomeTarget() && Util.GetLastChainCard().HasType(CardType.Spell);
    }

    private bool ImperialOrdereff()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
            return false;
        if (Duel.LastChainPlayer == 1)
        {
            foreach (ClientCard check in Enemy.GetSpells())
            {
                if (Util.GetLastChainCard() == check)
                    return true;
            }
        }
        return false;
    }

    private bool DrowningMirrorForceeff()
    {
        bool lethal = Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints;
        bool overwhelming = Enemy.BattlingMonster?.Attack >= Bot.LifePoints + 1000;
        return (lethal || overwhelming || Enemy.GetMonsterCount() >= 2) && DefaultUniqueTrap();
    }
}
