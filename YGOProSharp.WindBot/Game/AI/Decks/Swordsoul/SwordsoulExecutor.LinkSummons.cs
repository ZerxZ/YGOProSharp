namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool ShamanOfTheTenyiSpSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra))
        {
            Logger.DebugWriteLine("[Shaman] advantage & maxxc, skip");
            return false;
        }
        // check extra summon
        List<ClientCard> extraZoneMonsters = Bot.GetMonstersInExtraZone();
        if (extraZoneMonsters.Count() > 0 && extraZoneMonsters.Any(card => card.IsFacedown() || !card.HasType(CardType.Link) || !card.HasRace(CardRace.Wyrm)))
        {
            Logger.DebugWriteLine("[Shaman] extra zone occupied, skip");
            return false;
        }
        // check spsummon target
        bool hasSpSummonTaret = !activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0
            && Bot.HasInHandOrInGraveyard(CardId.SwordsoulOfTaia);
        hasSpSummonTaret |= !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0
            && Bot.HasInGraveyard(CardId.SwordsoulOfMoYe) && SwordsoulOfMoYeEffectCheck();
        hasSpSummonTaret |= Bot.GetGraveyardMonsters().Any(card => card.HasType(CardType.Synchro) && card.IsCanRevive() && card.HasRace(CardRace.Wyrm));
        if (!hasSpSummonTaret)
        {
            Logger.DebugWriteLine("[Shaman] no target, skip");
            return false;
        }

        // select material
        List<ClientCard> materialList = new List<ClientCard>(extraZoneMonsters);
        List<ClientCard> mainMonsterZoneMonsters = Bot.GetMonstersInMainZone().Where(card =>
            card.IsFaceup() && !card.HasType(CardType.Synchro) && card.HasRace(CardRace.Wyrm)).ToList();
        mainMonsterZoneMonsters.Sort(CardContainer.CompareCardAttack);
        materialList.AddRange(mainMonsterZoneMonsters);
        if (materialList.Count() >= 2)
        {
            AI.SelectMaterials(materialList.GetRange(0, 2));
            return true;
        }

        return false;
    }

    public bool MonkOfTheTenyiSpSummon()
    {
        List<ClientCard> materialList = Bot.GetMonsters().Where(card =>
            card.IsFaceup() && !card.HasType(CardType.Synchro | CardType.Link) && card.HasSetcode(SetcodeTenyi)).ToList();
        if (materialList.Count() > 0)
        {
            materialList.Sort(CardContainer.CompareCardAttack);
            AI.SelectMaterials(materialList);
            return true;
        }
        return false;
    }
}
