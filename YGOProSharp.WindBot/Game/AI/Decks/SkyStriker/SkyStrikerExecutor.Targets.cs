namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private ClientCard GetEnemyMonsterTarget(bool problematicOnly)
    {
        List<ClientCard> candidates = Enemy.GetMonsters()
            .Where(card => card.IsFaceup() && !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget() && !IsCurrentChainHandled(card) &&
                (card != WidowAnchorTarget || !card.IsDisabled()))
            .ToList();

        ClientCard target = candidates.GetFloodgate() ??
            candidates.GetDangerousMonster() ??
            candidates.GetInvincibleMonster() ??
            candidates.GetShouldBeDisabledBeforeItUseEffectMonster();
        if (target != null)
            return target;

        if (problematicOnly)
        {
            int bestBotAttack = Util.GetBestAttack(Bot);
            return candidates
                .Where(card => card.IsAttack() && card.GetDefensePower() >= bestBotAttack)
                .OrderByDescending(card => card.GetDefensePower())
                .FirstOrDefault();
        }

        return candidates.GetHighestAttackMonster();
    }

    private bool IsCurrentChainHandled(ClientCard card)
    {
        return card != null && CurrentChainHandledCards.Contains(card);
    }

    private void MarkCurrentChainHandled(ClientCard card)
    {
        if (card != null)
            CurrentChainHandledCards.Add(card);
    }

    private bool HasUsefulBlockedSkyStrikerSpell()
    {
        if (EmptyMainMonsterZone())
            return false;
        ClientCard problematicMonster = GetEnemyMonsterTarget(true);
        return Bot.HasInHandOrInSpellZone(CardId.Engage) ||
            (Bot.HasInHandOrInSpellZone(CardId.Afterburners) && problematicMonster != null) ||
            (Bot.HasInHandOrInSpellZone(CardId.JammingWaves) &&
                Enemy.GetSpells().Any(card => card.IsFacedown() && !IsCurrentChainHandled(card))) ||
            (Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) && problematicMonster != null &&
                !problematicMonster.IsDisabled() && !problematicMonster.HasType(CardType.Normal));
    }

    private bool EmptyMainMonsterZone()
    {
        return Bot.GetMonstersInMainZone().Count == 0;
    }

    private int GetSpellCountInGrave()
    {
        return Bot.GetGraveyardSpells().Count;
    }

    private bool HaveThreeSpellsInGrave()
    {
        return GetSpellCountInGrave() >= 3;
    }
}
