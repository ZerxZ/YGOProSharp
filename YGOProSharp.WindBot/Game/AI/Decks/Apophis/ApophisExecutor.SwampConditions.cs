namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private bool CanDisruptChain()
    {
        int canNegateCount = Bot.GetSpells().Count(c => c != Card &&
            (c.IsCode(CardId.ApophisTheSwampDeity)
                || (c.IsCode(CardId.ApophisTheSerpent) &&
                    (c.IsFaceup() || !activatedCardIdList.Contains(CardId.ApophisTheSerpent)))));
        canNegateCount += Bot.GetMonsters().Count(c => c.IsCode(new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity }) && c.IsFaceup());

        // for negate
        if (Duel.CurrentChain.Count > 0 && canNegateCount > 0)
        {
            // exists cards to negate?
            foreach (ClientCard chain in Duel.CurrentChain)
            {
                if (chain.IsFaceup() && chain.IsOnField() && chain.Controller == 1 && !currentNegateCardList.Contains(chain))
                {
                    Logger.DebugWriteLine("[ApophisTheSwampDeity] Negate card on chain: " + chain.Name);
                    return true;
                }
            }
        }
        return false;
    }

    private bool EnablesExtraDeckSummon()
    {
        // for summon divine serpent
        if (DivineSerpentApophisSpSummonCheck())
        {
            int newApophisCount = Duel.MainPhase.ActivableCards.Count(c => c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity));
            int currentApophisCount = Bot.GetMonsters().Count(c => c.IsFaceup() &&
                (c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity) || (c.IsCode(CardId.DivineSerpentApophis) && activatedDivineSerpent1stList.Contains(c))));
            bool checkResult = currentApophisCount < 2 && currentApophisCount + newApophisCount >= 2;
            if (checkResult) return true;
        }

        // for little knight
        if (Bot.ExtraDeck.Any(c => c.IsCode(CardId.SPLittleKnight)) && !SPLittleKnightSummonCheck() && SPLittleKnightSummonCheck(true)
        && Duel.Player == 0 && Bot.ExtraDeck.Any(c => c.IsCode(CardId.LinkSpider)))
        {
            bool checkResult = Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Effect)) == 1;
            if (checkResult) return true;
        }
        return false;
    }

    private bool EnablesMonsterEffect()
    {
        // for triggering divine serpent apophis
        if (CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth) && !CheckWhetherNegated(true, true, CardType.Monster)
            && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsCode(CardId.DivineSerpentApophis) && !activatedDivineSerpent2ndList.Contains(c)))
        {
            bool checkResult = GetProblematicEnemyCardList(true, false, CardType.Monster).Count() > 0
                && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
                && !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.ApophisTheSerpent));
            if ((CurrentTiming & hintTimingMainEnd) != 0 && Duel.Player == 1)
            {
                checkResult |= GetNormalEnemyTargetList(true, true, CardType.Monster).Count() > 0
                    && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
                    && !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.ApophisTheSerpent));
            }
            if (checkResult) return true;
        }

        // for triggering silhouette hat rabbit
        if (CheckWhetherCanActivateMonsterEffect(CardAttribute.Light) && !CheckWhetherNegated(true, true, CardType.Monster, true)
            && !activatedCardIdList.Contains(CardId.SilhouhatteRabbit + 1)
            && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsCode(CardId.SilhouhatteRabbit)))
        {
            bool checkResult = GetProblematicEnemyCardList(true, false, CardType.Monster).Count(c => c.HasType(CardType.Spell | CardType.Trap)) > 0
                && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
                && !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.ApophisTheSerpent));
            if ((CurrentTiming & hintTimingMainEnd) != 0 && Duel.Player == 1)
            {
                checkResult |= GetNormalEnemySpellTargetList(true, true, CardType.Monster).Count() > 0
                    && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
                    && !Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.ApophisTheSerpent));
            }
            if (checkResult) return true;
        }
        return false;
    }

    private bool EnablesDrillbeam()
    {
        // for triggering primite drillbeam
        if (Bot.HasInHandOrInSpellZone(CardId.PrimiteDrillbeam) && !activatedCardIdList.Contains(CardId.PrimiteDrillbeam))
        {
            // whether have other cards to trigger primite beam
            bool canTriggerPrimiteBeam = Bot.Hand.Any(c => c.IsCode(CardId.PrimiteDragonEtherBeryl, CardId.PrimiteLordlyLode, CardId.LabradoriteDragon));
            canTriggerPrimiteBeam |= Bot.HasInMonstersZone(new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity, CardId.LabradoriteDragon }, faceUp: true);
            canTriggerPrimiteBeam |= Bot.GetSpells().Any(c => c != Card && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity) && (c.IsFacedown() || Duel.CurrentChain.Contains(c)));

            return !canTriggerPrimiteBeam;
        }
        return false;
    }

    private bool NeedsBattleBody(int activatePriority)
    {
        if (Duel.Phase != DuelPhase.Main1) return false;
        bool directAttack = activatePriority >= 2 && Duel.Turn > 1 && Duel.Player == 0
            && Enemy.GetMonsterCount() == 0 && Duel.CurrentChain.Count == 0;
        bool lethalThreat = (CurrentTiming & hintTimingMainEnd) != 0 && Bot.GetMonsterCount() == 0
            && Enemy.GetMonsters().Sum(c => c.Attack) >= Bot.LifePoints;
        return directAttack || lethalThreat;
    }
}
