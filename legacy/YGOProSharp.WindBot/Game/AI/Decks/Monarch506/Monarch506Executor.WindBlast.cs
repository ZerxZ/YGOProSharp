namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool PhoenixWingWindBlastActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        var targets = GetWindBlastTargets(out bool urgent);
        if (targets.Count == 0) return false;
        var discards = Bot.Hand.OrderBy(WindBlastDiscardRank).ThenBy(c => c.Attack).ToList();
        if (!urgent && !ShouldUseWindBlast(targets, discards.FirstOrDefault())) return false;

        // 脚本先选择丢弃费用，再选择回到卡组顶端的对象。
        AI.SelectCard(discards);
        AI.SelectNextCard(targets);
        return true;
    }

    private List<ClientCard> GetWindBlastTargets(out bool urgent)
    {
        List<ClientCard> targets = [];
        ClientCard problematic = Util.GetProblematicEnemyCard(0, true);
        if (problematic != null &&
            (problematic.HasType(CardType.Token) ||
            IsCardAlreadyHandledInCurrentChain(problematic)))
            problematic = null;
        if (problematic != null &&
            !problematic.IsShouldNotBeTarget() &&
            !problematic.IsShouldNotBeSpellTrapTarget())
            targets.Add(problematic);

        ClientCard attacker = Enemy.BattlingMonster;
        bool stopAttack =
            ShouldStopAttack(attacker) &&
            attacker != null &&
            !attacker.HasType(CardType.Token) &&
            !attacker.IsShouldNotBeTarget() &&
            !attacker.IsShouldNotBeSpellTrapTarget() &&
            !IsCardAlreadyHandledInCurrentChain(attacker);
        if (stopAttack && !targets.Contains(attacker))
            targets.Add(attacker);

        targets.AddRange(Enemy.GetMonsters()
            .Where(card =>
                !targets.Contains(card) &&
                !card.HasType(CardType.Token) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget() &&
                !IsCardAlreadyHandledInCurrentChain(card))
            .OrderByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.IsFaceup())
            .ThenByDescending(card => card.GetDefensePower()));
        targets.AddRange(Enemy.GetSpells()
            .Where(card =>
                !targets.Contains(card) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget() &&
                !IsCardAlreadyHandledInCurrentChain(card))
            .OrderByDescending(card => card.IsFloodgate())
            .ThenByDescending(card => card.IsFacedown()));

        urgent = problematic != null || stopAttack;
        return targets;
    }

    private int WindBlastDiscardRank(ClientCard card)
    {
        if (card.IsCode(CardId.TreebornFrog)) return 0;
        if (card.IsCode(CardId.DestinyHEROMalicious) &&
            Bot.HasInDeck(CardId.DestinyHEROMalicious))
            return 1;
        if (card.IsCode(CardId.DestinyHERODiskCommander) &&
            (!DiskCommanderEffectAvailable || HasRevivalAvailable()))
            return 2;
        if (Bot.Hand.Count(other => other.Id == card.Id) > 1) return 3;
        if (card.IsCode(CardId.DestinyHEROFearMonger)) return 4;
        if (card.IsCode(CardId.SpiritReaper)) return 5;
        if (card.IsCode(CardId.DDCrow) &&
            Enemy.GetGraveyardMonsters().Count == 0)
            return 6;
        if (card.IsTrap()) return 7;
        if (card.IsSpell()) return 8;
        if (card.IsCode(CardId.RaizaTheStormMonarch)) return 10;
        if (card.IsCode(CardId.LightAndDarknessDragon)) return 11;
        if (card.IsCode(CardId.GorzTheEmissaryOfDarkness)) return 12;
        return 9;
    }

    private bool ShouldUseWindBlast(List<ClientCard> targets, ClientCard discard)
    {
        if (Util.IsChainTarget(Card)) return true;
        bool protect = discard != null && discard.IsCode(CardId.GorzTheEmissaryOfDarkness,
            CardId.LightAndDarknessDragon, CardId.RaizaTheStormMonarch);
        if (Duel.Player == 1 && Duel.Phase == DuelPhase.End && !protect
            && (targets[0].IsFacedown() || targets[0].IsMonsterDangerous() || targets[0].GetDefensePower() >= 1800))
            return true;
        return targets.Count >= 2 && discard != null && discard.IsCode(CardId.TreebornFrog,
            CardId.DestinyHEROMalicious, CardId.DestinyHERODiskCommander, CardId.DestinyHEROFearMonger);
    }
}
