namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    public bool CheckCanDirectAttack()
    {
        return Enemy.GetMonsterCount() == 0 && !littleKnightBanishedThisTurn && Duel.Turn > 1 && Duel.Player == 0 && Duel.Phase < DuelPhase.Main2;
    }

    public bool SPLittleKnightSpSummon()
    {
        bool useRemoval = !CheckCanDirectAttack();
        if (useRemoval && (NegatedCheck() || GetProblematicEnemyCardList(true, selfType: CardType.Monster).Count == 0))
            return false;
        var materials = SPLittleKnightSelectMaterial(needToUseEffect: useRemoval);
        if (materials.Count < 2 || !useRemoval && GetMaterialAttack(materials) >= 1600)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    public int GetMaterialAttack(List<ClientCard> materials)
    {
        if (Util.IsTurn1OrMain2()) return 0;
        int result = 0;
        foreach (ClientCard material in materials)
        {
            if (material.IsAttack() || !summonThisTurn.Contains(material)) result += material.Attack;
        }
        return result;
    }

    public List<ClientCard> GetCanBeUsedForLinkMaterial(bool useAdvancedMonster = false, Func<ClientCard, bool> exceptRule = null)
    {
        return Bot.GetMonsters()
            .Where(c => !c.IsFacedown() && exceptRule?.Invoke(c) != true)
            .Where(c => useAdvancedMonster || !c.IsCode(CardId.ChaosAngel) || c.IsDefense() && summonThisTurn.Contains(c))
            .OrderBy(c => c.Attack)
            .ToList();
    }

    public List<ClientCard> SPLittleKnightSelectMaterial(bool needToUseEffect = false)
    {
        List<ClientCard> candidates = GetCanBeUsedForLinkMaterial(true)
            .Where(card => card.HasType(CardType.Effect)
                && (!card.HasType(CardType.Link) || card.LinkCount <= 2)).ToList();
        return Util.GetLinkMaterials(candidates, 2, 2, 2).FirstOrDefault(materials =>
            (!needToUseEffect || materials.Any(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)))
            && Util.GetBotAvailZonesFromExtraDeck(materials) > 0) ?? new List<ClientCard>();
    }

    public bool SPLittleKnightActivate()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 0))
            return BanishWithLittleKnight();
        return ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 1) && EscapeWithLittleKnight();
    }

    private bool BanishWithLittleKnight()
    {
        var targets = GetProblematicEnemyCardList(true, selfType: CardType.Monster)
            .Union(GetDangerousCardinEnemyGrave())
            .Union(GetNormalEnemyTargetList(true, true, CardType.Monster))
            .Union(Enemy.Graveyard.Where(c => c.IsMonster()).OrderByDescending(c => c.Attack))
            .Union(Enemy.Graveyard.Where(c => !c.IsMonster())).ToList();
        if (targets.Count == 0)
            return false;
        AI.SelectCard(targets);
        littleKnightBanishedThisTurn = true;
        return true;
    }

    private bool EscapeWithLittleKnight()
    {
        var allies = Bot.GetMonsters().Where(c => c.IsFaceup() && !escapeTargetList.Contains(c)).ToList();
        var protectedMonster = allies.FirstOrDefault(Duel.ChainTargets.Contains);
        if (protectedMonster == null && Duel.Player == 1)
        {
            var weakest = allies.Where(c => c.IsAttack()).MinBy(c => c.Attack);
            if (weakest != null && Util.IsOneEnemyBetterThanValue(weakest.Attack, true))
                protectedMonster = weakest;
        }
        if (protectedMonster == null)
            return false;

        var other = Enemy.GetMonsterCount() == 0
            ? allies.Where(c => c != protectedMonster).MinBy(c => c.Attack)
            : GetBestEnemyMonster(true, true, true, CardType.Monster);
        if (other == null)
            return false;
        AI.SelectCard(protectedMonster);
        AI.SelectNextCard(other);
        escapeTargetList.Add(protectedMonster);
        if (other.Controller == 0)
            escapeTargetList.Add(other);
        else
            currentDestroyCardList.Add(other);
        return true;
    }
}
