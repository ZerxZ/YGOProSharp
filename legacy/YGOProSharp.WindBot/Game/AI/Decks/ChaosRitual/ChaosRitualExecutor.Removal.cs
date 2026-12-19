namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool HasFallenExtraDeckCost()
    {
        return Bot.HasInExtra(CardId.AlbionTheBrandedDragon) ||
            Bot.HasInExtra(CardId.EcclesiaAndTheDarkDragon) ||
            Bot.HasInExtra(CardId.TitanikladTheAshDragon) ||
            Bot.HasInExtra(CardId.AlbaLenatusTheAbyssDragon);
    }

    private List<ClientCard> GetOrderedFallenTargets(IEnumerable<ClientCard> source)
    {
        return source.Where(IsWorthwhileFallenTarget).Distinct()
            .OrderByDescending(GetFallenTargetPriority)
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense))
            .ToList();
    }

    private int GetFallenTargetPriority(ClientCard card)
    {
        if (card == null || card.Controller != 1 || !card.IsFaceup())
            return -1;

        if (!card.IsMonster())
        {
            if (card.IsFloodgate())
                return 1000;
            if (card.HasType(CardType.Field))
                return 850;
            if (card.HasType(CardType.Continuous))
                return 800;
            return 0;
        }

        int priority = GetDestructionMonsterPriority(card);
        // The Fallen targets when it is activated. A monster that can
        // publicly remove itself in response is less reliable, but remains
        // a fallback because the opponent's hidden resources are unknown.
        if (CanLikelyEscapeFallenTarget(card))
            priority -= 450;
        return priority;
    }

    private List<ClientCard> GetOrderedFydraulisTargets(IEnumerable<ClientCard> source)
    {
        return source.Where(IsWorthwhileDestructionMonster).Distinct()
            .OrderByDescending(GetFydraulisTargetPriority)
            .ThenByDescending(c => Math.Max(c.Attack, c.Defense))
            .ToList();
    }

    private int GetFydraulisTargetPriority(ClientCard card)
    {
        if (card == null || card.Controller != 1 || !card.IsMonster())
            return -1;

        // Fydraulis chooses the monster while its non-targeting effect is
        // resolving, so target-dodging effects do not receive The Fallen's
        // priority penalty here.
        return GetDestructionMonsterPriority(card);
    }

    private int GetDestructionMonsterPriority(ClientCard card)
    {
        if (card == null || !card.IsMonster())
            return -1;

        int priority;
        if (card.IsFloodgate())
            priority = 1000;
        else if (card.IsMonsterDangerous())
            priority = 950;
        else if (card.IsMonsterShouldBeDisabledBeforeItUseEffect())
            priority = 900;
        else if (IsValuableFallenExtraDeckMonster(card))
            priority = 750;
        else if (MeetsFallenMonsterStatThreshold(card))
            priority = 500;
        else
            priority = 0;

        // A disabled monster can still be material or a battle threat, so
        // demote it instead of excluding it outright.
        if (card.IsDisabled())
            priority -= 350;
        return priority;
    }

    private bool IsWorthwhileFallenTarget(ClientCard card)
    {
        if (card == null || card.Controller != 1 || !card.IsFaceup())
        {
            return false;
        }

        if (card.IsMonster())
            return IsWorthwhileDestructionMonster(card);

        return card.HasType(CardType.Field | CardType.Continuous);
    }

    private bool IsWorthwhileDestructionMonster(ClientCard card)
    {
        return card != null && card.Controller == 1 && card.IsMonster() &&
            card.IsFaceup() &&
            (IsValuableFallenExtraDeckMonster(card) || card.IsFloodgate() ||
                card.IsMonsterDangerous() ||
                card.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
                MeetsFallenMonsterStatThreshold(card));
    }

    private bool MeetsFallenMonsterStatThreshold(ClientCard card)
    {
        return card != null && card.Attack + card.Defense >= 2700 &&
            (card.Attack >= 1800 || card.Defense >= 2100);
    }

    private bool CanLikelyEscapeFallenTarget(ClientCard card)
    {
        return card != null && card.IsCode(CardId.FiendsmithsRequiem) &&
            !card.IsDisabled();
    }

    private bool IsValuableFallenExtraDeckMonster(ClientCard card)
    {
        return card != null && card.IsMonster() && card.IsExtraCard() &&
            (!card.HasType(CardType.Link) || card.LinkCount >= 2);
    }
}
