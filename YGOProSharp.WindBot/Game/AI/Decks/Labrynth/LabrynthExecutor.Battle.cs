namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
     public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
         if (attackers.Count() > 0 && defenders.Count() > 0)
         {
             List<ClientCard> sortedAttacker = attackers.OrderBy(card => card.GetAttackPower()).ToList();
             for (int k = 0; k < sortedAttacker.Count; ++k)
             {
                 ClientCard attacker = sortedAttacker[k];
                 attacker.IsLastAttacker = k == sortedAttacker.Count - 1;
                 BattlePhaseAction result = OnSelectAttackTarget(attacker, defenders);
                 if (result != null)
                     return result;
             }
         }

         return base.OnBattle(attackers, defenders);
     }

    public bool MonsterRepos()
        => ShouldChangeBattlePosition();

    public bool ReposForLabrynth()
    {
        if (!activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && Bot.HasInSpellZoneOrInGraveyard(CardId.BigWelcomeLabrynth))
            return Card.IsFacedown();
        return false;
    }
}
