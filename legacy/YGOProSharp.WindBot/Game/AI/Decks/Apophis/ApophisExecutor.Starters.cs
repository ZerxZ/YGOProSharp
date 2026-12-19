namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool AnubisTheLastJudgeActivate()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (CheckWhetherNegated()) return false;
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        // select target on enemy field
        List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: false, selfType: CardType.Monster, forNegate: false);
        if (targetList.Count > 0)
        {
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public bool AnubisTheLastJudgeSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave))
        {
            return false;
        }

        if (Duel.MainPhase.ActivableCards.Contains(Card))
        {
            // whether should activate
            if (!CheckWhetherNegated() || !DefaultCheckWhetherBotWillBeBanished(Card))
            {
                return false;
            }
        }

        anubisTheLastJudgeSpSummoningStep = 1;
        return true;
    }

    public bool PrimiteDragonEtherBerylActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return !CheckWhetherNegated();
        }
        // to grave
        if (ActivateDescription == Util.GetStringId(CardId.PrimiteDragonEtherBeryl, 1))
        {
            if (!Util.IsTurn1OrMain2())
            {
                return false;
            }

            // summoning Labradorite instead?
            bool notCalledLode = !activatedCardIdList.Contains(CardId.PrimiteLordlyLode + 1);
            if (notCalledLode)
            {
                // can summon?
                bool enabledLodeFlag = Bot.GetSpells().Any(c => c.IsCode(CardId.PrimiteLordlyLode) && c.IsFaceup() && !c.IsDisabled());
                bool existsLode = Bot.GetSpells().Any(c => c.IsCode(CardId.PrimiteLordlyLode) && c.IsFacedown());
                existsLode = Bot.HasInHand(CardId.PrimiteLordlyLode) && Bot.GetSpellCount() < 5;
                enabledLodeFlag |= existsLode && !activatedCardIdList.Contains(CardId.PrimiteLordlyLode);

                if (enabledLodeFlag)
                {
                    return false;
                }
            }

            // whether can recycle next turn?
            List<int> apophisCardIdList = new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity };
            bool recycleFlag = Bot.HasInHand(apophisCardIdList)
                || Bot.HasInSpellZone(apophisCardIdList)
                || Bot.GetMonsters().Any(c => c.IsFaceup() && apophisCardIdList.Contains(c.Id));
            return !DefaultCheckWhetherBotWillBeBanished(Card) && (!CheckWhetherNegated() || recycleFlag);
        }
        else
        {
            // search
            return !CheckWhetherNegated();
        }
    }

    public bool TheManWithTheMarkActivate()
    {
        return !CheckWhetherNegated() && DefaultCheckWhetherBotCanSearch();
    }

    public bool Level4MonsterSummon()
    {
        if (!Card.IsCode(CardId.PrimiteDragonEtherBeryl, CardId.TheManWithTheMark))
        {
            return false;
        }

        bool canSummonDragon = Bot.HasInHand(CardId.PrimiteDragonEtherBeryl);
        if (!activatedCardIdList.Contains(CardId.PrimiteLordlyLode) && DefaultCheckWhetherBotCanSearch())
        {
            canSummonDragon |= Bot.HasInHand(CardId.PrimiteLordlyLode) && Bot.GetSpellCountWithoutField() < 5;
            canSummonDragon |= Bot.GetSpells().Any(c => c.IsCode(CardId.PrimiteLordlyLode) && c.IsFacedown());
        }
        if (canSummonDragon)
        {
            bool summonFlag = false;
            // summon to search?
            if (!CheckWhetherNegated(true, true) && CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth))
            {
                summonFlag |= !activatedCardIdList.Contains(CardId.PrimiteLordlyLode) && !Bot.HasInHandOrInSpellZone(CardId.PrimiteLordlyLode) && Bot.HasInDeck(CardId.PrimiteLordlyLode);
                summonFlag |= Bot.HasInDeck(CardId.PrimiteDrillbeam);
            }

            // summon to recycle beam
            if (!Bot.HasInMonstersZone(CardId.PrimiteDragonEtherBeryl, faceUp: true) && !activatedCardIdList.Contains(CardId.PrimiteDrillbeam + 1)
                && Bot.HasInGraveyard(CardId.PrimiteDrillbeam) && Bot.GetSpellCountWithoutField() < 5)
            {
                summonFlag = true;
            }

            if (summonFlag && Card.IsCode(CardId.PrimiteDragonEtherBeryl))
            {
                summonCount--;
                return true;
            }
        }

        bool canSummonMan = Bot.HasInHand(CardId.TheManWithTheMark);
        canSummonMan |= Bot.HasInHand(CardId.AnubisTheLastJudge) && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.TheManWithTheMark) && !activatedCardIdList.Contains(CardId.AnubisTheLastJudge);
        if (Bot.HasInHandOrInSpellZone(CardId.TreasuresOfTheKings) && !activatedCardIdList.Contains(CardId.TreasuresOfTheKings + 1) && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.TheManWithTheMark))
        {
            canSummonMan |= Bot.Graveyard.Any(c => c.IsTrap());
            int facedownCardCount = Bot.GetSpells().Count(c => c.IsFacedown());
            facedownCardCount += Bot.GetMonsters().Count(c => c.IsFacedown());
            facedownCardCount += GetCanSetSpells().Count();
            canSummonMan |= facedownCardCount >= 2;
        }
        if (canSummonMan && Card.IsCode(CardId.TheManWithTheMark))
        {
            summonCount--;
            return true;
        }

        // summon for synchro level 10 monster
        if (Bot.ExtraDeck.Any(c => c.HasType(CardType.Synchro) && c.Level == 10))
        {
            // have labradorite dragon
            bool haveTunerFlag = Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(CardId.LabradoriteDragon) && c.IsTuner());
            haveTunerFlag |= !activatedCardIdList.Contains(CardId.PrimiteLordlyLode + 1) && Bot.HasInSpellZone(CardId.PrimiteLordlyLode, true, true);
            if (haveTunerFlag)
            {
                summonCount--;
                return true;
            }
        }

        return false;
    }
}
