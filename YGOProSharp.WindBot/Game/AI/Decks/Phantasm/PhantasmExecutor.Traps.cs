namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool PreventFeatherDustereff()
    {
        return Duel.LastChainPlayer == 1;
    }

    private bool GoToBattlePhase()
    {
        if (Enemy.GetMonsterCount() == 0)
        {
            if (Util.GetTotalAttackingMonsterAttack(0) >= Enemy.LifePoints)
            {
                return true;
            }
        }
        return false;
    }

    private bool PhantasmSprialBattleeff()
    {
        if (DefaultOnBecomeTarget() && Card.Location == CardLocation.SpellZone)
        {
            AI.SelectCard(Util.GetBestEnemyCard(false, true));
            return true;
        }
        if (Enemy.HasInSpellZone(CardId.EternalSoul))
        {
            AI.SelectCard(CardId.EternalSoul);
            return UniqueFaceupSpell();
        }
        if (Bot.UnderAttack && Bot.BattlingMonster != null && Bot.BattlingMonster.IsCode(CardId.MegalosmasherX))
        {
            AI.SelectCard(Enemy.BattlingMonster);
            return UniqueFaceupSpell();
        }
        if (Bot.GetMonsterCount() > 0 && !Bot.HasInSpellZone(CardId.SeaStealthAttack) &&
            Util.IsOneEnemyBetterThanValue(2000, false) && Duel.Phase == DuelPhase.BattleStart)
        {
            AI.SelectCard(Util.GetBestEnemyMonster(true, true));
            return UniqueFaceupSpell();
        }
        if (Util.GetProblematicEnemyCard(9999, true) != null)
        {
            if (Util.GetProblematicEnemyCard(9999, true).IsCode(CardId.ElShaddollWinda) &&
                !Util.GetProblematicEnemyCard(9999, true).IsDisabled())
                return false;
            AI.SelectCard(Util.GetProblematicEnemyCard(9999, true));
            return UniqueFaceupSpell();
        }
        return false;
    }

    private bool PhantasmSpiralPowereff()
    {
        if (DefaultOnBecomeTarget() && Card.Location == CardLocation.SpellZone) return true;
        if (Duel.Player == 0 || (Duel.Player == 1 && Bot.BattlingMonster != null))
        {
            if (Enemy.HasInMonstersZone(CardId.ElShaddollWinda))
            {
                AI.SelectCard(CardId.ElShaddollWinda);
                return UniqueFaceupSpell();
            }
            if (Enemy.HasInMonstersZone(CardId.SuperboltThunderDragon))
            {
                AI.SelectCard(CardId.SuperboltThunderDragon);
                return UniqueFaceupSpell();
            }
        }
        return DefaultInfiniteImpermanence() && UniqueFaceupSpell();
    }

    private bool DrowningMirrorForceeff()
    {
        int count = 0;
        foreach (ClientCard m in Enemy.GetMonsters())
        {
            if (m.IsAttack()) count++;
        }
        if (Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints)
            return true;
        return count >= 2;
    }

    private bool GozenMatcheff()
    {
        if (Bot.GetMonsterCount() >= 4 || Bot.HasInSpellZone(CardId.Scapegoat)) return false;
        if (DefaultOnBecomeTarget()) return true;
        int dark_count = 0;
        int Divine_count = 0;
        int Earth_count = 0;
        int Fire_count = 0;
        int Light_count = 0;
        int Water_count = 0;
        int Wind_count = 0;
        foreach (ClientCard m in Enemy.GetMonsters())
        {
            if (m.HasAttribute(CardAttribute.Dark)) dark_count++;
            if (m.HasAttribute(CardAttribute.Divine)) Divine_count++;
            if (m.HasAttribute(CardAttribute.Earth)) Earth_count++;
            if (m.HasAttribute(CardAttribute.Fire)) Fire_count++;
            if (m.HasAttribute(CardAttribute.Light)) Light_count++;
            if (m.HasAttribute(CardAttribute.Water)) Water_count++;
            if (m.HasAttribute(CardAttribute.Wind)) Wind_count++;
        }
        if (dark_count > 1) dark_count = 1;
        if (Divine_count > 1) Divine_count = 1;
        if (Earth_count > 1) Earth_count = 1;
        if (Fire_count > 1) Fire_count = 1;
        if (Light_count > 1) Light_count = 1;
        if (Water_count > 1) Water_count = 1;
        if (Wind_count > 1) Wind_count = 1;
        return ((dark_count + Divine_count + Earth_count + Fire_count + Light_count + Water_count + Wind_count) >= 2 && UniqueFaceupSpell());
    }

    private bool SkillDraineff()
    {
        if (Bot.LifePoints <= 1000) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard().Location == CardLocation.MonsterZone)
            return UniqueFaceupSpell();
        return false;
    }

    private bool Metaverseeff()
    {
        if (Duel.LastChainPlayer == 0) return false;
        if (!Bot.HasInSpellZone(CardId.PacifisThePhantasmCity))
        {
            AI.SelectOption(1);
            return UniqueFaceupSpell();
        }
        else
        {
            AI.SelectOption(0);
            return UniqueFaceupSpell();
        }
    }
}
