namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool SecondXyzSummonInner()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;

        // summon after duo driver
        if (RyzealDuodriveSpSummonCheck()) {
            Logger.DebugWriteLine("Second: summon duodriver first");
            return false;
        }

        // check whether have 4 monsters for material.
        // if not, skip the second xyz monster.
        int level4Count = GetLevel4FinalCountOnField(true, out bool hasNode);
        if (level4Count < 4) return false;

        // select which monster to summon
        List<ClientCard> materialList = GetLevel4OnField(null);
        List<ClientCard> materialExceptNode = materialList
            .Where(c => !(c.IsCode(CardId.NodeRyzeal) && !c.IsDisabled() && !activatedCardIdList.Contains(CardId.NodeRyzeal))).ToList();

        // abyss
        ClientCard abyss = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.AbyssDweller));
        if (abyss != null)
        {
            if (AbyssDwellerSummonCheck())
            {
                if (Card != abyss) return false;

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
            }
        }
        // 41
        ClientCard no41 = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir));
        if (no41 != null)
        {
            bool flag = hasNode;
            flag &= Util.IsTurn1OrMain2();
            flag &= Bot.HasInExtra(CardId.TwinsOfTheEclipse) && Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz));
            flag &= GetNegateEffectCount() >= 2 || !DefaultCheckWhetherBotCanDraw();

            if (flag)
            {
                if (Card != no41) return false;

                if (materialExceptNode.Count() >= 2)
                {
                    AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                    return true;
                }
                if (materialList.Count() >= 2 && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
                {
                    AI.SelectMaterials(materialList.Take(2).ToList());
                    return true;
                }
            }
        }

        // photon blast dragon
        ClientCard photonDragon = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.StarliegePhotonBlastDragon));
        bool have2MaterialDuo = false;
        if (photonDragon != null)
        {
            int duoDriveOverlayCount = 0;
            foreach (ClientCard monster in Bot.MonsterZone)
            {
                if (monster == null || !monster.IsCode(CardId.RyzealDuodrive)) continue;
                duoDriveOverlayCount += monster.Overlays.Count();
            }

            if (Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn)) duoDriveOverlayCount++;
            have2MaterialDuo = duoDriveOverlayCount >= 2;
        }

        if (photonDragon != null && have2MaterialDuo && EnemyDeckHasType(SetcodeSkyStriker))
        {
            if (Card != photonDragon) return false;

            if (materialExceptNode.Count() >= 2)
            {
                AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                return true;
            }
        }

        // 60
        ClientCard no60 = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.Number60DugaresTheTimeless));
        if (no60 != null && DefaultCheckWhetherBotCanDraw())
        {
            bool flag = Bot.Deck.Count() > 2;

            if (flag)
            {
                if (Card != no60) return false;

                if (materialExceptNode.Count() >= 2)
                {
                    AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                    return true;
                }
                if (materialList.Count() >= 2 && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
                {
                    AI.SelectMaterials(materialList.Take(2).ToList());
                    return true;
                }
            }
        }

        if (photonDragon != null && have2MaterialDuo)
        {
            if (Card != photonDragon) return false;

            if (materialExceptNode.Count() >= 2)
            {
                AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                return true;
            }
        }

        // tornado dragon
        ClientCard deadnader = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.RyzealDeadnader));
        if (deadnader == null)
        {
            ClientCard tornadoDragon = Duel.MainPhase.SpecialSummonableCards.FirstOrDefault(c => c.IsCode(CardId.TornadoDragon));
            if (tornadoDragon != null && TornadoDragonSummonCheck() && Card == tornadoDragon)
            {
                if (materialExceptNode.Count() >= 2)
                {
                    AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                    return true;
                }
                if (materialList.Count() >= 2 && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
                {
                    AI.SelectMaterials(materialList.Take(2).ToList());
                    return true;
                }
            }
        }

        // deadnader
        if (deadnader != null && Card == deadnader)
        {
            if (materialExceptNode.Count() >= 2)
            {
                AI.SelectMaterials(materialExceptNode.Take(2).ToList());
                return true;
            }
            if (materialList.Count() >= 2 && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
            {
                AI.SelectMaterials(materialList.Take(2).ToList());
                return true;
            }
        }

        // TODO
        Logger.DebugWriteLine("Second: no monster to spsummon");

        return false;
    }
}
