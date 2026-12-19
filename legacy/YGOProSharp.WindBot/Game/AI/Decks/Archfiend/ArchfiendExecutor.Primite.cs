namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    public bool PrimiteDragonEtherBerylActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return !CheckWhetherNegated();
        }
        // to grave
        if (ActivateDescription == Util.GetStringId(CardId.PMBeryl, 1))
        {
            return false;

        }
        else
        {
            // search
            return !CheckWhetherNegated();
        }
    }

    public bool PrimiteDrillbeamActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (CheckWhetherNegated()) return false;

            // check whether can active
            bool canActivate = Bot.HasInHand(CardId.PMLL) || Bot.HasInHand(CardId.PMBeryl);
            canActivate |= Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(CardId.SMSkull));
            canActivate |= Bot.GetSpellCountWithoutField() <= 3;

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
        if (Bot.HasInMonstersZone(CardId.PMBeryl, faceUp: true) && !activatedCardIdList.Contains(CardId.PMDR + 1)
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
        if (Bot.HasInHandOrHasInMonstersZone(CardId.PMBeryl) && DefaultCheckWhetherBotCanSearch())
        {
            // for search drillbeam
            activateFlag |= Bot.HasInDeck(CardId.PMDR);
            activateFlag |= summonCount <= 0 && Card.Location == CardLocation.SpellZone && Card.IsFacedown();
        }
        if (summonCount > 0 && !Bot.HasInHand(CardId.PMBeryl) && Bot.HasInDeck(CardId.PMBeryl) && DefaultCheckWhetherBotCanSearch())
        {
            // for search ether beryl
            activateFlag |= Bot.HasInGraveyard(CardId.PMDR);
            activateFlag |= !CheckWhetherNegated(true, true, CardType.Monster);
        }
        if (Bot.HasInHandOrHasInMonstersZone(CardId.SMSkull) && DefaultCheckWhetherBotCanSearch())
        {
            // for search drillbeam
            activateFlag |= Bot.HasInDeck(CardId.PMDR);
            activateFlag |= summonCount <= 0 && Card.Location == CardLocation.SpellZone && Card.IsFacedown();
        }
        if (!Bot.HasInSpellZone(CardId.PMLL, true, true))
        {
            // for activate it
            activateFlag |= DefaultCheckWhetherBotCanSearch();

            // for special summon
            bool hasSMSkull = Bot.HasInHand(CardId.SMSkull)
                             || Bot.HasInDeck(CardId.SMSkull)
                             || Bot.HasInGraveyard(CardId.SMSkull);

            if (!hasSMSkull)
            {
                return false;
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
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public bool PrimiteLordlyLodeSpSummonCheck()
    {
        if (Bot.HasInMonstersZone(CardId.SMSkull, faceUp: true))
        {
            return false;
        }
        if (!IsBadHandForPrimiteLodeSpSummon())
            return false;
        // special summon
        CardLocation loc;
        if (Bot.HasInHand(CardId.SMSkull))
        {
            loc = CardLocation.Hand;
        }
        else if (Bot.HasInDeck(CardId.SMSkull))
        {
            loc = CardLocation.Deck;
        }
        else if (Bot.HasInGraveyard(CardId.SMSkull))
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

    private bool IsBadHandForPrimiteLodeSpSummon()
    {
        // ถ้ามี play หลักอื่นอยู่ ยังไม่ถือว่ามือเน่า
        if (HasArchfiendPlayableStarter())
            return false;

        // ถ้ายัง Normal Beryl/Highness ได้ ยังไม่ต้องใช้ LL SS
        if (summonCount >= 0 && Bot.HasInHand(CardId.PMBeryl))
            return false;

        if (summonCount >= 0 && Bot.HasInHand(CardId.Highness) && HasArchfiendCostInGrave())
            return false;

        // ถ้ามี Origin + มี cost ให้เล่นเองได้ ก็ยังไม่เน่า
        if (Bot.HasInHand(CardId.Origin) && GetOriginTributeCost() != null)
            return false;

        // ถ้ามี Royal แล้วยังไม่ได้ใช้ ก็ยังมี play
        if (Bot.HasInHand(CardId.Royal) && !IsArchfiendCardUsedThisTurn(CardId.Royal))
            return false;

        // ถ้ามี Strategy/Usurpation แล้วยังไม่ได้ใช้ ก็ยังมีทางต่อ
        if (Bot.HasInHand(CardId.Strategy) && !IsArchfiendCardUsedThisTurn(CardId.Strategy))
            return false;

        if (Bot.HasInHand(CardId.Usurpation) && !IsArchfiendCardUsedThisTurn(CardId.Usurpation))
            return false;

        // ถ้า PMDR อยู่ในมือ/เซ็ตไว้แล้ว ก็ยังมี interaction ไม่จำเป็นต้องฝืน SS
        if (Bot.HasInHand(CardId.PMDR) || Bot.HasInSpellZone(CardId.PMDR))
            return false;

        return true;
    }

    private bool HasArchfiendPlayableStarter()
    {
        if (Bot.HasInHand(CardId.Royal) && !IsArchfiendCardUsedThisTurn(CardId.Royal))
            return true;

        if (Bot.HasInHand(CardId.Strategy)
            && !IsArchfiendCardUsedThisTurn(CardId.Strategy)
            && HasArchfiendCostForStrategy())
            return true;

        if (Bot.HasInHand(CardId.Usurpation)
            && !IsArchfiendCardUsedThisTurn(CardId.Usurpation)
            && !IsArchfiendCardUsedThisTurn(CardId.Playtime)
            && GetUsurpationTrapToSet() != 0)
            return true;

        if (Bot.HasInHand(CardId.Origin) && GetOriginTributeCost() != null)
            return true;

        if (HasRegenArchPlayableWithoutOther2500())
            return true;

        return false;
    }

    private bool HasRegenArchPlayableWithoutOther2500()
    {
        bool hasRegenArch =
            Bot.HasInHand(CardId.RegenArch)
            || Bot.HasInMonstersZone(CardId.RegenArch, faceUp: true);

        if (!hasRegenArch)
            return false;

        bool hasOtherAtk2500Monster =
            Bot.GetMonsters().Any(c =>
                c != null
                && c.IsFaceup()
                && !c.IsCode(CardId.RegenArch)
                && c.Attack == 2500);

        return !hasOtherAtk2500Monster;
    }
}
