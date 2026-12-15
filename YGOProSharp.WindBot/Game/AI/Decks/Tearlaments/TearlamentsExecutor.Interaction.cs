namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool PredaplantDragostapeliaEffect()
    {
        ClientCard card = Util.GetLastChainCard();
        if (card != null && card.Controller != 0 && card.Location == CardLocation.MonsterZone && !card.IsShouldNotBeTarget() && !dragostapeliaTargets.Contains(card))
        {
            dragostapeliaTarget = card;
            return true;
        }
        return false;
    }

    private bool SpellActivate()
    {
        return Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.IsFacedown());
    }

    private bool PrimevalPlanetPerlereinoEffect()
    {
        if (SpellActivate()) return true;
        else
        {
            ClientCard card = Util.GetLastChainCard();
            if (card != null && card.Controller == 0 && card.Id == CardId.TearlamentsKaleidoHeart) return false;
            return DestroyEnemyCard();
        }
    }

    private bool DestroyEnemyCard()
    {
        if (Duel.Player == 0 && Card.Id == CardId.PrimevalPlanetPerlereino && !chainCandidates.Any(ccard => ccard != null && !ccard.IsDisabled() && ccard.Controller == 0 && ccard.Id == CardId.TearlamentsKitkallos)
            && Bot.HasInMonstersZone(CardId.TearlamentsKitkallos) && !activate_TearlamentsKitkallos_3
            && !AllActivated())
        {
            List<ClientCard> temp = [];
            List<ClientCard> temp2 = [];
            foreach (var ccard in Bot.GetMonsters())
            {
                if (ccard == null) continue;
                if (ccard.Id == CardId.TearlamentsKitkallos && ccard.IsDisabled()) temp.Add(ccard);
                else if (ccard.Id == CardId.TearlamentsKitkallos) temp2.Add(ccard);
            }
            temp.AddRange(temp2);
            AI.SelectCard(temp);
            activate_PrimevalPlanetPerlereino_2 = true;
            return true;
        }
        ClientCard card = Util.GetProblematicEnemyMonster(0, true);
        if (card != null && (tgcard == null || tgcard != card))
        {
            AI.SelectCard(card);
            tgcard = card;
            return true;
        }
        card = Util.GetBestEnemySpell(true);
        if (card != null && (tgcard == null || tgcard != card))
        {
            AI.SelectCard(card);
            tgcard = card;
            return true;
        }
        List<ClientCard> cards = GetZoneCards(CardLocation.Onfield, Enemy);
        cards = cards.Where(tcard => tcard != null && !tcard.IsShouldNotBeTarget() && (tgcard == null || tcard != tgcard)).ToList();
        if (cards.Count <= 0) return false;
        cards.Sort(CardContainer.CompareCardAttack);
        cards.Reverse();
        tgcard = cards[0];
        AI.SelectCard(cards);
        if (Card.Id == CardId.PrimevalPlanetPerlereino) activate_PrimevalPlanetPerlereino_2 = true;
        return true;
    }

    private bool ElderEntityNtssEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return DestroyEnemyCard();
        }
        else return true;
    }

    private bool TearlamentsScreamEffect_1()
    {
        return SpellActivate();
    }

    private bool NaelshaddollArielEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return Enemy.Graveyard.Count(card => card != null && !avoidBanishing.Contains(card.Id)) > 0;
        }
        else
        {
            SetSpSummon();
            return true;
        }
    }

    private bool SpellSet()
    {
        if (Card.Id == CardId.TearlamentsSulliek) return !Bot.GetSpells().Any(card => card != null && card.Id == CardId.TearlamentsSulliek && (card.IsFacedown() || (card.IsFaceup() && !card.IsDisabled())));
        return Card.HasType(CardType.QuickPlay) || Card.HasType(CardType.Trap);
    }

    private bool ShaddollDragonEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            ClientCard card = Util.GetBestEnemySpell();
            List<ClientCard> cards = Enemy.GetSpells().Where(ccard => tgcard == null || tgcard != ccard).ToList();
            if (card != null && (tgcard == null || tgcard != card)) { AI.SelectCard(card); return true; }
            else if (cards.Count > 0) { AI.SelectCard(cards); return true; }
            return false;
        }
        else return true;
    }

    private bool TearlamentsSulliekEffect()
    {
        if (SpellActivate() || Card.Location != CardLocation.SpellZone) return true;

        ClientCard card = Util.GetLastChainCard();
        if (card != null && card.Controller == 1 && card.Location == CardLocation.MonsterZone
            && !card.IsShouldNotBeTarget())
        {
            if (dragostapeliaCard != null && dragostapeliaCard.Location == CardLocation.MonsterZone && dragostapeliaCard.IsFaceup()
                && dragostapeliaTargets.Contains(card)) return false;
            sulliekTarget = card;
            return true;
        }

        if (Duel.Player != 1 && Duel.Phase != DuelPhase.End) return false;
        if (Duel.LastChainPlayer == 0 || Duel.CurrentChain.Any(c => c?.Controller == 0 && IsFusionTrigger(c.Id))) return false;
        if (!CanUseSulliekForFusion() || !CanSpecialSummon()) return false;

        var targets = Enemy.GetMonsters().Where(c => !c.IsShouldNotBeTarget() && c.IsFaceup()).ToList();
        targets.Sort(CardContainer.CompareCardAttack);
        sulliekTarget = targets.LastOrDefault();
        return true;
    }

    private bool CanUseSulliekForFusion()
    {
        if (Bot.HasInMonstersZone(CardId.TearlamentsKitkallos, false, false, true)
            && !activate_TearlamentsKitkallos_3 && CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua)
            && HasFusionTriggerInDeck() && Bot.GetMonsterCount() < 3) return true;
        if (HasFusionInDecks() && (Bot.HasInMonstersZone(CardId.TearlamentsScheiren)
            || Bot.HasInMonstersZone(CardId.TearlamentsHavnis) || Bot.HasInMonstersZone(CardId.TearlamentsMerrli)))
            return true;
        return !activate_TearlamentsReinoheart_2 && Bot.HasInMonstersZone(CardId.TearlamentsReinoheart)
            && (HasUnusedTrigger(CardLocation.Hand)
                || (Bot.Hand.Any(c => c != null && c.HasSetcode(TearlamentsSetcode)) && HasUnusedTrigger(CardLocation.Deck)))
            && CanPlanFusion(TearlamentsSetcode, (int)CardRace.Aqua);
    }
}
