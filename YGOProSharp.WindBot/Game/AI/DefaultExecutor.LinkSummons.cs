namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    // 先按素材离场后的场面检查格位，失败时不登记预选。
    private protected bool TrySelectLinkMaterials(IList<ClientCard> materials, bool requireExtraZone = false)
    {
        if (materials == null || materials.Count == 0)
            return false;
        int available = Util.GetBotAvailZonesForLink(materials);
        if (requireExtraZone)
            available &= Zones.ExtraMonsterZones;
        if (available == 0)
            return false;
        AI.SelectMaterials(materials);
        if (requireExtraZone)
            AI.SelectPlace(available);
        return true;
    }

    private protected List<ClientCard> LittleKnightMaterials(IList<ClientCard> candidates, bool useRemoval)
    {
        // 除外效果需要至少一只融合、同调、超量或连接怪兽作为素材。
        const CardType extra = CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link;
        var pairs = LinkMaterialSearch.Enumerate(candidates, 2, 2, 2,
            card => card.HasType(CardType.Effect) && (!card.HasType(CardType.Link) || card.LinkCount <= 2));
        return pairs.FirstOrDefault(pair => (!useRemoval || pair.Any(card => card.HasType(extra)))
            && Util.GetBotAvailZonesForLink(pair) != 0) ?? [];
    }

    private protected int MaterialAttackCost(List<ClientCard> materials, List<ClientCard> summonedThisTurn)
    {
        if (Util.IsTurn1OrMain2())
            return 0;
        int attack = 0;
        foreach (var card in materials)
            if (card.IsAttack() || !summonedThisTurn.Contains(card))
                attack += card.Attack;
        return attack;
    }

    // 只在整组素材齐全后提交选择，避免下一条召唤规则读到上一次尝试留下的指令。
    private protected bool SummonLinkFour(IList<int> linkTwos, Func<ClientCard, bool> otherMaterial)
    {
        var monsters = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)).ToList();
        foreach (var linkTwo in monsters.Where(card => card.IsCode(linkTwos)))
        {
            var partners = LinkMaterialSearch.Enumerate(monsters, 2, 2, 2,
                card => card != linkTwo && otherMaterial(card));
            foreach (var pair in partners)
                if (TrySelectLinkMaterials([linkTwo, .. pair]))
                    return true;
        }
        return false;
    }

    private protected bool SummonLinkuriboh(params int[] preserve)
    {
        foreach (var card in Bot.GetFaceupMonsters())
            if (card.Level == 1 && !card.IsCode(preserve) && TrySelectLinkMaterials([card]))
                return true;
        return false;
    }

    private protected bool SummonKnightmare(int cerberus, int phoenix, int preserve = 0)
    {
        if (Bot.HasInMonstersZone(cerberus) || Bot.HasInMonstersZone(phoenix))
            return false;
        var candidates = Bot.GetFaceupMonsters().Where(c => preserve == 0 || !c.IsCode(preserve)).ToList();

        // 梦幻崩影的两只素材必须不同名。
        static int Name(ClientCard card) => card.Alias != 0 ? card.Alias : card.Id;
        foreach (var first in candidates.Where(c => c.Level == 1))
            foreach (var second in candidates)
                if (Name(first) != Name(second) && TrySelectLinkMaterials([first, second]))
                    return true;
        return false;
    }

    private protected bool SummonAttributeLink(int linkId, CardAttribute attribute, Func<ClientCard, bool> eligible,
        bool allowLevelOneInLinkedZones = false, bool requireBoth = true)
    {
        if (Bot.HasInMonstersZone(linkId))
            return false;

        // 灵使只需一只对应属性的怪兽，优先使用两只同属性的素材。
        var candidates = Bot.GetFaceupMonsters().Where(eligible)
            .OrderByDescending(card => card.HasAttribute(attribute)).ToList();
        foreach (var pair in LinkMaterialSearch.Enumerate(candidates, 2, 2, 2))
        {
            if (!pair[0].HasAttribute(attribute) || requireBoth && !pair[1].HasAttribute(attribute))
                continue;
            int zones = Util.GetBotAvailZonesForLink(pair);
            if (zones == 0)
                continue;

            AI.SelectMaterials(pair);
            bool Clear(int i) => Bot.MonsterZone[i] == null || pair.Contains(Bot.MonsterZone[i])
                || allowLevelOneInLinkedZones && Bot.MonsterZone[i].Level == 1;
            if ((zones & Zones.z5) != 0 && (Clear(0) && Clear(2) || (zones & Zones.z6) == 0))
                AI.SelectPlace(Zones.z5);
            else if ((zones & Zones.z6) != 0)
                AI.SelectPlace(Zones.z6);
            return true;
        }
        return false;
    }

    private protected bool UseBorrelsword(int id)
    {
        if (ActivateDescription != Util.GetStringId(id, 0)) return true;

        // 转守效果不能选择连接怪兽，直接攻击时也可能没有交战对象。
        bool Valid(ClientCard c) => c != null && c.IsAttack() && !c.HasType(CardType.Link)
            && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget();
        ClientCard target = null;
        if (Util.IsChainTarget(Card))
            target = Enemy.GetMonsters().Where(Valid).MaxBy(c => c.Attack);
        if (target == null && Duel.Player == 1 && Bot.BattlingMonster is { } own
            && Enemy.BattlingMonster is { } enemy && Valid(enemy)
            && (own == Card || enemy.Attack - own.Attack >= Bot.LifePoints))
            target = enemy;
        if (target == null && Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStart)
            target = Enemy.GetMonsters().FirstOrDefault(Valid);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private protected bool UseBorreload()
    {
        if (ActivateDescription == -1 && Duel.Phase is DuelPhase.BattleStart or DuelPhase.End)
        {
            var opponent = Enemy.BattlingMonster;
            return opponent == null || !opponent.IsAttack() || Card.Attack - opponent.Attack < Enemy.LifePoints;
        }
        var best = Util.GetBestEnemyMonster(true);
        var weakest = Bot.GetMonsters().GetLowestAttackMonster();
        if (best == null || best.IsFacedown() || weakest == null || weakest.IsFacedown()
            || best.Attack < weakest.RealPower) return false;
        AI.SelectCard(best);
        return true;
    }
}
