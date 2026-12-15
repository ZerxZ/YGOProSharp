namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool MasurawoFunction()
    {
        if (ActivateDescription != 96) return true;
        var costs = Bot.GetSpells().Where(card => card.HasSetcode(SamuraiSetcode)).ToList();
        if (costs.Count == 0)
            costs = Bot.GetMonsters().Where(card => card.HasSetcode(SamuraiSetcode) && !IsEndBoardMonster(card.Id)).ToList();
        if (costs.Count != 0) AI.SelectCard(costs);
        return true;
    }

    private bool MasurawoSynchronFunction()
    {
        if (!SelectSynchroMaterials(12, !HasLevelEightMaterial())) return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool HasLevelEightMaterial() =>
        Bot.HasInMonstersZone(CardId.ASStardustDragon) || Bot.HasInMonstersZone(CardId.Benkei);

    private bool SelectSynchroMaterials(int level, bool allowMoreNonTuners)
    {
        var materials = Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), level, 1, 1,
            allowMoreNonTuners: allowMoreNonTuners, nonTunerFilter: card => !IsEndBoardMonster(card.Id));
        if (materials.Count == 0) return false;
        AI.SelectMaterials(materials[0]);
        return true;
    }

    private bool FleurSynchronFunction() =>
        SelectSynchroMaterials(10, !Bot.HasInMonstersZone(CardId.Motorbike) || !HasLevelEightMaterial());

    private bool DeSynchronFunction()
    {
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool SavageDragonSynchronFunction() =>
        Bot.HasInGraveyard(new[] { CardId.Scarecrow, CardId.IP, CardId.Genius, CardId.Unicorn, CardId.Elf });

    private bool ASStardustDragonSynchronFunction()
    {
        if (Bot.HasInGraveyard(CardId.Motorbike) || Bot.HasInGraveyard(CardId.PsyFramegearGamma))
            return Bot.HasInExtra(CardId.Fleur) || Bot.HasInExtra(CardId.Masurawo);
        return SelectLevelTwoTuner();
    }

    private bool SelectLevelTwoTuner()
    {
        if (Bot.HasInMonstersZone(CardId.Motorbike))
            AI.SelectMaterials(CardId.Motorbike);
        else if (Bot.HasInMonstersZone(CardId.PsyFramegearGamma))
            AI.SelectMaterials(CardId.PsyFramegearGamma);
        else
            return false;
        return true;
    }

    private bool PSYFramelordOmegaSynchronFunction()
    {
        if (!turn.OmegaUsed && !turn.ScalesUsed) return false;
        SelectLevelTwoTuner();
        return true;
    }

    private bool SavageDragonFunction()
    {
        if (Duel.LastChainPlayer == 1)
            return true;
        AI.SelectCard(new[]
            {
                CardId.Unicorn,
                CardId.Genius,
                CardId.Elf,
                CardId.IP,
                CardId.Scarecrow
            });
        return true;
    }

    private bool ASStardustDragonFunction()
    {
        if (ActivateDescription == Util.GetStringId(CardId.ASStardustDragon, 1)) return Duel.LastChainPlayer == 1;
        if (ActivateDescription != -1 && ActivateDescription != Util.GetStringId(CardId.ASStardustDragon, 0))
            return false;
        if (Bot.HasInGraveyard(CardId.Motorbike))
        {
            AI.SelectCard(CardId.Motorbike);
            if (!Bot.HasInExtra(CardId.Fleur) && Bot.HasInExtra(CardId.Masurawo))
                turn.RaiseMotorbikeLevel = true;
        }
        else if (Bot.HasInGraveyard(CardId.PsyFramegearGamma))
            AI.SelectCard(CardId.PsyFramegearGamma);
        return true;
    }
}
