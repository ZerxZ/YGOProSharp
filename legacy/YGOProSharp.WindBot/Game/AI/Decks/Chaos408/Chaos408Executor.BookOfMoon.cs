namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    private bool BookOfMoonActivate()
    {
        ClientCard lastChainCard = Util.GetLastChainCard();
        ClientCard snatchStealTarget = lastChainCard != null &&
            lastChainCard.Controller == 1 &&
            lastChainCard.IsCode(CardId.SnatchSteal)
            ? Duel.LastChainTargets.FirstOrDefault(c =>
                c.Controller == 0 &&
                c.Location == CardLocation.MonsterZone &&
                c.IsFaceup() &&
                c.Defense >= 1000 &&
                !c.HasType(CardType.Link) &&
                !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeSpellTrapTarget() &&
                !IsCardAlreadyHandledInCurrentChain(c))
            : null;
        if (snatchStealTarget != null)
        {
            AI.SelectCard(snatchStealTarget);
            return true;
        }

        ClientCard attacker = Enemy.BattlingMonster;
        if (ShouldStopAttack(attacker) && attacker.IsFaceup() &&
            !attacker.HasType(CardType.Link) &&
            !IsCardAlreadyHandledInCurrentChain(attacker))
        {
            AI.SelectCard(attacker);
            return true;
        }

        ClientCard magician = Bot.GetMonsters()
            .FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.MagicianOfFaith));
        if (magician != null && !Bot.HasInHand(CardId.Tsukuyomi) &&
            Bot.Graveyard.Any(c => c.IsSpell()))
        {
            AI.SelectCard(magician);
            return true;
        }

        ClientCard threat = Duel.LastSummonedCards
            .FirstOrDefault(c =>
                c.Controller == 1 &&
                c.IsFloodgate() &&
                c.IsFaceup() &&
                !c.HasType(CardType.Link) &&
                !c.IsShouldNotBeTarget() &&
                !c.IsShouldNotBeSpellTrapTarget() &&
                !IsCardAlreadyHandledInCurrentChain(c));
        if (threat == null &&
            Duel.Phase > DuelPhase.Main1 &&
            Duel.Phase < DuelPhase.Main2)
        {
            threat = Util.GetProblematicEnemyMonster(0, true);
            if (threat != null &&
                (!threat.IsFaceup() ||
                threat.HasType(CardType.Link) ||
                threat.IsShouldNotBeTarget() ||
                threat.IsShouldNotBeSpellTrapTarget() ||
                IsCardAlreadyHandledInCurrentChain(threat)))
            {
                threat = null;
            }
        }
        if (threat != null)
        {
            AI.SelectCard(threat);
            return true;
        }

        if (ShouldUseSetQuickPlayForMagicianOfFaith())
        {
            ClientCard target = Enemy.GetMonsters()
                .Where(c => c.IsFaceup() &&
                    !c.HasType(CardType.Link | CardType.Token) &&
                    !c.IsShouldNotBeTarget() &&
                    !c.IsShouldNotBeSpellTrapTarget() &&
                    !IsCardAlreadyHandledInCurrentChain(c))
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
        }
        return false;
    }
}
