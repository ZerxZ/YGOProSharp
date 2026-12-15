namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool HasSPLittleKnightTargetNow()
    {
        if (GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count > 0)
            return true;

        if (GetProblematicEnemyMonster(0, true, false, CardType.Monster) != null)
            return true;

        return Enemy.GetMonsterCount() > 0
            || Enemy.GetSpellCount() > 0
            || Enemy.Graveyard.Count > 0;
    }

    private bool ShouldForceSPLittleKnightForZone()
    {
        if (Duel.Turn != 1) return false;
        if (Duel.Player != 0) return false;
        if (!Martyrx3) return false;

        if (Bot.GetMonstersInMainZone().Count(c => c != null) < 5)
            return false;

        int martyrCount = Bot.GetMonstersInMainZone().Count(c =>
            c != null
            && c.IsFaceup()
            && c.IsCode(CardId.MartyrOfTheSacredBeasts));

        bool hasOrchestrator = Bot.GetMonstersInMainZone().Any(c =>
            c != null
            && c.IsFaceup()
            && c.IsCode(CardId.TheOrchestratorOfTheSacredBeasts));

        int level10Count = Bot.GetMonstersInMainZone().Count(c =>
            c != null
            && c.IsFaceup()
            && c.Level == 10
            && c.HasSetcode(SetcodeSacredBeast));

        return martyrCount >= 3
            && hasOrchestrator
            && level10Count >= 1;
    }

    private bool ShouldWaitRavielBoardWipe()
    {
        if (Duel.Player != 1) return false;
        if (Enemy.GetMonsterCount() <= 0) return false;

        ClientCard raviel = Bot.GetMonsters()
            .FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.RavielSacredBeastOfEndlessEternity));

        if (raviel == null) return false;
        if (DefaultCheckWhetherCardIsNegated(raviel) || raviel.IsDisabled()) return false;

        return CountFaceupMartyrOnField() >= 2;
    }

    private bool LinkuribohActivate()
    {
        Logger.DebugWriteLine(
$"LinkuribohActivate loc={Card.Location} player={Duel.Player} phase={Duel.Phase} desc={ActivateDescription}"
);
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player != 1) return false;

            Logger.DebugWriteLine("Linkuriboh field effect: use on enemy attack.");
            return true;
        }

        if (Card.Location == CardLocation.Grave)
        {
            if (Duel.Player != 0) return false;
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            if (!ShouldUseLinkuribohGYFallback()) return false;

            ClientCard martyr = Bot.GetMonsters()
                .FirstOrDefault(c => c != null
                    && c.IsFaceup()
                    && c.Level == 1
                    && c.IsCode(CardId.MartyrOfTheSacredBeasts));

            if (martyr == null) return false;

            AI.SelectCard(martyr);
            return true;
        }

        return false;
    }

    private bool ShouldUseLinkuribohGYFallback()
    {
        ClientCard martyr = Bot.GetMonsters()
            .FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.MartyrOfTheSacredBeasts));

        if (martyr == null) return false;

        if (DefaultCheckWhetherCardIsNegated(martyr) || martyr.IsDisabled())
            return true;

        if (HasSPLittleKnightTargetNow()
            && Bot.HasInExtra(CardId.SPLittleKnight)
            && PickSPLittleKnightMaterials().Count < 2)
        {
            return true;
        }

        return false;
    }
}
