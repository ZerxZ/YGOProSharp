namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false)
    {
        List<ClientCard> floodagateList = Enemy.GetMonsters().Where(c => c?.Data != null &&
            c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (floodagateList.Count > 0)
        {
            floodagateList.Sort(CardContainer.CompareCardAttack);
            floodagateList.Reverse();
            return floodagateList[0];
        }

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterDangerous() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (dangerList.Count > 0)
        {
            dangerList.Sort(CardContainer.CompareCardAttack);
            dangerList.Reverse();
            return dangerList[0];
        }

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterInvincible() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (invincibleList.Count > 0)
        {
            invincibleList.Sort(CardContainer.CompareCardAttack);
            invincibleList.Reverse();
            return invincibleList[0];
        }

        if (attack == 0)
            attack = Util.GetBestAttack(Bot);
        List<ClientCard> betterList = Enemy.MonsterZone.GetMonsters()
            .Where(card => card.GetDefensePower() >= attack && card.IsAttack() && (!canBeTarget || !card.IsShouldNotBeTarget())).ToList();
        if (betterList.Count > 0)
        {
            betterList.Sort(CardContainer.CompareCardAttack);
            betterList.Reverse();
            return betterList[0];
        }
        return null;
    }

    public ClientCard GetProblematicEnemyCard(bool canBeTarget = false)
    {
        List<ClientCard> floodagateList = Enemy.MonsterZone.Where(c => c?.Data != null && !removeChosenList.Contains(c) &&
            c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (floodagateList.Count > 0)
        {
            floodagateList.Sort(CardContainer.CompareCardAttack);
            floodagateList.Reverse();
            return floodagateList[0];
        }

        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null && !removeChosenList.Contains(c)
            && c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (problemEnemySpellList.Count > 0)
        {
            return Util.ShuffleList(problemEnemySpellList)[0];
        }

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null && !removeChosenList.Contains(c)
            && c.IsMonsterDangerous() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (dangerList.Count > 0
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
        {
            dangerList.Sort(CardContainer.CompareCardAttack);
            dangerList.Reverse();
            return dangerList[0];
        }

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null && !removeChosenList.Contains(c)
            && c.IsMonsterInvincible() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (invincibleList.Count > 0)
        {
            invincibleList.Sort(CardContainer.CompareCardAttack);
            invincibleList.Reverse();
            return invincibleList[0];
        }

        List<ClientCard> enemyMonsters = Enemy.GetMonsters().Where(c => !removeChosenList.Contains(c)).ToList();
        if (enemyMonsters.Count > 0)
        {
            enemyMonsters.Sort(CardContainer.CompareCardAttack);
            enemyMonsters.Reverse();
            foreach (ClientCard target in enemyMonsters)
            {
                if (target.HasType(CardType.Fusion) || target.HasType(CardType.Ritual) || target.HasType(CardType.Synchro) || target.HasType(CardType.Xyz) || (target.HasType(CardType.Link) && target.LinkCount >= 2))
                {
                    if (!canBeTarget || !(target.IsShouldNotBeTarget() || target.IsShouldNotBeMonsterTarget())) return target;
                }
            }
        }

        List<ClientCard> spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !removeChosenList.Contains(c)
            && (c.HasType(CardType.Equip) || c.HasType(CardType.Pendulum) || c.HasType(CardType.Field) || c.HasType(CardType.Continuous)))
            .ToList();
        if (spells.Count > 0)
        {
            return Util.ShuffleList(spells)[0];
        }

        return null;
    }

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false)
    {
        ClientCard card = GetProblematicEnemyMonster(0, canBeTarget);
        if (card != null)
            return card;

        card = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
        if (card != null)
            return card;

        List<ClientCard> monsters = Enemy.GetMonsters().Where(c => !canBeTarget || !c.IsShouldNotBeTarget()).ToList();

        if (monsters.Count > 0 && !onlyFaceup)
            return Util.ShuffleList(monsters)[0];

        return null;
    }

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false) =>
        ChooseEnemySpell(onlyFaceup, canBeTarget, includeEquip: false);
    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false) =>
        GetBestEnemyMonster(onlyFaceup, canBeTarget)
        ?? GetBestEnemySpell(onlyFaceup, canBeTarget)
        ?? (checkGrave ? ChooseEnemyGraveCard() : null);
}
