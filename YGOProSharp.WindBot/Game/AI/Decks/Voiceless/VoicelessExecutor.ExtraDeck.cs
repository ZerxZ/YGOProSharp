namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    public bool NtssActivate() => SelectRemovalTarget();

    public bool ChaosAngelActivate() => SelectRemovalTarget();

    private bool SelectRemovalTarget()
    {
        var targets = GetNormalEnemyTargetList(true, true, CardType.Monster);
        if (targets.Count == 0)
            return false;
        AI.SelectCard(targets);
        currentDestroyCardList.Add(targets[0]);
        return true;
    }

    private bool ChaosAngelSummon() => SelectMaterialsForRemoval(CardId.Trias);

    private bool DynaSummon() => SelectMaterialsForRemoval(CardId.VVSkullGuard);

    private bool SelectMaterialsForRemoval(int partner)
    {
        if (GetProblematicEnemyMonster(canBeTarget: true, selfType: CardType.Monster) == null)
            return false;
        var materials = RankMaterialsByCode([partner, CardId.Lo], Bot.GetFaceupMonsters());
        if (materials.Count != 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool DynaEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.DynaMondo, 1))
        {
            if (Duel.Player != 1) return false;
            AI.SelectCard(CardId.VVSkullGuard, CardId.Sauravis);
            return true;
        }

        // 连接召唤成功时先选场上的威胁，再选墓地仪式怪兽。优先留下守护者供下回合苏生。
        if (!SelectRemovalTarget()) return false;
        AI.SelectNextCard(CardId.Sauravis, CardId.VVSkullGuard);
        return true;
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain && chain.IsActivateCode(CardId.DynaMondo)
            && options.Contains(1190) && options.Contains(1152))
            return options.IndexOf(1152); // 可以选择加入手牌或特殊召唤时优先苏生。
        return base.OnSelectOption(options);
    }
}
