namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    // 只在整组素材齐全后提交选择，避免下一条召唤规则读到上一次尝试留下的指令。
    private protected bool SummonLinkFour(IList<int> linkTwos, Func<ClientCard, bool> otherMaterial)
    {
        var monsters = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)).ToList();
        var linkTwo = monsters.FirstOrDefault(c => c.IsCode(linkTwos));
        if (linkTwo == null) return false;
        var partners = monsters.Where(c => c != linkTwo && otherMaterial(c)).Distinct().Take(2).ToList();
        if (partners.Count < 2) return false;
        AI.SelectMaterials([linkTwo, .. partners]);
        return true;
    }

    private protected bool SummonLinkuriboh(params int[] preserve)
    {
        var material = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && c.Level == 1 && !c.IsCode(preserve));
        if (material == null) return false;
        AI.SelectMaterials(material);
        return true;
    }

    private protected bool SummonKnightmare(int cerberus, int phoenix, int preserve = 0)
    {
        if (Bot.HasInMonstersZone(cerberus) || Bot.HasInMonstersZone(phoenix)) return false;
        var candidates = Bot.GetMonsters().Where(c => c.IsFaceup() && (preserve == 0 || !c.IsCode(preserve))).ToList();
        var first = candidates.FirstOrDefault(c => c.Level == 1);
        if (first == null) return false;

        // 梦幻崩影的两只素材必须不同名。
        int name = first.Alias != 0 ? first.Alias : first.Id;
        var second = candidates.FirstOrDefault(c => c != first && (c.Alias != 0 ? c.Alias : c.Id) != name);
        if (second == null) return false;
        AI.SelectMaterials([first, second]);
        return true;
    }

    private protected bool SummonAttributeLink(int linkId, CardAttribute attribute, Func<ClientCard, bool> eligible,
        bool allowLevelOneInLinkedZones = false, bool requireBoth = true)
    {
        if (Bot.HasInMonstersZone(linkId)) return false;
        var candidates = Bot.GetMonsters().Where(c => c.IsFaceup() && eligible(c)).ToList();
        var materials = candidates.Where(c => c.HasAttribute(attribute)).Take(2).ToList();
        // 灵使只需一只对应属性的怪兽，Missus Radiant 要求两只地属性怪兽。
        if (!requireBoth && materials.Count == 1)
        {
            var partner = candidates.FirstOrDefault(c => c != materials[0]);
            if (partner != null) materials.Add(partner);
        }
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);

        bool Clear(int i) => Bot.MonsterZone[i] == null || materials.Contains(Bot.MonsterZone[i])
            || allowLevelOneInLinkedZones && Bot.MonsterZone[i].Level == 1;
        if (Clear(5) && (Clear(0) && Clear(2) || !Clear(6))) AI.SelectPlace(Zones.z5);
        else if (Clear(6)) AI.SelectPlace(Zones.z6);
        return true;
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
