namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool CanContinueRadiantEngine()
    {
        return Bot.Hand.Any(IsRadiantCard) || Bot.GetMonsters().Any(c => IsRadiantMonster(c) && !ShouldWaitForRadiantTrigger(c));
    }

    private bool RadiantSpellSet()
    {
        if (ShouldRequireMain1MonsterSummon())
        {
            return false;
        }

        if (!IsRadiantSetPriorityCard(Card))
        {
            return DefaultSpellSet() && IsPreferredRadiantSpellSetCandidate(Card);
        }

        if (Duel.Turn > 1 && Duel.Phase != DuelPhase.Main2)
        {
            return false;
        }

        return IsPreferredRadiantSpellSetCandidate(Card);
    }

    private bool RadiantMonsterRepos()
    {
        return !ShouldRequireMain1MonsterSummon() && DefaultMonsterRepos();
    }

    private bool IsRadiantSetPriorityCard(ClientCard card)
    {
        return card != null && card.IsCode(CardId.MysticalSpaceTyphoon,
            CardId.RadiantTyphoonVision, CardId.RadiantTyphoonAscendance,
            CardId.RadiantTyphoonChant, CardId.RadiantTyphoonMandate,
            CardId.ForbiddenDroplet, CardId.SuperPolymerization,
            CardId.TheFallenTheVirtuous, CardId.InfiniteImpermanence);
    }

    private bool IsPreferredRadiantSpellSetCandidate(ClientCard card)
    {
        if (card == null || Duel.MainPhase == null ||
            Duel.MainPhase.SpellSetableCards == null)
        {
            return true;
        }

        int currentPriority = GetRadiantSpellSetPriority(card);
        foreach (ClientCard candidate in Duel.MainPhase.SpellSetableCards)
        {
            if (candidate == null || candidate == card ||
                (IsRadiantSetPriorityCard(candidate) && Duel.Turn > 1 &&
                    Duel.Phase != DuelPhase.Main2))
            {
                continue;
            }

            if (GetRadiantSpellSetPriority(candidate) < currentPriority)
            {
                return false;
            }
        }
        return true;
    }

    private int GetRadiantSpellSetPriority(ClientCard card)
    {
        if (card == null)
        {
            return 1000;
        }

        int priority;
        if (ShouldPrioritizeRadiantQuickPlaySet() &&
            card.IsCode(CardId.RadiantTyphoonAscendance,
                CardId.RadiantTyphoonVision, CardId.RadiantTyphoonChant))
        {
            priority = card.IsCode(CardId.RadiantTyphoonAscendance) ? 0 :
                card.IsCode(CardId.RadiantTyphoonVision) ? 1 : 2;
        }
        else if (card.IsCode(CardId.ForbiddenDroplet))
        {
            priority = 0;
        }
        else if (card.IsCode(CardId.SuperPolymerization))
        {
            priority = 1;
        }
        else if (card.IsCode(CardId.TheFallenTheVirtuous))
        {
            priority = 2;
        }
        else if (card.IsCode(CardId.RadiantTyphoonMandate))
        {
            priority = 3;
        }
        else if (card.IsCode(CardId.MysticalSpaceTyphoon))
        {
            priority = 4;
        }
        else if (card.IsCode(CardId.RadiantTyphoonAscendance))
        {
            priority = 5;
        }
        else if (card.IsCode(CardId.RadiantTyphoonVision))
        {
            priority = 6;
        }
        else if (card.IsCode(CardId.RadiantTyphoonChant))
        {
            priority = 7;
        }
        else
        {
            priority = 8;
        }

        // MST is deliberately allowed to be set repeatedly. Every other
        // same-name facedown card is moved behind all non-duplicate
        // candidates, including the generic "other" category.
        if (!card.IsCode(CardId.MysticalSpaceTyphoon) &&
            HasFaceDownSpellWithSameName(card))
        {
            priority += 100;
        }
        return priority;
    }

    private bool HasFaceDownSpellWithSameName(ClientCard card)
    {
        return card != null && Bot.GetSpells().Any(c => c != null &&
            c.IsFacedown() && c.IsCode(card.Id));
    }

    private bool ShouldPrioritizeRadiantQuickPlaySet()
    {
        return HasFaceupMandate() && Bot.GetSpellCountWithoutField() == 4 &&
            !Bot.GetSpells().Any(c => c != null && c.IsFacedown() &&
                c.IsCode(CardId.RadiantTyphoonAscendance,
                    CardId.RadiantTyphoonVision, CardId.RadiantTyphoonChant));
    }
}
