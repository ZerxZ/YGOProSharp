namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool CymbalSkeletonEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card) || SheorcustDingirsuSummoned) return false;
        if (Duel.Player == 0 && Bot.HasInGraveyard(CardId.GalateaTheOrcustAutomaton)
            && !Bot.HasInMonstersZone(CardId.GalateaTheOrcustAutomaton) && Bot.HasInExtra(CardId.SheorcustDingirsu))
        {
            AI.SelectCard(CardId.GalateaTheOrcustAutomaton, CardId.SheorcustDingirsu);
        }
        else
        {
            if (!Bot.HasInGraveyard(CardId.SheorcustDingirsu)) return false;
            if (Duel.Player == 1 && Duel.Phase != DuelPhase.End && Util.GetProblematicEnemyCard() == null)
                return false;
            AI.SelectCard(CardId.SheorcustDingirsu, CardId.GalateaTheOrcustAutomaton);
            SheorcustDingirsuSummoned = true;
        }
        CymbalSkeletonUsed = true;
        return true;
    }

    private bool SheorcustDingirsuSummon()
    {
        SheorcustDingirsuSummoned = true;
        return true;
    }

    private bool SheorcustDingirsuEffect()
    {
        if (ActivateDescription == 96)
        {
            if (Duel.Phase is DuelPhase.Main1 or DuelPhase.Main2 && Duel.CurrentChain.Count == 0) return false;
            AI.SelectCard(CardId.OrcustCymbalSkeleton);
            return true;
        }

        // 锈蚀月刃斧已经预定破坏的卡不再送墓。没有急需处理的威胁时先补充骷髅素材。
        if (TrySendWithDingirsu(GetFogBladeTarget()) || TrySendWithDingirsu(Util.GetProblematicEnemyMonster())
            || TrySendWithDingirsu(Util.GetProblematicEnemySpell())) return true;

        bool attachSkeleton = Bot.HasInBanished(CardId.OrcustCymbalSkeleton);
        if (!attachSkeleton)
        {
            var other = Enemy.GetMonsters().Concat(Enemy.GetSpells()).FirstOrDefault(c => c != RustyBardicheTarget);
            if (TrySendWithDingirsu(other)) return true;
        }

        // 只有吸收素材可选时，它位于选项列表的首位。
        AI.SelectOption(Enemy.GetFieldCount() == 0 ? 0 : 1);
        if (attachSkeleton) AI.SelectCard(CardId.OrcustCymbalSkeleton);
        return true;
    }

    private bool TrySendWithDingirsu(ClientCard target)
    {
        if (target == null || target == RustyBardicheTarget) return false;
        AI.SelectOption(0);
        AI.SelectCard(target);
        return true;
    }
}
