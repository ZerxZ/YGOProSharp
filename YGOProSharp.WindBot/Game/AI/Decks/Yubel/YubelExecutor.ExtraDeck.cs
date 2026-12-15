using WindBot.Game.AI.Decks.Yubel;

namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private bool AlmirajSummon()
    {
        var monsters = Bot.GetMonsters();
        if (monsters.Count != 1 || !monsters[0].IsCode(CardId.DARK_BECKONING_BEAST)) return false;
        AI.SelectMaterials(monsters[0]);
        return true;
    }

    private bool SelectLinkPair(bool keepYama = false)
    {
        var materials = YubelMaterials.LinkPair(Bot, keepYama);
        if (materials.Length != 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool ActLittleKnight()
    {
        if (ActivateDescription == Util.GetStringId(CardId.SP_LITTLE_KNIGHT, 1))
            return EscapeWithLittleKnight();
        if (ActivateDescription != -1 && ActivateDescription != Util.GetStringId(CardId.SP_LITTLE_KNIGHT, 0))
            return false;

        // 优先除外会封锁展开的卡。
        var targets = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
        targets.AddRange(GetDangerousCardinEnemyGrave());
        targets.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
        targets.AddRange(Enemy.Graveyard.Where(c => c.IsMonster()).OrderByDescending(c => c.Attack));
        targets.AddRange(Enemy.Graveyard.Where(c => !c.IsMonster()));
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool EscapeWithLittleKnight()
    {
        var monsters = Bot.GetMonsters();
        var ally = monsters.FirstOrDefault(c => Duel.ChainTargets.Contains(c) && !_escapeTargets.Contains(c));
        if (ally == null)
        {
            if (Duel.Player != 1) return false;
            ally = monsters.Where(c => c.IsAttack()).MinBy(c => c.Attack);
            if (ally == null || !Util.IsOneEnemyBetterThanValue(ally.Attack, true)) return false;
        }

        ClientCard second;
        if (Enemy.GetMonsterCount() > 0)
        {
            second = GetBestEnemyMonster(onlyFaceup: true, canBeTarget: true);
            if (second == null) return false;
            _removalTargets.Add(second);
        }
        else
        {
            monsters.Remove(ally);
            if (monsters.Count == 0) return false;
            monsters.Sort(CompareUsableAttack);
            second = monsters[0];
            _escapeTargets.Add(second);
        }
        _escapeTargets.Add(ally);
        AI.SelectCard(ally);
        AI.SelectNextCard(second);
        return true;
    }

    public int CompareUsableAttack(ClientCard cardA, ClientCard cardB)
    {
        if (cardA == null) return cardB == null ? 0 : -1;
        if (cardB == null) return 1;
        int order = cardA.Attack.CompareTo(cardB.Attack);
        return order == 0 ? CardContainer.CompareCardLevel(cardA, cardB) : order;
    }

    private bool SummonPhantom()
    {
        int[] secondMaterial =
        [
            CardId.YUBEL_TERROR_INCARNATE, CardId.YUBEL, CardId.DARK_BECKONING_BEAST,
            CardId.CHAOS_SUMMONING_BEAST, CardId.SPIRIT_OF_YUBEL
        ];
        if (!Bot.HasInGraveyard(secondMaterial)) return false;

        // 第一张必须是尤贝尔怪兽。
        if (Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.YUBEL_TERROR_INCARNATE))
        {
            AI.SelectCard(CardId.YUBEL_TERROR_INCARNATE);
        }
        else if (Bot.HasInMonstersZoneOrInGraveyard(CardId.YUBEL))
        {
            AI.SelectCard(CardId.YUBEL);
        }
        else if (Bot.HasInGraveyard(CardId.SPIRIT_OF_YUBEL))
        {
            AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        }
        else
        {
            return false;
        }

        AI.SelectNextCard(secondMaterial);
        return true;
    }

    private bool ActVarudras()
    {
        if (CheckWhetherNegated()) return false;
        int first = Util.GetStringId(CardId.VARUDASN_FINAL_BRINGER, 1);
        int second = Util.GetStringId(CardId.VARUDASN_FINAL_BRINGER, 2);
        // 无效发动和战斗开始时破坏共用描述，依靠当前连锁区分。
        if (ActivateDescription == first && Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count > 0)
            return CheckLastChainShouldNegated();
        if (ActivateDescription != first && ActivateDescription != second && ActivateDescription != -1)
            return false;

        var targets = GetNormalEnemyTargetList(true, true);
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool ShouldVarudrasDetachForPop(ClientCard target)
    {
        if (target == null) return false;
        if (target.IsFloodgate() || target.IsMonsterDangerous() || target.IsMonsterInvincible()) return true;

        return YubelMaterials.RemovalPriority(target) >= 3000;
    }
}
