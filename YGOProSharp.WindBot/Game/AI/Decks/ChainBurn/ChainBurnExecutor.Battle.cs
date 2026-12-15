namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    public int GetTotalATK(IList<ClientCard> list)
    {
        int atk = 0;
        foreach (ClientCard c in list)
        {
            if (c == null) continue;
            atk += c.Attack;
        }
        return atk;
    }

    public bool Has_prevent_list_0(int id)
    {
        return (
                id == CardId.Waboku ||
                id == CardId.ThreateningRoar ||
                id == CardId.MagicCylinder ||
                id == CardId.BlazingMirrorForce ||
                id == CardId.RingOfDestruction
               );
    }

    public bool Has_prevent_list_1(int id)
    {
        return (id == CardId.SandaionTheTimelord ||
                id == CardId.BattleFader ||
                id == CardId.MichionTimelord
               );
    }

    private bool Linkuriboheff()
    {
        if (!linkuribohAvailable) return false;
        int damage = EnemyAttackTotal() / 2;
        if (Enemy.BattlingMonster != null)
        {
            if (Enemy.BattlingMonster.Attack > 1800 && Bot.HasInSpellZone(CardId.MagicCylinder)) return false;
        }
        if (damage >= Bot.LifePoints && Bot.HasInSpellZone(CardId.BlazingMirrorForce))
            return true;
        if (damage >= Enemy.LifePoints && Bot.HasInSpellZone(CardId.BlazingMirrorForce))
            return false;
        if (Util.GetLastChainCard() == null) return true;
        if (Util.GetLastChainCard().IsCode(CardId.Linkuriboh)) return false;
        return true;
    }

    public bool MonsterRepos()
    {
        if (Card.IsFacedown() && !Card.IsCode(CardId.DiceJar))
            return true;
        return base.DefaultMonsterRepos();
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (attacker.IsCode(CardId.Linkuriboh) && defender.IsFacedown()) return false;
        if (attacker.IsCode(CardId.SandaionTheTimelord) && !attacker.IsDisabled())
        {
            attacker.RealPower = 9999;
            return true;
        }
        if (attacker.IsCode(CardId.MichionTimelord) && !attacker.IsDisabled())
        {
            attacker.RealPower = 9999;
            return true;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }
}
