namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    public bool Ring_act()
    {
        if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard() != null) return false;
        ClientCard target = Util.GetProblematicEnemyMonster();
        if (target == null && Util.IsChainTarget(Card))
        {
            target = Util.GetBestEnemyMonster(true, true);
        }
        if (target != null)
        {
            if (Bot.LifePoints <= target.Attack) return false;
            AI.SelectCard(target);
            return true;
        }
        return false;
    }

    private bool SectetBarreleff() => ShouldBurn(Enemy.GetFieldHandCount(), 200, 8);
    private bool SecretBlasteff() => ShouldBurn(Enemy.GetFieldCount(), 300, 5);
    private bool OjamaTrioeff() => useOjamaTrio;

    private bool JustDessertseff() => ShouldBurn(EnemyMainMonsterCount, 500, 3, includeExactDamage: true);

    private bool ShouldBurn(int count, int damagePerCard, int threshold, bool includeExactDamage = false)
    {
        if (DefaultOnBecomeTarget()) return true;
        if (Duel.Player == 0) return false;
        if (lethalWithStrike) return UniqueFaceupSpell();
        if (lethalWithoutStrike) return true;
        int damage = count * damagePerCard;
        if (Enemy.LifePoints < damage || (includeExactDamage && Enemy.LifePoints == damage)) return true;
        if (CanUseOjamaTrio() && count + 3 >= threshold)
        {
            useOjamaTrio = true;
            return true;
        }
        return count >= threshold;
    }

    private bool ChainStrikeeff()
    {
        if (lethalWithoutStrike || lethalWithStrike || DefaultOnBecomeTarget()) return true;
        int chain = Duel.CurrentChain.Count;
        return (strikeCount >= 2 && chain >= 2) || Enemy.LifePoints <= (chain + 1) * 400 || chain >= 3;
    }

    private bool Ceasefireeff()
    {
        if (Enemy.GetMonsterCount() >= 3) return true;
        if (DiceJarfacedown()) return false;
        if ((Bot.GetMonsterCount() + Enemy.GetMonsterCount()) >= 4) return true;
        return false;
    }
}
