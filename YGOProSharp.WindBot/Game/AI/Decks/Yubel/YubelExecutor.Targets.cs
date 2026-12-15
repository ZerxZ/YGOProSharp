namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private const int SetcodePhantom = 0xdb;
    private const int SetcodeOrcust = 0x11b;
    private const int SetcodeHorus = 0x19d;
    private static readonly int[] IgnoreForRemoval = [50005218, 6767771];

    private static readonly int[] DangerousInGrave = [99937011, 63542003, 9411399, 28954097, 30680659];

    public bool CheckAtAdvantage() =>
        GetProblematicEnemyMonster() == null && Bot.GetMonsters().Any(card => card.IsFaceup());

    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        var result = Enemy.Graveyard.GetMatchingCards(card => (!onlyMonster || card.IsMonster())
            && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantom) || card.HasSetcode(SetcodeHorus))).ToList();
        result.AddRange(Enemy.Graveyard.GetMatchingCards(card => DangerousInGrave.Contains(card.Id)));
        return result;
    }

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        // 先按威胁类别，再比较攻击力。同分保留场上顺序。
        ClientCard best = null;
        int bestRank = int.MaxValue;
        foreach (var card in Enemy.MonsterZone)
        {
            if (card == null || (!ignoreCurrentDestroy && _removalTargets.Contains(card))
                || !CheckCanBeTargeted(card, canBeTarget, selfType)) continue;
            int rank = ThreatRank(card);
            if (rank == int.MaxValue)
            {
                if (attack < 0 || !card.IsAttack()) continue;
                if (attack == 0) attack = Util.GetBestAttack(Bot);
                int power = card.GetDefensePower();
                if (power <= 0 || power < attack) continue;
            }
            if (best == null || rank < bestRank || (rank == bestRank && card.Attack > best.Attack))
            {
                best = card;
                bestRank = rank;
            }
        }
        return best;
    }

    private static int ThreatRank(ClientCard card)
    {
        if (card.Data != null)
        {
            if (card.IsFaceup())
            {
                if (card.IsFloodgate()) return 0;
                if (card.IsMonsterDangerous()) return 1;
                if (card.IsMonsterInvincible()) return 2;
            }
            if (card.EquipCards.Count > 0) return 3;
        }
        return IsExtraDeckOrRitualThreat(card) ? 4 : int.MaxValue;
    }

    private static bool IsExtraDeckOrRitualThreat(ClientCard card) =>
        card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
        || (card.HasType(CardType.Link) && card.LinkCount >= 2);

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
    {
        if (card == null) return true;
        if (canBeTarget)
        {
            if (card.IsShouldNotBeTarget()) return false;
            if (((int)selfType & (int)CardType.Monster) > 0 && card.IsShouldNotBeMonsterTarget()) return false;
            if (((int)selfType & (int)CardType.Spell) > 0 && card.IsShouldNotBeSpellTrapTarget()) return false;
            if (((int)selfType & (int)CardType.Trap) > 0 && (card.IsShouldNotBeSpellTrapTarget() && !card.IsDisabled())) return false;
        }
        return true;
    }

    public bool CheckShouldNotIgnore(ClientCard cards, bool ignore = false)
    {
        return !ignore || (!_removalTargets.Contains(cards) && !_negateTargets.Contains(cards));
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        List<ClientCard> targets = [];
        bool CanPick(ClientCard card) => !_removalTargets.Contains(card)
            && CheckCanBeTargeted(card, canBeTarget, selfType);

        // 先处理封锁效果，再按战斗威胁排序。按原场上顺序打破同攻击力的平局。
        var monsters = Enemy.GetMonsters().Where(CanPick).OrderByDescending(c => c.Attack).ToList();
        void AddFaceUp(Func<ClientCard, bool> matches)
        {
            foreach (var card in monsters)
                if (card.Data != null && card.IsFaceup() && !targets.Contains(card) && matches(card))
                    targets.Add(card);
        }

        AddFaceUp(c => c.IsFloodgate());
        var floodgates = Enemy.GetSpells().Where(c => c.Data != null && c.IsFaceup() && c.IsFloodgate() && CanPick(c)).ToList();
        if (floodgates.Count > 0) targets.AddRange(Util.ShuffleList(floodgates));

        if (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2))
            AddFaceUp(c => c.IsMonsterDangerous());
        AddFaceUp(c => c.IsMonsterInvincible());

        foreach (var card in monsters)
            if (!targets.Contains(card) && IsExtraDeckOrRitualThreat(card))
                targets.Add(card);

        if (!ignoreSpells)
        {
            var spells = Enemy.GetSpells().Where(c => c.IsFaceup() && CanPick(c)
                && c.HasType(CardType.Equip | CardType.Pendulum | CardType.Field | CardType.Continuous)
                && !IgnoreForRemoval.Contains(c.Id)).ToList();
            if (spells.Count > 0) targets.AddRange(Util.ShuffleList(spells));
        }
        return targets;
    }

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        List<ClientCard> targetList = GetProblematicEnemyCardList(canBeTarget, selfType: selfType);
        List<ClientCard> enemyMonster = Enemy.GetMonsters().Where(card => card.IsFaceup() && !targetList.Contains(card)
            && (!ignoreCurrentDestroy || !_removalTargets.Contains(card))).ToList();
        enemyMonster.Sort(CardContainer.CompareCardAttack);
        enemyMonster.Reverse();
        targetList.AddRange(enemyMonster);
        targetList.AddRange(Util.ShuffleList(Enemy.GetSpells().Where(card => !ignoreCurrentDestroy || !_removalTargets.Contains(card)).ToList()));
        var faceDown = Enemy.GetMonsters().Where(c => c.IsFacedown() && (!ignoreCurrentDestroy || !_removalTargets.Contains(c)));
        targetList.AddRange(Util.ShuffleList(faceDown.ToList()));

        return targetList;
    }

    public List<ClientCard> GetMonsterListForTargetNegate(bool canBeTarget = false, CardType selfType = 0)
    {
        List<ClientCard> resultList = new List<ClientCard>();
        if (CheckWhetherNegated())
        {
            return resultList;
        }

        ClientCard target = Enemy.MonsterZone.FirstOrDefault(card => card?.Data != null
                && card.IsMonsterShouldBeDisabledBeforeItUseEffect() && card.IsFaceup() && !card.IsShouldNotBeTarget()
                && CheckCanBeTargeted(card, canBeTarget, selfType)
                && !_negateTargets.Contains(card));
        if (target != null)
        {
            resultList.Add(target);
        }

        foreach (ClientCard chainingCard in Duel.CurrentChain)
        {
            if (chainingCard.Location == CardLocation.MonsterZone && chainingCard.Controller == 1 && !chainingCard.IsDisabled()
            && CheckCanBeTargeted(chainingCard, canBeTarget, selfType) && !_negateTargets.Contains(chainingCard))
            {
                resultList.Add(chainingCard);
            }
        }

        return resultList;
    }

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false)
    {
        ClientCard card = GetProblematicEnemyMonster(0, canBeTarget);
        if (card != null) return card;
        card = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
        if (card != null) return card;
        List<ClientCard> monsters = Enemy.GetMonsters().Where(c => !canBeTarget || !c.IsShouldNotBeTarget()).ToList();
        if (monsters.Count > 0 && !onlyFaceup) return Util.ShuffleList(monsters)[0];
        return null;
    }

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false)
    {
        List<ClientCard> problemEnemySpellList = Enemy.SpellZone.Where(c => c?.Data != null
            && c.IsFloodgate() && c.IsFaceup() && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        if (problemEnemySpellList.Count > 0)
        {
            return Util.ShuffleList(problemEnemySpellList)[0];
        }

        List<ClientCard> spells = Enemy.GetSpells().Where(card => !(card.IsFaceup() && card.IsCode(_CardId.EvenlyMatched))).ToList();

        var faceUpList = spells.Where(c => c.IsFaceup()
            && c.HasType(CardType.Continuous | CardType.Field | CardType.Pendulum)).ToList();
        if (faceUpList.Count > 0)
        {
            return Util.ShuffleList(faceUpList)[0];
        }

        if (spells.Count > 0 && !onlyFaceup)
        {
            return Util.ShuffleList(spells)[0];
        }

        return null;
    }

    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false)
    {
        ClientCard card = GetBestEnemyMonster(onlyFaceup, canBeTarget);
        if (card != null) return card;

        card = GetBestEnemySpell(onlyFaceup, canBeTarget);
        if (card != null) return card;

        if (checkGrave && Enemy.Graveyard.Count > 0)
        {
            List<ClientCard> graveMonsterList = Enemy.Graveyard.GetMatchingCards(c => c.IsMonster()).ToList();
            if (graveMonsterList.Count > 0)
            {
                graveMonsterList.Sort(CardContainer.CompareCardAttack);
                graveMonsterList.Reverse();
                return graveMonsterList[0];
            }
            return Util.ShuffleList(Enemy.Graveyard.ToList())[0];
        }

        return null;
    }
}
