namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private protected bool PreferOuterMonsterZone()
    {
        if (Bot.MonsterZone[0] == null) AI.SelectPlace(Zones.z0);
        else if (Bot.MonsterZone[4] == null) AI.SelectPlace(Zones.z4);
        return true;
    }

    private protected bool CanFinishDirectly(int addedAttack = 0)
    {
        if (!Duel.MainPhase.CanBattlePhase || Enemy.GetMonsterCount() != 0
            || Enemy.HasInSpellZone(_CardId.SwordsOfRevealingLight, true, true))
            return false;

        long damage = addedAttack;
        foreach (var monster in Bot.MonsterZone)
            if (monster != null && monster.IsFaceup() && monster.IsAttack() && !monster.Attacked && monster.Attack > 0)
                damage += monster.Attack;
        return damage >= Enemy.LifePoints;
    }

    private protected bool FinishWithGagagaCowboy()
    {
        int damage = Bot.GetMonsterCount() >= 4 ? 1600 : 800;
        if (Enemy.LifePoints > damage) return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private protected bool CanSummonEaterOfMillions(int gryphon)
    {
        if (Enemy.HasInMonstersZone(gryphon, true) || Util.IsTurn1OrMain2()) return false;
        if (Bot.GetMonstersInMainZone().Count >= 5) return false;
        return Bot.ExtraDeck.Count >= 5 || Util.GetProblematicEnemyMonster() != null;
    }

    private protected bool BanishBattleOpponent()
    {
        var target = Enemy.BattlingMonster;
        if (target == null || Bot.BattlingMonster == null) return false;
        return !target.IsAttack() || Bot.BattlingMonster.Attack - target.GetDefensePower() < Enemy.LifePoints;
    }
}
