namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    private bool SnatchStealActivate()
    {
        List<ClientCard> candidates = Enemy.GetMonsters()
            .Where(c => c.IsFaceup() && !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeSpellTrapTarget() &&
                !c.IsCode(CardId.SpiritReaper))
            .ToList();
        if (candidates.Count == 0) return false;

        ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
        if (!candidates.Contains(problematic)) problematic = null;
        ClientCard target = problematic ?? candidates
            .OrderByDescending(c => c.GetDefensePower())
            .First();

        int currentAttack = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.IsAttack())
            .Sum(c => c.Attack);
        bool clearsForLethal = Enemy.GetMonsterCount() == 1 &&
            currentAttack + target.Attack >= Enemy.LifePoints;
        bool tributePlay = Bot.HasInHand(CardId.ZaborgTheThunderMonarch) &&
            Enemy.GetMonsterCount() >= 2;
        bool worthwhile = problematic != null ||
            target.GetDefensePower() >= Math.Max(1800, Util.GetBestAttack(Bot)) ||
            clearsForLethal ||
            tributePlay;
        if (!worthwhile) return false;

        AI.SelectCard(target);
        return true;
    }

    private bool SpellSetForHandLimit()
    {
        int handLimit = Bot.HasInMonstersZone(CardId.Tsukuyomi, true, false, true) ? 5 : 6;
        return Duel.Phase == DuelPhase.Main2 &&
            Bot.Hand.Count > handLimit &&
            Card.IsSpell();
    }

    private bool EnemyControllerActivate()
    {
        List<ClientCard> targets = Enemy.GetMonsters()
            .Where(c => c.IsFaceup() && !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeSpellTrapTarget())
            .ToList();
        if (targets.Count == 0) return false;

        List<ClientCard> switchable = targets
            .Where(c => !c.HasType(CardType.Link))
            .ToList();

        if (Util.IsChainTarget(Card) && switchable.Count > 0)
        {
            AI.SelectOption(0);
            AI.SelectCard(switchable.OrderByDescending(c => c.GetDefensePower()).First());
            return true;
        }

        ClientCard attacker = Enemy.BattlingMonster;
        if (Duel.Player == 1 && ShouldStopAttack(attacker) &&
            switchable.Contains(attacker))
        {
            AI.SelectOption(0);
            AI.SelectCard(attacker);
            return true;
        }

        if (ShouldUseSetQuickPlayForMagicianOfFaith())
        {
            ClientCard target = switchable
                .Where(c => c.IsAttack())
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
            if (target != null)
            {
                AI.SelectOption(0);
                AI.SelectCard(target);
                return true;
            }
        }

        if (Duel.Player == 0)
        {
            ClientCard sangan = Bot.GetMonsters().FirstOrDefault(c => c.IsCode(CardId.Sangan));
            ClientCard steal = targets.OrderByDescending(c => c.Attack).FirstOrDefault();
            if (sangan != null && steal != null && steal.Attack >= 1800)
            {
                AI.SelectOption(1);
                AI.SelectCard(sangan);
                AI.SelectNextCard(steal);
                return true;
            }

            if (Duel.Phase == DuelPhase.Main1)
            {
                int bestAttack = Util.GetBestAttack(Bot);
                ClientCard battleTarget = switchable
                    .Where(c => c.IsAttack()
                        ? c.Attack >= bestAttack && c.Defense < bestAttack
                        : c.Defense >= bestAttack && c.Attack < bestAttack)
                    .OrderByDescending(c => c.GetDefensePower())
                    .FirstOrDefault();
                if (battleTarget != null)
                {
                    AI.SelectOption(0);
                    AI.SelectCard(battleTarget);
                    return true;
                }
            }
        }
        return false;
    }

    // 对手会自行选择交出的怪兽，因此只按其最弱怪兽估算收益
    private bool CreatureSwapActivate()
    {
        ClientCard give = Bot.GetMonsters()
            .FirstOrDefault(c => c.IsCode(CardId.Sangan, CardId.MysticTomato))
            ?? Bot.GetMonsters()
                .FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.Tsukuyomi))
            ?? Bot.GetMonsters()
                .Where(c => c.IsFaceup() && c.IsCode(CardId.MagicianOfFaith))
                .FirstOrDefault()
            ?? Bot.GetMonsters()
                .FirstOrDefault(c => c.IsFaceup() &&
                    (c.IsCode(CardId.ExiledForce) ||
                    c.IsCode(CardId.BreakerTheMagicalWarrior) && c.Attack <= 1600));
        ClientCard enemyWorst = Enemy.GetMonsters()
            .OrderBy(c => c.GetDefensePower())
            .FirstOrDefault();

        if (give == null || enemyWorst == null ||
            enemyWorst.GetDefensePower() <= give.GetDefensePower())
            return false;

        AI.SelectCard(give);
        return true;
    }

    // ===== 陷阱激活 =====
    private bool MirrorForceActivate()
    {
        ClientCard attacker = Enemy.BattlingMonster;
        if (attacker == null) return false;

        int attackPositionCount = Enemy.GetMonsters().Count(c => c.IsAttack());
        bool recruiterCanTrade = Bot.BattlingMonster != null &&
            Bot.BattlingMonster.IsCode(
                CardId.Sangan,
                CardId.MysticTomato,
                CardId.Marshmallon,
                CardId.SpiritReaper);
        bool lethalBattleDamage = Bot.BattlingMonster != null &&
            Bot.BattlingMonster.IsAttack() &&
            attacker.Attack - Bot.BattlingMonster.Attack >= Bot.LifePoints;
        bool worthwhile = attackPositionCount >= 2 ||
            attacker.IsMonsterDangerous() ||
            attacker.IsCode(CardId.SpiritReaper) ||
            lethalBattleDamage ||
            !recruiterCanTrade && (
                attacker.Attack >= 1800 ||
                Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints);
        return worthwhile && DefaultUniqueTrap();
    }
}
