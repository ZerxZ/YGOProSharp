namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    public bool ForLinkSummon()
    {
        if (Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained))) return false;
        if (Card.Level > 4) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!Bot.HasInExtra(CardId.UnchainedSoulLordOfYama)) return false;

        // check whether need summon for material count
        List<ClientCard> materialList = GetCanBeUsedForLinkMaterial(true, card => !card.HasRace(CardRace.Fiend));
        int materialCount = materialList.Count();
        if (!activatedCardIdList.Contains(CardId.UnchainedSoulOfSharvara) && Bot.GetSpells().Any(card => card.IsFacedown())
            && (!activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama) || Bot.HasInHand(CardId.UnchainedSoulOfSharvara))) materialCount++;
        if (materialCount != 2)
        {
            if (materialCount != 1 || !materialList.Any(card => card.IsCode(CardId.UnchainedSoulLordOfYama))) return false;
        }

        if (!Bot.HasInExtra(CardId.UnchainedSoulLordOfYama) && !materialList.Any(card => card.HasSetcode(SetcodeUnchained))) return false;
        bool needSummon = false;
        needSummon |= Enemy.GetMonsterCount() > 0 && Bot.HasInExtra(CardId.UnchainedSoulOfAnguish);
        needSummon |= Bot.HasInExtra(CardId.UnchainedSoulOfRage);
        if (needSummon)
        {
            // use monster with least attack
            YGOProSharp.Core.Cards.NamedCard thisCardData = CardDatabase.Get(Card.Id);
            if (thisCardData == null) return false;
            if (thisCardData.Race != (int)CardRace.Fiend) return false;
            foreach (ClientCard hand in Bot.Hand)
            {
                YGOProSharp.Core.Cards.NamedCard compareCardData = CardDatabase.Get(hand.Id);
                if (compareCardData == null) continue;
                if (!compareCardData.HasType(CardType.Monster) || compareCardData.Level > 4) continue;
                if (compareCardData.Attack < thisCardData.Attack) return false;
            }
            summoned = true;
            return true;
        }

        return false;
    }

    public bool ForSynchroSummon()
    {
        if (Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained))) return false;
        if (!Card.IsCode(new List<int> { CardId.LabrynthStovieTorbie, CardId.ArianeTheLabrynthServant, CardId.AriannaTheLabrynthServant })) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!Bot.HasInExtra(CardId.ChaosAngel) || dimensionalBarrierAnnouced.Contains(HintMsg.SYNCHRO)) return false;

        bool checkFlag = GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count() > 0 && !CheckWhetherNegated(true, true, CardType.Monster);
        if (Card.IsCode(CardId.LabrynthStovieTorbie))
        {
            if (!Bot.GetMonsters().Any(card => card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link)
                && card.Level == 8 && card.HasAttribute(CardAttribute.Light | CardAttribute.Dark))) return false;
            summoned = true;
            return true;
        }
        else
        {
            if (!Bot.GetMonsters().Any(card => card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link)
                && card.Level == 6 && card.HasAttribute(CardAttribute.Light | CardAttribute.Dark))) return false;
            summoned = true;
            return true;
        }
    }

    public bool ForAnimaSummon()
    {
        if (banSpSummonExceptFiendCount > 0 || !Bot.HasInExtra(CardId.RelinquishedAnima)) return false;
        if (CheckWhetherNegated() || Duel.Turn == 1) return false;

        bool checkFlag = Bot.MonsterZone[1] == null && Enemy.MonsterZone[6] != null && Enemy.MonsterZone[6].HasType(CardType.Link) && Enemy.MonsterZone[6].HasLinkMarker(CardLinkMarker.Top);
        checkFlag |= Bot.MonsterZone[3] == null && Enemy.MonsterZone[5] != null && Enemy.MonsterZone[5].HasType(CardType.Link) && Enemy.MonsterZone[5].HasLinkMarker(CardLinkMarker.Top);
        if (Bot.GetMonstersExtraZoneCount() == 0) checkFlag |= Enemy.MonsterZone[1] != null || Enemy.MonsterZone[3] != null;

        return checkFlag;
    }

    public bool LabrynthForCooClockSummon()
    {
        if (!cooclockAffected) return false;
        if (Card.Level > 4 || !Card.HasSetcode(SetcodeLabrynth)) return false;
        bool welcomeFlag = Bot.Hand.Any(card => (card.IsCode(CardId.WelcomeLabrynth) && !activatedCardIdList.Contains(CardId.WelcomeLabrynth))
            || (card.IsCode(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth)));
        welcomeFlag |= Bot.GetSpells().Any(card => card.IsFacedown() && setTrapThisTurn.Contains(card) && (
            (card.IsCode(CardId.WelcomeLabrynth) && !activatedCardIdList.Contains(CardId.WelcomeLabrynth))
            || (card.IsCode(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth))));
        if (welcomeFlag && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth)))
        {
            // summon highest attack
            int currentAttack = 0;
            YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(Card.Id);
            if (cardData != null) currentAttack = cardData.Attack;
            List<ClientCard> summonList = Bot.Hand.Where(card => card.IsMonster() && card.Level <= 4 && card.HasSetcode(SetcodeLabrynth)).ToList();
            foreach (ClientCard checkCard in summonList)
            {
                cardData = CardDatabase.Get(checkCard.Id);
                if (cardData != null && cardData.Attack < currentAttack) return false;
            }

            return true;
        }
        return false;
    }

    public bool ForBigWelcomeSummon()
    {
        if (Bot.HasInSpellZone(CardId.BigWelcomeLabrynth) && Bot.GetMonsterCount() == 0 && Card.Level <= 4)
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool PotOfExtravaganceActivate()
    {
        if (CheckWhetherNegated()) return false;
        SelectSTPlace(Card, true);
        activatedCardIdList.Add(Card.Id);
        AI.SelectOption(1);
        return true;
    }
}
