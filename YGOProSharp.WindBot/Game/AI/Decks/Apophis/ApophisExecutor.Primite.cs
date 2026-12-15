namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool PotOfExtravaganceActivate()
    {
        if (CheckWhetherNegated()) return false;
        SelectSTPlace(Card, true);
        AI.SelectOption(1);
        return true;
    }

    public bool TerraformingActivate()
    {
        if (CheckWhetherNegated()) return false;
        SelectSTPlace(Card, true);
        return true;
    }

    public bool PrimiteDrillbeamActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated()) return false;

            // check whether can active
            bool canActivate = Bot.HasInHand(CardId.PrimiteLordlyLode) || Bot.HasInHand(CardId.PrimiteDragonEtherBeryl);
            canActivate |= Bot.HasInSpellZone(CardId.ApophisTheSerpent) || Bot.HasInSpellZone(CardId.ApophisTheSwampDeity);
            canActivate |= Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity, CardId.LabradoriteDragon));
            canActivate |= Bot.HasInHand(CardId.ApophisTheSwampDeity) && Bot.GetSpellCountWithoutField() <= 3;

            if (canActivate)
            {
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }

            // cannot activate
            return false;
        }

        // negate
        if (CheckWhetherNegated(true, true, CardType.Spell))
        {
            return false;
        }

        bool activateFlag = false;

        // negate problematic enemy card
        List<ClientCard> problematicEnemyCardList = GetProblematicEnemyCardList(true, false, CardType.Spell);
        if (problematicEnemyCardList.Count(c => !c.IsDisabled()) > 0)
        {
            problematicEnemyCardList.RemoveAll(c => currentNegateCardList.Contains(c));
            if (problematicEnemyCardList.Count > 0)
            {
                activateFlag = true;
            }
        }

        // negate cards on chain
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card.Controller == 1 && card.IsOnField() && card.IsFaceup() && !card.IsDisabled() && !currentNegateCardList.Contains(card)
                && CheckCanBeTargeted(card, true, CardType.Spell) && CheckCardShouldNegate(card))
            {
                activateFlag = true;
            }
        }

        // can recycle, so activate it
        if (Bot.HasInMonstersZone(CardId.PrimiteDragonEtherBeryl, faceUp: true) && !activatedCardIdList.Contains(CardId.PrimiteDrillbeam + 1)
            && (CurrentTiming & hintToHand) == 0)
        {
            List<ClientCard> targetList = GetNormalEnemyTargetList(true, true, CardType.Spell, true);
            if (targetList.Count > 0)
            {
                activateFlag = true;
            }
        }

        // become target
        if (DefaultOnBecomeTarget())
        {
            activateFlag |= Enemy.GetSpells().Any(c => c.IsFaceup() && !c.IsDisabled() && CheckCanBeTargeted(c, true, CardType.Spell));
            activateFlag |= Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && CheckCanBeTargeted(c, true, CardType.Spell));
        }

        if (Duel.Phase == DuelPhase.BattleStep)
        {
            // remove problematic enemy monster
            ClientCard problematicEnemyMonster = GetProblematicEnemyMonster(0, true, true, CardType.Spell);
            if (problematicEnemyMonster != null && !problematicEnemyMonster.IsDisabled())
            {
                activateFlag = true;
            }
        }

        if (activateFlag)
        {
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }

    public bool PrimiteLordlyLodeActivate()
    {
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup()) return false;
        if (!PrimiteLordlyLodeActivateCheck()) return false;
        SelectSTPlace(Card, true);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool PrimiteLordlyLodeActivateCheck()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        bool activateFlag = false;
        if (Bot.HasInHandOrHasInMonstersZone(CardId.PrimiteDragonEtherBeryl) && DefaultCheckWhetherBotCanSearch())
        {
            // for search drillbeam
            activateFlag |= Bot.HasInDeck(CardId.PrimiteDrillbeam);
            activateFlag |= summonCount <= 0 && Card.Location == CardLocation.SpellZone && Card.IsFacedown();
        }
        if (summonCount > 0 && !Bot.HasInHand(CardId.PrimiteDragonEtherBeryl) && Bot.HasInDeck(CardId.PrimiteDragonEtherBeryl) && DefaultCheckWhetherBotCanSearch())
        {
            // for search ether beryl
            activateFlag |= Bot.HasInGraveyard(CardId.PrimiteDrillbeam);
            activateFlag |= CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth) && !CheckWhetherNegated(true, true, CardType.Monster);
        }
        if (!Bot.HasInSpellZone(CardId.PrimiteLordlyLode, true, true))
        {
            // for activate it
            activateFlag |= DefaultCheckWhetherBotCanSearch();

            // for special summon
            CardLocation loc;
            if (Bot.HasInHand(CardId.LabradoriteDragon))
            {
                loc = CardLocation.Hand;
            }
            else if (Bot.HasInDeck(CardId.LabradoriteDragon))
            {
                loc = CardLocation.Deck;
            }
            else if (Bot.HasInGraveyard(CardId.LabradoriteDragon))
            {
                loc = CardLocation.Grave;
            }
            else
            {
                return false;
            }
            int drawCount = GetSpecialSummonDrawCount(loc);
            if (drawCount < 2)
            {
                activateFlag |= Bot.GetMonsters().Any(c => c.IsFaceup() && c.Level == 4 && !c.HasType(CardType.Xyz | CardType.Link))
                    && Bot.ExtraDeck.Any(c => c.IsFaceup() && c.Level == 10 && c.HasType(CardType.Synchro));
            }
        }
        if (Card.Location == CardLocation.SpellZone && Card.IsFacedown())
        {
            activateFlag |= DefaultCheckWhetherBotCanSearch();
        }
        return activateFlag;
    }

    public bool PrimiteLordlyLodeSpSummon()
    {
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
        {
            // add activating flag
            if (CheckWhetherNegated()) return false;
            if (!PrimiteLordlyLodeSpSummonCheck()) return false;
            activatingLodeSpSummonEffect = true;
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public bool PrimiteLordlyLodeSpSummonCheck()
    {
        // special summon
        CardLocation loc;
        if (Bot.HasInHand(CardId.LabradoriteDragon))
        {
            loc = CardLocation.Hand;
        }
        else if (Bot.HasInDeck(CardId.LabradoriteDragon))
        {
            loc = CardLocation.Deck;
        }
        else if (Bot.HasInGraveyard(CardId.LabradoriteDragon))
        {
            loc = CardLocation.Grave;
        }
        else
        {
            return false;
        }
        int drawCount = GetSpecialSummonDrawCount(loc);
        return drawCount < 2;
    }
}
