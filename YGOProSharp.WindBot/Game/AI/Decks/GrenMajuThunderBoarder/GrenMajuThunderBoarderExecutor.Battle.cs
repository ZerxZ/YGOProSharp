namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    private bool MonsterRepos()
    {
        if (Card.IsCode(CardId.EaterOfMillions) && Card.IsAttack()) return false;
        return DefaultMonsterRepos();
    }

    private bool SpellSet()
    {
        int count = 0;
        foreach (ClientCard check in Bot.Hand)
        {
            if (check.IsCode(CardId.CardOfDemise))
                count++;
        }
        if (count == 2 && Bot.Hand.Count == 2 && Bot.GetSpellCountWithoutField() <= 2)
            return true;
        if (Card.IsCode(CardId.MacroCosmos) && Bot.HasInSpellZone(CardId.MacroCosmos)) return false;
        if (Card.IsCode(CardId.AntiSpellFragrance) && Bot.HasInSpellZone(CardId.AntiSpellFragrance)) return false;
        if (CardOfDemiseeff_used) return true;
        if (Card.IsCode(CardId.EvenlyMatched) && (Enemy.GetFieldCount() - Bot.GetFieldCount()) < 0) return false;
        if (Card.IsCode(CardId.AntiSpellFragrance) && Bot.HasInSpellZone(CardId.AntiSpellFragrance)) return false;
        if (Card.IsCode(CardId.MacroCosmos) && Bot.HasInSpellZone(CardId.MacroCosmos)) return false;
        if (Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster())
            return false;
        if (Card.IsCode(CardId.InfiniteImpermanence))
            return Bot.GetFieldCount() > 0 && Bot.GetSpellCountWithoutField() < 4;
        if (Card.IsCode(CardId.Scapegoat))
            return true;
        if (Card.HasType(CardType.Trap))
            return Bot.GetSpellCountWithoutField() < 4;
        if (Bot.HasInSpellZone(CardId.AntiSpellFragrance, true))
        {
            if (Card.IsCode(CardId.UpstartGoblin, CardId.PotOfDesires, CardId.PotOfDuality)) return true;
            if (Card.IsCode(CardId.CardOfDemise) && Bot.HasInSpellZone(CardId.CardOfDemise)) return false;
            if (Card.HasType(CardType.Spell))
                return Bot.GetSpellCountWithoutField() < 4;
        }
        return false;
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (attacker.IsCode(_CardId.EaterOfMillions) && (Bot.HasInMonstersZone(CardId.InspectBoarder) && eater_eff) && !attacker.IsDisabled())
        {
            attacker.RealPower = 9999;
            return true;
        }
        if (attacker.IsCode(_CardId.EaterOfMillions) && !Bot.HasInMonstersZone(CardId.InspectBoarder) && !attacker.IsDisabled())
        {
            attacker.RealPower = 9999;
            return true;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders) =>
        attackers.FirstOrDefault(c => c.IsCode(CardId.BirrelswordDragon, CardId.EaterOfMillions));

    public override bool OnSelectHand()
    {
        return true;
    }
}
