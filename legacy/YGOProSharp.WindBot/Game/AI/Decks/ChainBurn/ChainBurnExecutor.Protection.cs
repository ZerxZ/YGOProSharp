namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    private bool ThreateningRoareff()
    {
        if (lethalWithStrike) return UniqueFaceupSpell();

        if (DefaultOnBecomeTarget())
        {
            preventionUsed = true;
            return true;
        }
        if (preventionUsed || Duel.Phase != DuelPhase.BattleStart) return false;
        preventionUsed = true;
        return DefaultUniqueTrap();
    }

    private bool Wabokueff()
    {
        if (lethalWithStrike) return UniqueFaceupSpell();

        if (DefaultOnBecomeTarget())
        {
            linkuribohAvailable = false;
            preventionUsed = true;
            return true;
        }
        if (preventionUsed || Duel.Player == 0 || Duel.Phase != DuelPhase.BattleStart) return false;
        preventionUsed = true;
        linkuribohAvailable = false;
        return DefaultUniqueTrap();
    }

    private bool BattleFadereff()
    {
        if (Util.ChainContainsCard(CardId.BlazingMirrorForce) || Util.ChainContainsCard(CardId.MagicCylinder))
            return false;
        if (preventionUsed || Duel.Player == 0) return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        preventionUsed = true;
        return true;
    }

    private int EnemyAttackTotal() => GetTotalATK(Enemy.GetMonsters().Where(c => c.IsAttack()).ToList());

    private bool BlazingMirrorForceeff()
    {
        if (preventionUsed) return false;
        int attack = EnemyAttackTotal();
        if (attack / 2 >= Bot.LifePoints) return false;
        if (attack / 2 >= Enemy.LifePoints) return DefaultUniqueTrap();
        if (attack < 3000) return false;
        preventionUsed = true;
        return DefaultUniqueTrap();
    }

    private bool MagicCylindereff()
    {
        if (preventionUsed) return false;
        if (Bot.LifePoints <= Enemy.BattlingMonster.Attack) return DefaultUniqueTrap();
        if (Enemy.LifePoints <= Enemy.BattlingMonster.Attack) return DefaultUniqueTrap();
        if (Enemy.BattlingMonster.Attack > 1800) return DefaultUniqueTrap();
        return false;
    }
}
