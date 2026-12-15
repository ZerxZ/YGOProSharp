namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private List<ClientCard> GetReviveTargets()
    {
        List<int> priority = [];
        if (DiskCommanderEffectAvailable)
            priority.Add(CardId.DestinyHERODiskCommander);
        priority.AddRange(new[]
        {
            CardId.ElementalHEROStratos,
            CardId.GorzTheEmissaryOfDarkness,
            CardId.RaizaTheStormMonarch,
            CardId.CyberDragon,
            CardId.DDWarriorLady,
            CardId.BreakerTheMagicalWarrior,
            CardId.NeoSpacianGrandMole,
            CardId.Sangan,
            CardId.DestinyHEROFearMonger,
            CardId.GravekeepersSpy,
            CardId.SpiritReaper,
            CardId.DestinyHEROMalicious,
            CardId.TreebornFrog
        });
        if (!DiskCommanderEffectAvailable)
            priority.Add(CardId.DestinyHERODiskCommander);

        List<ClientCard> monsters = Bot.GetGraveyardMonsters()
            .Where(card =>
                card.IsCanRevive() &&
                !card.IsCode(CardId.LightAndDarknessDragon) &&
                (!card.IsCode(CardId.DestinyHERODiskCommander) ||
                !UseNerfedCardEffects ||
                _diskCommanderSentToGraveTurn != Duel.Turn))
            .ToList();
        return priority
            .SelectMany(id => monsters.Where(card => card.IsCode(id)))
            .Concat(monsters.Where(card => !priority.Any(id => card.IsCode(id))))
            .Distinct()
            .ToList();
    }

    private bool PrematureBurialActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            Bot.LifePoints <= 800)
            return false;

        List<ClientCard> targets = GetReviveTargets();
        if (targets.Count == 0)
            return false;

        ClientCard target = null;
        foreach (ClientCard candidate in targets)
        {
            List<ClientCard> projectedTributes = Bot.GetMonsters()
                .Concat(new[] { candidate })
                .OrderBy(card => card.Attack)
                .ToList();
            bool tributePlay =
                (Bot.HasInHand(CardId.LightAndDarknessDragon) &&
                ShouldSummonLightAndDarknessDragon(
                    projectedTributes.Take(2).ToList())) ||
                (Bot.HasInHand(CardId.RaizaTheStormMonarch) &&
                ShouldSummonRaizaTheStormMonarch(
                    projectedTributes.Take(1).ToList()));
            bool effectValue =
                candidate.IsCode(CardId.ElementalHEROStratos) ||
                DiskCommanderEffectAvailable &&
                candidate.IsCode(CardId.DestinyHERODiskCommander);
            bool battleValue = candidate.Attack >= 1800 ||
                Enemy.GetMonsterCount() == 0 &&
                Bot.GetMonsters().Where(card => card.IsAttack())
                    .Sum(card => card.Attack) +
                candidate.Attack >= Enemy.LifePoints;
            if (tributePlay || effectValue || battleValue)
            {
                target = candidate;
                break;
            }
        }
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    private bool CallOfTheHauntedActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        List<ClientCard> targets = GetReviveTargets();
        if (targets.Count == 0)
            return false;

        bool protectCall = Util.IsChainTarget(Card);
        bool stopDirectAttack =
            Bot.UnderAttack &&
            Bot.BattlingMonster == null &&
            Enemy.BattlingMonster != null &&
            targets.Any(card => card.IsCode(
                CardId.DDWarriorLady,
                CardId.Sangan));
        bool stopBattle =
            Duel.Player == 1 &&
            Duel.Phase > DuelPhase.Main1 &&
            Duel.Phase < DuelPhase.Main2 &&
            ShouldStopAttack(Enemy.BattlingMonster);
        bool reviveEffectMonster = targets.Any(card =>
            card.IsCode(CardId.ElementalHEROStratos) ||
            DiskCommanderEffectAvailable &&
            card.IsCode(CardId.DestinyHERODiskCommander));
        bool prepareTribute =
            Duel.Player == 0 &&
            !_normalSummoned &&
            HasTributeMonsterInHand() &&
            Bot.GetMonsterCount() == 0;
        bool opponentEndPhase =
            Duel.Player == 1 &&
            Duel.Phase == DuelPhase.End &&
            (reviveEffectMonster || targets.Any(card => card.Attack >= 1800));
        if (!protectCall &&
            !stopDirectAttack &&
            !stopBattle &&
            !prepareTribute &&
            !opponentEndPhase &&
            !(Duel.Player == 0 && reviveEffectMonster))
            return false;

        if (stopDirectAttack)
        {
            targets = targets
                .OrderByDescending(card =>
                    card.IsCode(CardId.DDWarriorLady))
                .ThenByDescending(card =>
                    card.IsCode(CardId.Sangan))
                .ToList();
        }
        else if (stopBattle)
        {
            targets = targets
                .OrderByDescending(card => card.Attack)
                .ToList();
        }
        AI.SelectCard(targets);
        return true;
    }
}
