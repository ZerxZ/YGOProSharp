namespace WindBot.Game.AI;

/// <summary>基于等级查找素材。候选由卡组提供，返回顺序也是执行器的默认优先级。</summary>
internal static class LevelMaterialSearch
{
    // 同调按等级稳定排序后深度优先枚举。同等级保持原顺序，调整与非调整分别计数。
    internal static List<List<ClientCard>> Synchro(IList<ClientCard> candidateMaterials, int synchroLevel,
        int tunerCount, int nonTunerCount, bool allowMoreTuners, bool allowMoreNonTuners,
        Func<ClientCard, bool> tunerFilter, Func<ClientCard, bool> nonTunerFilter)
    {
        List<List<ClientCard>> result = [];
        if (candidateMaterials == null || synchroLevel <= 0 || tunerCount < 0 || nonTunerCount < 0)
            return result;

        var eligibleMaterials = candidateMaterials
            .Where(card => card != null
                && card.Level > 0 && card.Level <= synchroLevel && !card.IsMonsterNotBeSynchroMaterial())
            .Distinct()
            .Where(card => card.HasType(CardType.Tuner)
                ? tunerFilter == null || tunerFilter(card)
                : nonTunerFilter == null || nonTunerFilter(card))
            .OrderBy(card => card.Level)
            .ToList();
        int availableTuners = eligibleMaterials.Count(card => card.HasType(CardType.Tuner));
        if (availableTuners < tunerCount || eligibleMaterials.Count - availableTuners < nonTunerCount)
            return result;

        // 仅记录所选下标。还原上一层时可以从下标同时找回等级和调整身份。
        List<int> chosen = [];
        int next = 0, remaining = synchroLevel, tuners = 0;
        while (true)
        {
            int nonTuners = chosen.Count - tuners;
            if (remaining == 0 && tuners >= tunerCount && nonTuners >= nonTunerCount)
                result.Add(chosen.Select(index => eligibleMaterials[index]).ToList());

            // 等级已升序排列。当前候选放不下时，后面的也无需再试。
            if (next < eligibleMaterials.Count && eligibleMaterials[next].Level <= remaining)
            {
                int index = next++;
                var card = eligibleMaterials[index];
                bool tuner = card.HasType(CardType.Tuner);
                if (tuner ? !allowMoreTuners && tuners == tunerCount
                          : !allowMoreNonTuners && nonTuners == nonTunerCount)
                    continue;

                chosen.Add(index);
                remaining -= card.Level;
                if (tuner) tuners++;
                continue;
            }

            if (chosen.Count == 0)
                break;
            int last = chosen[^1];
            chosen.RemoveAt(chosen.Count - 1);
            remaining += eligibleMaterials[last].Level;
            if (eligibleMaterials[last].HasType(CardType.Tuner)) tuners--;
            next = last + 1;
        }
        return result;
    }

    // 超量优先使用较少的素材，张数相同时按候选下标的字典序排列。
    internal static List<List<ClientCard>> Xyz(IList<ClientCard> candidateMaterials, int materialLevel,
        int materialCount, bool allowMoreMaterials, Func<ClientCard, bool> materialFilter)
    {
        List<List<ClientCard>> result = [];
        if (candidateMaterials == null || materialLevel <= 0 || materialCount <= 0)
            return result;

        var eligibleMaterials = candidateMaterials
            .Where(card => card != null
                && card.Level == materialLevel && !card.HasType(CardType.Token) && !card.IsMonsterNotBeXyzMaterial())
            .Distinct()
            .Where(card => materialFilter == null || materialFilter(card))
            .ToList();
        if (eligibleMaterials.Count < materialCount)
            return result;

        int maxCount = allowMoreMaterials ? eligibleMaterials.Count : materialCount;
        for (int count = materialCount; count <= maxCount; count++)
            result.AddRange(CardContainer.Choose(eligibleMaterials, count));
        return result;
    }
}
