namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    // 贪欲之壶：回收低价值怪兽，同时尽量保留混沌和复活所需的墓地资源
    private bool PotOfAvariceActivate()
    {
        List<ClientCard> monsters = Bot.GetGraveyardMonsters();

        List<ClientCard> keep = new List<ClientCard>();
        if (Bot.HasInHand(CardId.ChaosSorcerer))
        {
            int[] lightKeepOrder =
            {
                CardId.MagicianOfFaith,
                CardId.Marshmallon,
                CardId.DDWarriorLady,
                CardId.CyberDragon,
                CardId.ZaborgTheThunderMonarch
            };
            int[] darkKeepOrder =
            {
                CardId.Tsukuyomi,
                CardId.Sangan,
                CardId.MysticTomato,
                CardId.SpiritReaper,
                CardId.BreakerTheMagicalWarrior,
                CardId.ChaosSorcerer
            };
            ClientCard light = lightKeepOrder
                .Select(id => monsters.FirstOrDefault(c =>
                    c.HasAttribute(CardAttribute.Light) && c.IsCode(id)))
                .FirstOrDefault(c => c != null);
            ClientCard dark = monsters
                .FirstOrDefault(c => c.HasAttribute(CardAttribute.Dark) &&
                    c.IsCode(CardId.ChaosSorcerer) && !c.IsCanRevive())
                ?? darkKeepOrder
                    .Select(id => monsters.FirstOrDefault(c =>
                        c.HasAttribute(CardAttribute.Dark) && c.IsCode(id)))
                    .FirstOrDefault(c => c != null);
            if (light != null) keep.Add(light);
            if (dark != null) keep.Add(dark);
        }

        bool hasUsableRevival = Bot.HasInHand(CardId.PrematureBurial) ||
            Bot.HasInHand(CardId.CallOfTheHaunted) ||
            Bot.GetSpells().Any(c => c.IsFacedown() &&
                c.IsCode(CardId.PrematureBurial, CardId.CallOfTheHaunted));
        if (hasUsableRevival)
        {
            ClientCard revive = monsters
                .Where(c => c.IsCanRevive() && !c.IsCode(CardId.Tsukuyomi))
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
            if (revive != null && !keep.Contains(revive)) keep.Add(revive);
        }

        int[] shuffleOrder =
        {
            CardId.Tsukuyomi,
            CardId.MagicianOfFaith,
            CardId.Sangan,
            CardId.MysticTomato,
            CardId.ExiledForce,
            CardId.SpiritReaper,
            CardId.Marshmallon,
            CardId.DDWarriorLady,
            CardId.BreakerTheMagicalWarrior,
            CardId.CyberDragon,
            CardId.ZaborgTheThunderMonarch,
            CardId.ChaosSorcerer
        };

        List<ClientCard> targets = shuffleOrder
            .SelectMany(id => monsters.Where(c => c.IsCode(id) && !keep.Contains(c)))
            .Concat(monsters.Where(c => !keep.Contains(c) && !shuffleOrder.Any(id => c.IsCode(id))))
            .Concat(keep)
            .Distinct()
            .ToList();
        AI.SelectCard(targets);
        return true;
    }

    private List<ClientCard> GetReviveTargets()
    {
        int[] reviveOrder =
        {
            CardId.ChaosSorcerer,
            CardId.ZaborgTheThunderMonarch,
            CardId.CyberDragon,
            CardId.DDWarriorLady,
            CardId.ExiledForce,
            CardId.Sangan,
            CardId.MysticTomato,
            CardId.BreakerTheMagicalWarrior,
            CardId.SpiritReaper,
            CardId.Marshmallon,
            CardId.MagicianOfFaith
        };
        List<ClientCard> monsters = Bot.GetGraveyardMonsters()
            .Where(c => c.IsCanRevive() && !c.IsCode(CardId.Tsukuyomi))
            .ToList();
        return reviveOrder
            .SelectMany(id => monsters.Where(c => c.IsCode(id)))
            .Concat(monsters.Where(c => !reviveOrder.Any(id => c.IsCode(id))))
            .Distinct()
            .ToList();
    }

    private bool PrematureBurialActivate()
    {
        // 等于800时规则上可以自杀
        if (Bot.LifePoints <= 800) return false;

        List<ClientCard> targets = GetReviveTargets();
        if (targets.Count == 0) return false;

        ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
        ClientCard target = targets.First();
        if (problematic != null && target.Attack < 2000)
        {
            target = targets.FirstOrDefault(c =>
                c.IsCode(CardId.ExiledForce, CardId.DDWarriorLady)) ?? target;
        }

        int currentAttack = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.IsAttack())
            .Sum(c => c.Attack);
        bool clearsForLethal = Enemy.GetMonsterCount() == 0 &&
            currentAttack + target.Attack >= Enemy.LifePoints;
        bool tributePlay = target.IsCode(CardId.Sangan) &&
            Bot.HasInHand(CardId.ZaborgTheThunderMonarch) &&
            Bot.GetMonsterCount() == 0 &&
            Enemy.GetMonsterCount() > 0;
        bool worthwhile = target.Attack >= 2000 ||
            problematic != null &&
                target.IsCode(CardId.ExiledForce, CardId.DDWarriorLady) ||
            clearsForLethal ||
            tributePlay;
        if (!worthwhile) return false;

        AI.SelectCard(target);
        return true;
    }

    private bool CallOfTheHauntedActivate()
    {
        List<ClientCard> targets = GetReviveTargets();
        if (targets.Count == 0) return false;

        ClientCard target = targets.First();
        bool protectCall = Util.IsChainTarget(Card);
        int[] directAttackReviveOrder =
        {
            CardId.MysticTomato,
            CardId.DDWarriorLady,
            CardId.Sangan,
            CardId.Marshmallon
        };
        ClientCard directAttackTarget = null;
        if (Bot.UnderAttack &&
            Bot.BattlingMonster == null &&
            Enemy.BattlingMonster != null)
        {
            directAttackTarget = directAttackReviveOrder
                .Select(id => targets.FirstOrDefault(c => c.IsCode(id)))
                .FirstOrDefault(c => c != null);
        }
        bool stopDirectAttack = directAttackTarget != null;
        bool stopBattle = Duel.Player == 1 &&
            Duel.Phase > DuelPhase.Main1 &&
            Duel.Phase < DuelPhase.Main2 &&
            ShouldStopAttack(Enemy.BattlingMonster);
        if (stopDirectAttack)
            target = directAttackTarget;
        else if (stopBattle)
            target = targets.OrderByDescending(c => c.Attack).First();
        bool reviveForOwnTurn = Duel.Player == 1 &&
            Duel.Phase == DuelPhase.End &&
            target.Attack >= 1800;
        bool useOnOwnTurn = Duel.Player == 0 &&
            target.Attack >= 2000 &&
            (Enemy.GetMonsterCount() == 0 || Util.IsAllEnemyBetter(true));
        if (!protectCall && !stopDirectAttack && !stopBattle &&
            !reviveForOwnTurn && !useOnOwnTurn)
            return false;

        AI.SelectCard(target);
        return true;
    }
}
