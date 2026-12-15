namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    // TODO extra summon
    public bool AbyssDwellerSummonCheck()
    {
        bool flag = EnemyDeckHasType(SetcodeAtlantean);
        flag |= EnemyDeckHasType(SetcodeOrcust);
        flag |= EnemyDeckHasType(SetcodePhantomKnight);
        flag |= EnemyDeckHasType(SetcodeTearlaments);

        int enemyDeckTotalCount = Enemy.Hand.Count() + Enemy.Deck.Count() + Enemy.Graveyard.Count() + Enemy.Banished.Count() + Enemy.ExtraDeck.Count();
        if (enemyDeckTotalCount > 65)
        {
            flag |= !EnemyDeckHasType(SetcodeInfernoid);
        }

        return flag;
    }

    public bool Number41BagooskatheTerriblyTiredTapirSummonCheck()
    {
        bool flag = EnemyDeckHasType(SetcodeFloowandereeze);
        flag |= EnemyDeckHasType(SetcodeBranded);
        // flag |= EnemyDeckHasType(SetcodeRyzeal); // not very effective
        flag &= Util.IsTurn1OrMain2();

        return flag;
    }

    public bool TornadoDragonSummonCheck()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;
        bool flag = EnemyDeckHasType(SetcodeLabrynth);
        flag |= Enemy.SpellZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled() && c.IsFloodgate());
        flag |= Enemy.SpellZone.Count(c => c != null && !c.IsShouldNotBeMonsterTarget() && !NotToDestroySpellTrap.Contains(c.Id)) >= 3;
        flag |= !Util.IsTurn1OrMain2() && !botSolvedCardIdList.Contains(_CardId.EvilswarmExcitonKnight) && Enemy.GetMonsterCount() == 0
               && Enemy.SpellZone.Count(c => c != null && !c.IsShouldNotBeMonsterTarget() && !NotToDestroySpellTrap.Contains(c.Id)) > 0;

        return flag;
    }

    public bool EvilswarmExcitonKnightSpSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster) || Duel.Turn == 1) return false;

        return DefaultEvilswarmExcitonKnightSummon();
    }

    public bool LessSpSummonExtra()
    {
        if (!CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;

        // No.41
        ClientCard no41 = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir));
        if (no41 != null)
        {
            if (Number41BagooskatheTerriblyTiredTapirSummonCheck())
            {
                if (Card != no41) return false;

                // Select 2 monster with lowest defense
                List<ClientCard> materialList = GetLevel4OnField(null);
                if (materialList.Count() >= 2)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
            }
        }
        // abyss
        ClientCard abyss = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.AbyssDweller));
        if (abyss != null)
        {
            if (AbyssDwellerSummonCheck())
            {
                if (Card != abyss) return false;

                // Select 2 monster with lowest defense
                List<ClientCard> materialList = GetLevel4OnField(null);
                if (materialList.Count() >= 2)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
            }
        }
        // deadnader
        ClientCard deadnader = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.RyzealDeadnader));
        if (deadnader != null)
        {
            List<ClientCard> materialList = GetLevel4OnField(c => c.HasSetcode(SetcodeRyzeal));
            if (materialList.Count() >= 2)
            {
                if (Card != deadnader) return false;
                AI.SelectMaterials(materialList);
                return true;
            }
        }

        return false;
    }

    public bool FirstRyzealDuodriveSpSummon()
    {
        if (!RyzealDuodriveSpSummonCheck()) return false;
        if (Bot.Graveyard.Count(c => c.HasSetcode(SetcodeRyzeal) && c.IsMonster()) == 0)
        {
            if (!CheckShouldNoMoreSpSummon(CardLocation.Hand) && Bot.HasInHand(CardId.ExRyzeal)
                && !spSummonedCardIdList.Contains(CardId.ExRyzeal) && Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.ExRyzeal))
                && Bot.ExtraDeck.Count(c => c.IsCode(CardId.RyzealDeadnader, CardId.RyzealDuodrive)) > 2)
            {
                return false;
            }
        }

        List<ClientCard> materialList = GetLevel4OnField(null);
        List<ClientCard> materialExceptNode = materialList
            .Where(c => !(c.IsCode(CardId.NodeRyzeal) && !c.IsDisabled() && !activatedCardIdList.Contains(CardId.NodeRyzeal))).ToList();

        if (materialExceptNode.Count() >= 2)
        {
            AI.SelectMaterials(materialExceptNode.Take(2).ToList());
            return true;
        }
        if (materialList.Count() > 2 && !CheckCanContinueSummon())
        {
            AI.SelectMaterials(materialList.Take(2).ToList());
            return true;
        }
        if (materialList.Count() >= 2 && !CheckCanContinueSummon(true))
        {
            AI.SelectMaterials(materialList.Take(2).ToList());
            return true;
        }

        return false;
    }

    public bool RyzealDuodriveSpSummonCheck()
    {
        bool checkFlag = Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.RyzealDuodrive));
        checkFlag &= !Bot.HasInMonstersZone(CardId.RyzealDuodrive, true, true, true);
        checkFlag &= Bot.GetCardCountInDeck(new[] { CardId.IceRyzeal, CardId.ThodeRyzeal, CardId.NodeRyzeal, CardId.ExRyzeal, CardId.RyzealPlugIn, CardId.RyzealCross }) >= 2;
        checkFlag &= !DefaultCheckWhetherCardIdIsNegated(CardId.RyzealDuodrive);
        checkFlag &= !activatedCardIdList.Contains(CardId.RyzealDuodrive + 1);
        checkFlag &= !CheckWhetherNegated(true, true, CardType.Monster);
        checkFlag &= DefaultCheckWhetherBotCanSearch();
        checkFlag &= !CheckShouldNoMoreSpSummon(CardLocation.Extra);

        return checkFlag;
    }

    public bool SecondXyzSummon()
    {
        if (Card.Location != CardLocation.Extra) return false;

        int level4Count = GetLevel4FinalCountOnField(true, out _);
        bool result = SecondXyzSummonInner();
        Logger.DebugWriteLine("Second Xyz Count: " + level4Count.ToString());
        Logger.DebugWriteLine("Second Xyz Summon: " + result.ToString());
        return result;
    }
}
