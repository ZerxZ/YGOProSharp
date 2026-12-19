namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool GeniusLinkFunction()
    {
        if (turn.PendulumSummoned || turn.GeniusUsed || !CanSearchRegulus()) return false;
        if (HasMovableMonster(4) && HasMovableMonster(0)) return false;
        if (Bot.Hand.Count(IsPendulumCandidate) < 2 && !Bot.HasInMonstersZone(CardId.Soulpiercer)) return false;

        var materials = ExtraZoneMaterial(keepScarecrow: true);
        if (materials.Count == 0 && Bot.GetMonstersExtraZoneCount() != 0) return false;
        materials.AddRange(Bot.GetMonstersInMainZone().Where(card =>
            card.IsFaceup() && card.HasRace(CardRace.Machine) && !IsEndBoardMonster(card.Id)));
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool CanSearchRegulus() =>
        !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.Regulus)
        && !Bot.HasInMonstersZone(CardId.Regulus) && !Bot.HasInBanished(CardId.Regulus);

    private List<ClientCard> ExtraZoneMaterial(bool keepScarecrow)
    {
        for (int zone = 6; zone >= 5; --zone)
        {
            if (!HasMovableMonster(zone)) continue;
            var card = Bot.MonsterZone[zone];
            if (!keepScarecrow || card.Id != CardId.Scarecrow) return [card];
        }
        return [];
    }

    private bool ElfLinkFunction()
    {
        if (!Bot.HasInGraveyard(CardId.Motorbike)) return false;
        var candidates = Bot.GetMonstersInMainZone().Where(card =>
            card.IsFaceup() && !IsEndBoardMonster(card.Id)).ToList();
        int tunerCount = candidates.Count(IsComboTuner);
        int nonTunerCount = candidates.Count - tunerCount;
        if (nonTunerCount == 0) return false;

        // 优先消耗数量较多的一类，保留其余素材用于同调。
        bool preferTuner = tunerCount >= nonTunerCount;
        var materials = ExtraZoneMaterial(keepScarecrow: false);
        foreach (var card in candidates.Where(card => IsComboTuner(card) == preferTuner))
            if (materials.All(other => other.Id != card.Id)) materials.Add(card);

        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        turn.ElfSummoned = true;
        return true;
    }

    private bool IPLinkFunction()
    {
        if (LinkArrowsBlocked(6, 4) || LinkArrowsBlocked(5, 0)) return false;
        var materials = Bot.GetFaceupMonsters().Where(IsMasquerenaMaterial).ToList();
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool LinkArrowsBlocked(int extraZone, int sideZone) =>
        Bot.MonsterZone[extraZone] is { Controller: 0 } link && link.HasType(CardType.Link)
        && Bot.MonsterZone[2] is { } middle && IsEndBoardMonster(middle.Id)
        && Bot.MonsterZone[sideZone] is { } side && IsEndBoardMonster(side.Id);

    private bool IsMasquerenaMaterial(ClientCard card) =>
        card.Id != CardId.Scarecrow && (card.Id != CardId.Elf || !turn.ElfSummoned)
        && !IsEndBoardMonster(card.Id);
}
