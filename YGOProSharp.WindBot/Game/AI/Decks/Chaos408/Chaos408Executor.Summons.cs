namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    // ===== 怪兽召唤条件 =====
    // 混沌巫师：选择不能复活或低价值的光、暗怪兽作为除外成本
    private bool ChaosSorcererSummon()
    {
        List<ClientCard> lights = Bot.Graveyard
            .Where(c => c.HasAttribute(CardAttribute.Light))
            .ToList();
        List<ClientCard> darks = Bot.Graveyard
            .Where(c => c.HasAttribute(CardAttribute.Dark))
            .ToList();

        int[] lightOrder =
        {
            CardId.MagicianOfFaith,
            CardId.Marshmallon,
            CardId.DDWarriorLady,
            CardId.CyberDragon,
            CardId.ZaborgTheThunderMonarch
        };
        int[] darkOrder =
        {
            CardId.Tsukuyomi,
            CardId.Sangan,
            CardId.MysticTomato,
            CardId.SpiritReaper,
            CardId.BreakerTheMagicalWarrior,
            CardId.ChaosSorcerer
        };

        ClientCard light = lightOrder
            .Select(id => lights.FirstOrDefault(c => c.IsCode(id)))
            .FirstOrDefault(c => c != null) ?? lights.OrderBy(c => c.Attack).First();
        ClientCard dark = darks
            .FirstOrDefault(c => c.IsCode(CardId.ChaosSorcerer) && !c.IsCanRevive())
            ?? darkOrder
                .Select(id => darks.FirstOrDefault(c => c.IsCode(id)))
                .FirstOrDefault(c => c != null)
            ?? darks.OrderBy(c => c.Attack).First();

        AI.SelectCard(new List<ClientCard> { light, dark });
        return true;
    }

    // 雷帝扎博尔格：优先解放能产生收益或已经失去价值的怪兽
    private bool ZaborgSummon()
    {
        ClientCard target = Enemy.GetMonsters()
            .Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .OrderByDescending(c => c.IsFaceup())
            .ThenByDescending(c => c.GetDefensePower())
            .FirstOrDefault();
        if (target == null) return false;

        ClientCard tribute = Bot.GetMonsters()
            .OrderBy(c =>
            {
                if (c.IsCode(CardId.Sangan)) return 0;
                if (c.IsCode(CardId.MagicianOfFaith))
                {
                    if (c.IsFaceup()) return 1;
                    return Bot.Graveyard.Any(card => card.IsSpell()) ? 7 : 4;
                }
                if (c.IsCode(CardId.BreakerTheMagicalWarrior) && c.Attack <= 1600) return 2;
                if (c.IsCode(CardId.ExiledForce)) return 3;
                if (c.IsCode(CardId.MysticTomato)) return 5;
                if (c.IsCode(CardId.Marshmallon, CardId.SpiritReaper)) return 7;
                if (c.Attack <= 1400) return 4;
                if (c.IsCode(CardId.DDWarriorLady)) return 6;
                if (c.IsCode(CardId.CyberDragon)) return 8;
                if (c.IsCode(CardId.ChaosSorcerer)) return 9;
                return 7;
            })
            .ThenBy(c => c.GetDefensePower())
            .FirstOrDefault();
        if (tribute == null) return false;

        bool worthwhile = tribute.IsCode(CardId.Sangan) ||
            tribute.IsCode(CardId.ExiledForce) ||
            tribute.IsCode(CardId.MagicianOfFaith) && tribute.IsFaceup() ||
            tribute.IsCode(CardId.BreakerTheMagicalWarrior) && tribute.Attack <= 1600 ||
            target.IsMonsterDangerous() ||
            target.GetDefensePower() >= Math.Max(1800, tribute.GetDefensePower());
        if (!worthwhile) return false;

        AI.SelectCard(tribute);
        return true;
    }

    // 流氓佣兵部队：有可取对象且对方怪兽压场时召唤
    private bool ExiledForceSummon()
    {
        ClientCard target = Enemy.GetMonsters()
            .FirstOrDefault(c => !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeMonsterTarget() &&
                (c.IsMonsterDangerous() || c.IsMonsterInvincible()));
        return target != null ||
            (Enemy.GetMonsters().Any(c => !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeMonsterTarget()) && Util.IsOneEnemyBetter());
    }

    private bool TsukuyomiSummon()
    {
        return GetTsukuyomiTarget() != null;
    }

    // 月读命：重置圣魔术师，或把难以战斗处理的怪兽变成里侧守备表示
    private ClientCard GetTsukuyomiTarget(IEnumerable<ClientCard> cards = null)
    {
        IEnumerable<ClientCard> candidates = cards != null
            ? cards.AsEnumerable()
            : Bot.GetMonsters().Concat(Enemy.GetMonsters());
        ClientCard magician = candidates
            .FirstOrDefault(c => c.Controller == 0 &&
                c.IsCode(CardId.MagicianOfFaith) && c.IsFaceup());
        if (magician != null && Bot.Graveyard.Any(c => c.IsSpell()))
            return magician;

        List<ClientCard> enemyCandidates = candidates
            .Where(c => c.Controller == 1 && c.IsFaceup() &&
                !c.HasType(CardType.Flip) &&
                !c.HasType(CardType.Link | CardType.Token) &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .ToList();
        ClientCard problematic = enemyCandidates
            .FirstOrDefault(c => c.IsFloodgate() || c.IsMonsterDangerous());
        if (problematic != null)
            return problematic;

        ClientCard tsukuyomiBattleTarget = enemyCandidates
            .Where(c => c.Defense < 1100)
            .OrderByDescending(c => c.Attack)
            .FirstOrDefault();
        if (tsukuyomiBattleTarget != null)
            return tsukuyomiBattleTarget;

        int bestAttack = Math.Max(1100, Util.GetBestAttack(Bot));
        return enemyCandidates
            .Where(c => c.Defense < bestAttack)
            .OrderByDescending(c => c.Attack)
            .FirstOrDefault();
    }

    private bool SpiritReaperSummon()
    {
        return Enemy.GetMonsterCount() == 0 &&
            !Util.IsTurn1OrMain2();
    }
}
