namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool FairyTailSnowsummon()
    {
        ClientCard target = Util.GetBestEnemyMonster(true, true);
        if (target != null)
        {
            return true;
        }
        return false;
    }

    private bool FairyTailSnoweff()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(Util.GetBestEnemyMonster(true, true));
            return true;
        }

        if (Util.ChainContainsCard(CardId.FairyTailSnow) || Duel.Phase != DuelPhase.BattleStart) return false;
        bool preventLethal = Duel.Player == 1 && Bot.BattlingMonster == null && Enemy_atk >= Bot.LifePoints;
        bool canFinish = Duel.Player == 0 && Enemy.BattlingMonster == null && Enemy.LifePoints <= 1850;
        if (!preventLethal && !canFinish) return false;

        var grave = Bot.Graveyard;
        var cost = grave.Where(c => c.IsCode(CardId.GiantRex)).ToList();
        cost.AddRange(grave.Where(c => c.IsSpell() || c.IsTrap()));
        cost.AddRange(grave.Where(c => c.IsMonster()));
        AI.SelectCard(cost);
        AI.SelectNextCard(Util.GetBestEnemyMonster());
        return true;
    }
}
