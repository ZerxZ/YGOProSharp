namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool MonsterRepos()
    {
        if (Card.Level >= 5)
        {
            foreach (ClientCard s in Bot.GetSpells())
            {
                if (s.IsFaceup() && s.IsCode(CardId.SeaStealthAttack) &&
                    Bot.HasInSpellZone(CardId.PacifisThePhantasmCity) &&
                    Card.IsAttack())
                    return false;
            }
        }
        if (Card.IsCode(CardId.EaterOfMillions) && !Card.IsDisabled() && Card.IsAttack())
            return false;
        return DefaultMonsterRepos();
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (attacker.IsCode(CardId.PacifisThePhantasmCity + 1) && defender.IsCode(CardId.EaterOfMillions))
        {
            if (attacker.RealPower >= defender.RealPower) return true;
        }
        if (attacker.Level >= 5)
        {
            foreach (ClientCard s in Bot.GetSpells())
            {
                if (s.IsFaceup() && s.IsCode(CardId.SeaStealthAttack) && Bot.HasInSpellZone(CardId.PacifisThePhantasmCity))
                {
                    attacker.RealPower = 9999;
                    if (defender.IsCode(CardId.EaterOfMillions)) return true;
                }

            }
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders) =>
        attackers.FirstOrDefault(c => c.IsCode(CardId.EaterOfMillions));

    public override bool OnSelectHand()
    {
        return true;
    }
}
