namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Silquitous_eff()
    {
        if (ActivateDescription != Util.GetStringId(CardId.Silquitous, 0))
        {
            if (!Bot.HasInHandOrInSpellZone(CardId.Manifestation) && Bot.HasInGraveyard(CardId.Manifestation))
            {
                AI.SelectCard(CardId.Manifestation);
            }
            else
            {
                AI.SelectCard(CardId.Protocol);
            }
            Silquitous_recycled = true;
            return true;
        }

        var bounce = ChooseSilquitousCost();
        if (bounce == null) return false;
        var threat = GetProblematicEnemyCard_Alter(true);
        if (threat != null && Duel.LastChainPlayer != 0 && !bot_can_s_Meluseek())
        {
            AI.SelectCard(bounce);
            AI.SelectNextCard(threat);
            return true;
        }
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            return TrySilquitousBattle(bounce);
        if (Duel.Phase > DuelPhase.Main2)
        {
            if (Duel.LastChainPlayer == 0) return false;
        }
        else if (Duel.Player != 0 || (Duel.Phase < DuelPhase.Main2 && summoned && bounce.IsMonster())) return false;

        var enemy = GetBestEnemyCard_random();
        if (enemy == null) return false;
        AI.SelectCard(bounce);
        AI.SelectNextCard(enemy);
        return true;
    }

    private ClientCard ChooseSilquitousCost()
    {
        var traps = Bot.GetSpells();
        var protocols = traps.Where(c => c.IsCode(CardId.Protocol)).ToList();
        var protocol = protocols.LastOrDefault(c => c.IsFaceup());
        if (protocol != null && (protocols.Count > 1 || Duel.Player == 0)) return protocol;
        var manifestation = traps.LastOrDefault(c => c.IsCode(CardId.Manifestation) && c.IsFaceup());
        if (manifestation != null) return manifestation;

        var monsters = Bot.GetMonsters();
        monsters.Sort(CardContainer.CompareCardAttack);
        var costs = monsters.Where(c => c != Card && c.IsFaceup() && isAltergeist(c)).ToList();
        if (Duel.LastChainPlayer != 0)
        {
            var targeted = costs.LastOrDefault(c => Util.IsChainTarget(c))
                ?? traps.LastOrDefault(c => c != Card && c.IsFaceup() && isAltergeist(c) && Util.IsChainTarget(c));
            if (targeted != null) return targeted;
        }
        return costs.FirstOrDefault(c => c.IsCode(CardId.Multifaker)) ?? costs.FirstOrDefault(c => !c.IsCode(CardId.Hexstia));
    }

    private bool TrySilquitousBattle(ClientCard cost)
    {
        if (Duel.LastChainPlayer == 0 || Util.ChainContainsCard(CardId.Linkuriboh) || Bot.HasInHand(CardId.Kunquery)) return false;
        if (Enemy.BattlingMonster == null || Bot.BattlingMonster == null
            || Enemy.BattlingMonster.GetDefensePower() < Bot.BattlingMonster.GetDefensePower()) return false;
        if (Bot.HasInMonstersZone(CardId.Kunquery)) AI.SelectCard(CardId.Kunquery);
        else AI.SelectCard(cost);
        var targets = Enemy.GetMonsters();
        targets.Sort(CardContainer.CompareCardAttack);
        AI.SelectNextCard(targets.LastOrDefault(c => c.IsAttack() && !c.IsShouldNotBeMonsterTarget() && !c.IsShouldNotBeTarget())
            ?? Enemy.BattlingMonster);
        return true;
    }
}
