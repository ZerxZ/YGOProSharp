namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosisterPaxActivate()
    {
        if (potActivate || Bot.LifePoints <= 800) return false;
        List<int> summons = [CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterStella,
            CardId.ExosisterMartha, CardId.ExosisterElis];
        if (Duel.Player == 0 && Duel.LastChainPlayer != 0 && TryPaxStarter(summons)) return true;
        return TryPaxResponse(summons);
    }

    private bool TryPaxStarter(List<int> summons)
    {
        if (CheckAtAdvantage() && GetProblematicEnemyCard(true) != null && Bot.HasInDeck(CardId.ExosisterReturnia)
            && !Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia) && Bot.GetMonsterCount() > 0
            && Bot.GetMonsters().All(c => c.IsFaceup() && c.HasSetcode(SetcodeExosister)))
            return SelectPax(false, CardId.ExosisterReturnia);

        if (CheckMarthaActivatable() && Bot.HasInDeck(CardId.ExosisterMartha) && !Bot.HasInHand(CardId.ExosisterMartha))
            return SelectPax(false, CardId.ExosisterMartha);
        if (!stellaEffect1Activated && CheckCalledbytheGrave(CardId.ExosisterStella) == 0)
        {
            int sisters = Bot.Hand.Count(c => c?.Data != null && c.IsMonster() && c.HasSetcode(SetcodeExosister));
            bool hasStella = Bot.HasInHand(CardId.ExosisterStella);
            if (!hasStella && Bot.HasInDeck(CardId.ExosisterStella) && sisters > 0)
            {
                bool summon = !CheckLessOperation(CardLocation.Hand) && summoned && Bot.HasInMonstersZoneOrInGraveyard(CardId.ExosisterElis);
                return SelectPax(summon, CardId.ExosisterStella);
            }
            if ((hasStella && sisters == 1) || (Bot.HasInMonstersZone(CardId.ExosisterStella) && sisters == 0))
                return SearchPaxMonster();
        }

        if (!NeedsXyzPartner(CardLocation.Hand)) return false;
        foreach (int id in summons)
        {
            int partner = CheckExosisterMentionCard(id);
            if (partner > 0 && Bot.HasInMonstersZoneOrInGraveyard(id) && Bot.HasInDeck(partner))
                return SelectPax(true, id);
        }
        return false;
    }

    private bool NeedsXyzPartner(CardLocation from) =>
        Bot.GetMonsters().Count(CheckAbleForXyz) == 1 && summoned && !CheckLessOperation(from)
        && (sakitamaEffect1Activated || !Bot.HasInHand(CardId.Sakitama))
        && (stellaEffect1Activated || !Bot.HasInMonstersZone(CardId.ExosisterStella))
        && (elisEffect1Activated || !Bot.HasInHand(CardId.ExosisterElis));

    private bool TryPaxResponse(List<int> summons)
    {
        bool danger = CheckInDanger();
        CheckEnemyMoveGrave();
        bool enableReturnia = !oncePerTurnEffectActivatedList.Contains(CardId.ExosisterReturnia)
            && Bot.HasInSpellZone(CardId.ExosisterReturnia) && Bot.GetMonsterCount() == 0;
        if (!enemyMoveGrave && !DefaultOnBecomeTarget() && !danger && !enableReturnia) return false;

        bool summon = enemyMoveGrave || danger || enableReturnia || !Bot.HasInMonstersZone(summons);
        if (CheckAtAdvantage() && !enemyMoveGrave)
        {
            summon = false;
            summons = [CardId.ExosisterMartha, CardId.ExosisterStella, CardId.ExosisterVadis, CardId.ExosisterReturnia,
                CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterArment, CardId.ExosisterElis];
        }
        foreach (int id in summons)
        {
            if (!Bot.HasInDeck(id)) continue;
            if (!summon)
            {
                if (!Bot.HasInHandOrHasInMonstersZone(id) && !Bot.HasInSpellZone(id)) return SelectPax(false, id);
                continue;
            }
            int partner = CheckExosisterMentionCard(id);
            if (partner > 0 && Bot.HasInMonstersZoneOrInGraveyard(partner)
                && !exosisterTransformEffectList.Contains(id) && !Bot.HasInMonstersZone(id))
                return SelectPax(true, id);
        }
        return false;
    }

    private bool SearchPaxMonster() =>
        SelectPax(false, CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterMartha, CardId.ExosisterStella, CardId.ExosisterElis);

    private bool SelectPax(bool summon, params int[] priority)
    {
        if (Card.Location != CardLocation.SpellZone) SelectSTPlace(null, true);
        oncePerTurnEffectActivatedList.Add(Card.Id);
        AI.SelectCard(priority);
        paxCallToField = summon;
        return true;
    }

    public bool ExosisterPaxActivateForEndSearch()
    {
        if (potActivate || Bot.LifePoints <= 800 || (Duel.Player != 0 && Duel.Phase < DuelPhase.End)) return false;
        int[] priority = [CardId.ExosisterVadis, CardId.ExosisterMartha, CardId.ExosisterReturnia, CardId.ExosisterStella,
            CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterArment, CardId.ExosisterElis];
        return priority.Any(id => !Bot.HasInHandOrHasInMonstersZone(id) && !Bot.HasInSpellZone(id) && Bot.HasInDeck(id))
            && SearchPaxMonster();
    }
}
