namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool GlowUpBulbeff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        IList<ClientCard> check = Bot.GetMonstersInExtraZone();
        foreach (ClientCard monster in check)
            if (monster.HasType(CardType.Fusion)) return false;
        if (Bot.HasInMonstersZone(CardId.Lumina) ||
           Bot.HasInMonstersZone(CardId.FairyTailSnow) ||
           Bot.HasInMonstersZone(CardId.KeeperOfDragonicMagic) ||
           Bot.HasInMonstersZone(CardId.SouleatingOviraptor) ||
           Bot.HasInMonstersZone(CardId.GiantRex) ||
           Bot.HasInMonstersZone(CardId.Raiden)
           )
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool TG_WonderMagicianeff()
    {
        return true;
    }

    private bool ScarlightRedDragonsp()
    {
        return false;
    }

    private bool ScarlightRedDragoneff()
    {
        IList<ClientCard> targets = new List<ClientCard>();
        ClientCard target1 = Util.GetBestEnemyMonster();
        if (target1 != null)
        {
            targets.Add(target1);
            AI.SelectCard(targets);
            return true;
        }
        return false;
    }

    private bool CrystalWingSynchroDragoneff()
    {
        return Duel.LastChainPlayer != 0;
    }

    private bool RedWyvernsp()
    {
        return false;
    }

    private bool RedWyverneff()
    {
        IList<ClientCard> check = Enemy.GetMonsters();
        ClientCard best = null;
        foreach (ClientCard monster in check)
        {
            if (monster.Attack >= 2400) best = monster;
        }
        if (best != null)
        {
            AI.SelectCard(best);
            return true;
        }
        return false;
    }

    private bool CoralDragoneff()
    {
        if (Card.Location != CardLocation.MonsterZone)
            return true;
        IList<ClientCard> targets = new List<ClientCard>();

        ClientCard target1 = Util.GetBestEnemyMonster();
        if (target1 != null)
            targets.Add(target1);
        ClientCard target2 = Util.GetBestEnemySpell();
        if (target2 != null)
            targets.Add(target2);
        else if (Util.IsChainTarget(Card) || Util.GetProblematicEnemySpell() != null)
        {
            AI.SelectCard(targets);
            return true;
        }
        else if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Util.IsOneEnemyBetterThanValue(2400, true))
        {
            AI.SelectCard(targets);
            return true;
        }
        return false;
    }
}
