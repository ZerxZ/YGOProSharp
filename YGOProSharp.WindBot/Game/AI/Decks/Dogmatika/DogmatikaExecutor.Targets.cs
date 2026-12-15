namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false)
    {
        List<ClientCard> floodagateList = Enemy.GetMonsters().Where(c => c?.Data != null &&
            c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).ToList();
        if (floodagateList.Count() > 0)
        {
            floodagateList.Sort(CardContainer.CompareCardAttack);
            floodagateList.Reverse();
            return floodagateList[0];
        }

        List<ClientCard> dangerList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterDangerous() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).ToList();
        if (dangerList.Count() > 0)
        {
            dangerList.Sort(CardContainer.CompareCardAttack);
            dangerList.Reverse();
            return dangerList[0];
        }

        List<ClientCard> invincibleList = Enemy.MonsterZone.Where(c => c?.Data != null &&
            c.IsMonsterInvincible() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).ToList();
        if (invincibleList.Count() > 0)
        {
            invincibleList.Sort(CardContainer.CompareCardAttack);
            invincibleList.Reverse();
            return invincibleList[0];
        }

        if (attack >= 0)
        {
            if (attack == 0)
                attack = Util.GetBestAttack(Bot);
            List<ClientCard> betterList = Enemy.MonsterZone.GetMonsters()
                .Where(card => card.GetDefensePower() >= attack && card.GetDefensePower() > 0 && card.IsAttack() && (!canBeTarget || !card.IsShouldNotBeTarget())
                && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList();
            if (betterList.Count() > 0)
            {
                betterList.Sort(CardContainer.CompareCardAttack);
                betterList.Reverse();
                return betterList[0];
            }
        }
        return null;
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreNormalSpell = false) =>
        RankEnemyThreats(canBeTarget, ignoreNormalSpell);

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false, bool ignoreCurrentDestroy = false)
    {
        ClientCard card = GetProblematicEnemyMonster(0, canBeTarget, ignoreCurrentDestroy);
        if (card != null)
            return card;

        card = Enemy.MonsterZone.Where(c => c?.Data != null && c.HasType(CardType.Monster) && c.IsFaceup()
            && !(canBeTarget && c.IsShouldNotBeTarget()) && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c)))
            .OrderByDescending(c => c.Attack).FirstOrDefault();
        if (card != null)
            return card;

        List<ClientCard> monsters = Enemy.GetMonsters().Where(c => (!canBeTarget || !c.IsShouldNotBeTarget())
            && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c))).ToList();

        if (monsters.Count() > 0 && !onlyFaceup)
            return Util.ShuffleList(monsters)[0];

        return null;
    }

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false) =>
        ChooseEnemySpell(onlyFaceup, canBeTarget, includeEquip: true);
    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false) =>
        GetBestEnemyMonster(onlyFaceup, canBeTarget)
        ?? GetBestEnemySpell(onlyFaceup, canBeTarget)
        ?? (checkGrave ? ChooseEnemyGraveCard() : null);

    /// <summary>
    /// check enemy's dangerous card in grave
    /// </summary>
    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
            (!onlyMonster || card.IsMonster()) && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantom))).ToList();
        List<int> dangerMonsterIdList = new List<int>{
            99937011, 63542003, 9411399, 28954097, 30680659, CardId.PSYFramelordOmega
        };
        result.AddRange(Enemy.Graveyard.GetMatchingCards(card => dangerMonsterIdList.Contains(card.Id)));
        return result;
    }

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool targetKnightmare = true, bool ignoreCurrentDestroy = false)
    {
        List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
            && !card.IsCode(CardId.KnightmareCorruptorIblee) && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => !ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)).ToList()));
        targetList.AddRange(Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFacedown() && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList()));
        if (targetKnightmare)
        {
            List<ClientCard> enemyKnightmare = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card) && card.IsCode(CardId.KnightmareCorruptorIblee)
                && (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card))).ToList();
            targetList.AddRange(enemyKnightmare);
        }

        return targetList;
    }

    public List<ClientCard> GetMonsterListForTargetNegate(bool canBeMonsterTarget = false, bool canBeTrapTarget = false) =>
        CheckWhetherNegated() ? [] : FindNegateTargets(currentNegateMonsterList, canBeMonsterTarget, canBeTrapTarget);
}
