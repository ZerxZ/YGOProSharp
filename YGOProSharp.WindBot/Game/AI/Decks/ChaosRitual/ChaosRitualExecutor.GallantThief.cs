namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectGallantThiefTributes(IList<ClientCard> cards, int min, int max, bool cancelable)
    {
        _selectingGallantThiefTributes = false;
        List<ClientCard> enemyTributes = cards.Where(c => c != null && c.Controller == 1)
            .OrderByDescending(GetGallantThiefTributePriority).ToList();
        List<ClientCard> ownTributes = cards.Where(c => c != null && c.Controller == 0)
            .OrderBy(GetGallantThiefTributePriority).ToList();

        // 对方可解放的怪兽不足时才补自己的怪兽。
        var selected = enemyTributes.Take(max).ToList();
        if (selected.Count < min)
            selected.AddRange(ownTributes.Take(max - selected.Count));
        if (selected.Count < min)
            return cancelable ? [] : null;
        return selected;
    }

    private bool GallantThiefSummon()
    {
        if (!CanSummonGallantThief(Card))
            return false;

        _selectingGallantThiefTributes = true;
        return true;
    }

    private bool CanSummonGallantThief(ClientCard gallantThief)
    {
        if (gallantThief == null ||
            !gallantThief.IsCode(CardId.TheWorldsGreatestGallantThief) ||
            !Bot.Hand.Contains(gallantThief) ||
            Bot.GetMonsterCount() != 0 || Enemy.GetMonsterCount() == 0)
            return false;

        bool hasOwnFallback = Bot.Hand.Any(c => c != null && c.IsMonster() &&
            c != gallantThief);
        return Enemy.GetMonsterCount() >= 2 || hasOwnFallback;
    }

    private bool ShouldWaitForGallantThief()
    {
        ClientCard gallantThief = Bot.Hand.FirstOrDefault(c => c != null &&
            c.IsCode(CardId.TheWorldsGreatestGallantThief));
        return Duel.Player == 0 &&
            (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby) &&
            CanSummonGallantThief(gallantThief);
    }

    private bool GallantThiefActivate()
    {
        if (Card.Location != CardLocation.MonsterZone)
            return false;

        ClientCard chainCard = GetCurrentOpponentChainCard();
        bool canNegateRemoteEffect = chainCard != null &&
            (chainCard.Location == CardLocation.Hand ||
             chainCard.Location == CardLocation.Grave ||
             chainCard.Location == CardLocation.Removed);
        bool canChangeBattlePositions = Duel.Phase >= DuelPhase.BattleStart &&
            Duel.Phase < DuelPhase.Main2 &&
            Enemy.GetMonsters().Any(c => c.IsAttack());

        if (IsDescription(CardId.TheWorldsGreatestGallantThief, 1))
            return canNegateRemoteEffect;

        if (IsDescription(CardId.TheWorldsGreatestGallantThief, 2))
            return canChangeBattlePositions;

        // A generic optional-effect description is not assigned to either
        // branch blindly. Accept it only when the live chain or battle
        // context independently proves that at least one effect is useful.
        if (ActivateDescription == -1)
            return canNegateRemoteEffect || canChangeBattlePositions;

        return false;
    }

    private int GetGallantThiefTributePriority(ClientCard card)
    {
        if (card.Controller == 1)
        {
            ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
            if (card == problematic)
                return 100;
            return card.IsFacedown() ? 80 : card.Attack;
        }

        if (card.IsCode(CardId.CelticMystic, CardId.FallenOfTheWhiteDragon,
            CardId.Griffoh))
            return 1;
        return 0;
    }
}
