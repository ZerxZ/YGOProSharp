namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool TwinsOfTheEclipseSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (Util.IsTurn1OrMain2())
        {
            bool hasNode = Bot.HasInHand(CardId.NodeRyzeal) && !spSummonedCardIdList.Contains(CardId.NodeRyzeal);
            hasNode |= Bot.HasInMonstersZone(CardId.NodeRyzeal, true, false, true);
            if (Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
            {
                hasNode |= Bot.Graveyard.Any(c => c.IsCode(CardId.NodeRyzeal));
                hasNode |= Bot.Banished.Any(c => c.IsFaceup() && c.IsCode(CardId.NodeRyzeal));
            }
            hasNode &= !activatedCardIdList.Contains(CardId.NodeRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.NodeRyzeal);

            List<ClientCard> materialList = new List<ClientCard>();
            ClientCard duoDriver = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.RyzealDuodrive));
            if (activatedCardIdList.Contains(CardId.RyzealDuodrive + 1) && duoDriver != null)
            {
                materialList.Add(duoDriver);
                hasNode |= !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay) && duoDriver.Overlays.Any(id => id == CardId.NodeRyzeal);
            }
            ClientCard no60 = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.Number60DugaresTheTimeless));
            if (no60 != null && (activatedCardIdList.Contains(CardId.Number60DugaresTheTimeless) || no60.IsDisabled()))
            {
                materialList.Add(no60);
                hasNode |= !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay) && no60.Overlays.Any(id => id == CardId.NodeRyzeal);
            }
            ClientCard no41 = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir));
            if (no41 != null)
            {
                materialList.Add(no41);
                hasNode |= !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Overlay) && no41.Overlays.Any(id => id == CardId.NodeRyzeal);
            }

            if (materialList.Count() >= 2 && hasNode)
            {
                AI.SelectMaterials(materialList);
                return true;
            }
        }
        else
        {
            if (botSolvedCardIdList.Contains(_CardId.EvilswarmExcitonKnight))
            {
                return false;
            }

            List<ClientCard> materialList = GetLevel4OnField(null);
            List<ClientCard> xyzMonsterList = Bot.MonsterZone.Where(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz) && c.Rank == 4 && c.Attack < 2500).ToList();
            int level4Count = GetLevel4FinalCountOnField(true, out bool hasNode) + xyzMonsterList.Count();

            if (level4Count < 4) return false;

            materialList.AddRange(xyzMonsterList);
            materialList = materialList.Where(c => c != null && c.Attack < 2500).OrderBy(c => c.GetDefensePower()).Take(2).ToList();
            if (materialList.Count() >= 2)
            {
                // check whether enemy have monster with 2more less than 2500
                bool checkFlag = Enemy.MonsterZone.Count(c => c != null && c.GetDefensePower() < 2500) >= 2 && !CheckWhetherNegated(true, true, CardType.Monster)
                    && !DefaultCheckWhetherCardIdIsNegated(CardId.TwinsOfTheEclipse);
                if (checkFlag && materialList.Sum(c => c.Attack) < 5000)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
                else if (materialList.Sum(c => botSolvedCardIdList.Contains(CardId.RyzealPlugIn) && !c.HasType(CardType.Xyz) ? 0 : c.Attack) < 2500
                    && !Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.RyzealDeadnader)))
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
            }
        }

        return false;
    }

    public bool FinalXyzSummon()
    {
        if (Card.Location != CardLocation.Extra) return false;

        int level4Count = GetLevel4FinalCountOnField(false, out _);
        bool result = FinalXyzSummonInner();
        Logger.DebugWriteLine("Final Xyz Count: " + level4Count.ToString());
        Logger.DebugWriteLine("Final Xyz Summon: " + result.ToString());

        return result;
    }

    public bool FinalXyzSummonInner()
    {
        // summon after duo driver
        if (RyzealDuodriveSpSummonCheck())
        {
            Logger.DebugWriteLine("Final: summon duodriver first");
            return false;
        }

        int level4Count = GetLevel4FinalCountOnField(false, out _);
        if (level4Count >= 4) return false;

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

        // tornado dragon
        if (deadnader == null)
        {
            ClientCard tornadoDragon = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.TornadoDragon));
            if (tornadoDragon != null && TornadoDragonSummonCheck() && Card == tornadoDragon)
            {
                // Select 2 monster with lowest defense
                List<ClientCard> materialList = GetLevel4OnField(null);
                if (materialList.Count() >= 2)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
            }
        }

        return false;
    }

    public bool DonnerDaggerFurHireSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            return false;
        }
        bool haveEnemyTarget = Enemy.MonsterZone.Any(c => c != null && !c.IsShouldNotBeMonsterTarget()) && !CheckWhetherNegated(true, true, CardType.Monster);

        List<ClientCard> illegalList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.Level != 4 && card.Rank != 4).OrderBy(c => c.GetDefensePower()).ToList();
        bool necessary = Bot.HasInHand(CardId.ExRyzeal) && !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !activatedCardIdList.Contains(CardId.ExRyzeal)
            && illegalList.Count() > 0;
        bool needDestory = !CheckWhetherNegated(true, true, CardType.Monster)
            && Enemy.MonsterZone.Any(c => c != null && !c.IsShouldNotBeMonsterTarget() && c.IsFloodgate() && !c.IsDisabled());
        necessary |= needDestory;

        if (necessary)
        {
            if (illegalList.Count() == 1 && haveEnemyTarget)
            {
                List<ClientCard> otherMaterialList = Bot.GetMonsters().Where(card => card.IsFaceup() && !illegalList.Contains(card) && (card.Owner == 1 || !card.HasType(CardType.Xyz))).ToList();
                otherMaterialList.Sort(CardContainer.CompareCardAttack);
                illegalList.AddRange(otherMaterialList);
            }

            if (illegalList.Count() > 1)
            {
                List<ClientCard> materialList = illegalList.Take(2).ToList();
                if (Util.GetBotAvailZonesFromExtraDeck(materialList) > 0)
                {
                    AI.SelectMaterials(materialList);
                    return true;
                }
            }
        }

        if (Duel.Phase == DuelPhase.Main2)
        {
            List<ClientCard> enemyOwnerMonsters = Bot.MonsterZone.Where(c => c != null && c.IsFaceup() && c.Owner == 1).OrderBy(c => c.GetDefensePower()).ToList();
            if (enemyOwnerMonsters.Count() > 0 && haveEnemyTarget)
            {
                if (enemyOwnerMonsters.Count() == 1)
                {
                    List<ClientCard> otherMaterialList = Bot.GetMonsters()
                        .Where(card => card.IsFaceup() && !enemyOwnerMonsters.Contains(card) && (!card.HasType(CardType.Xyz) || card.Overlays.Count() == 0))
                        .OrderBy(c => c.GetDefensePower()).ToList();
                    enemyOwnerMonsters.AddRange(otherMaterialList);
                }

                if (enemyOwnerMonsters.Count() > 1)
                {
                    List<ClientCard> materialList = enemyOwnerMonsters.Take(2).ToList();
                    if (Util.GetBotAvailZonesFromExtraDeck(materialList) > 0)
                    {
                        AI.SelectMaterials(materialList);
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
