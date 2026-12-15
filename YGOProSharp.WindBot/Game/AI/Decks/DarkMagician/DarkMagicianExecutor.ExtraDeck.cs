namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool OddEyesAbsoluteDragonsp()
    {
        if (plan_C)
        {
            return true;
        }
        return false;
    }

    private bool OddEyesAbsoluteDragoneff()
    {
        Logger.DebugWriteLine("OddEyesAbsoluteDragonef 1");
        if (Card.Location == CardLocation.MonsterZone/*ActivateDescription == Util.GetStringId(CardId.OddEyesAbsoluteDragon, 0)*/)
        {
            Logger.DebugWriteLine("OddEyesAbsoluteDragonef 2");
            return Duel.Player == 1;
        }
        else if (Card.Location == CardLocation.Grave/*ActivateDescription == Util.GetStringId(CardId.OddEyesAbsoluteDragon, 0)*/)
        {
            Logger.DebugWriteLine("OddEyesAbsoluteDragonef 3");
            AI.SelectCard(CardId.OddEyesWingDragon);
            return true;
        }
        return false;
    }

    private bool BigEyesp()
    {
        if (plan_C) return false;
        if (Util.IsOneEnemyBetterThanValue(2500, false) &&
            !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
        {
            //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }
        return false;
    }

    private bool BigEyeeff()
    {
        ClientCard target = Util.GetBestEnemyMonster(false, true);
        if (target != null && target.Attack >= 2500)
        {
            AI.SelectCard(CardId.DarkMagician);
            AI.SelectNextCard(target);
            return true;
        }
        return false;
    }

    private bool Dracossacksp()
    {
        if (plan_C) return false;
        if (Util.IsOneEnemyBetterThanValue(2500, false) &&
            !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
        {
            //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
            AI.SelectPosition(CardPosition.FaceUpAttack);
            return true;
        }
        return false;
    }

    private bool Dracossackeff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Dracossack, 0))
        {
            AI.SelectCard(CardId.DarkMagician);
            return true;
        }
        ClientCard target = Util.GetBestEnemyCard(false, true);
        if (target != null)
        {
            AI.SelectCard(CardId.Dracossack + 1);
            AI.SelectNextCard(target);
            return true;
        }
        return false;
    }

    private bool ApprenticeWitchlingsp()
    {
        int rod_count = 0;
        foreach (ClientCard rod in Bot.GetMonsters())
        {
            if (rod.IsCode(CardId.MagiciansRod))
                rod_count++;
        }
        if (rod_count >= 2)
        {
            AI.SelectCard(CardId.MagiciansRod, CardId.MagiciansRod);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
            Bot.HasInMonstersZone(CardId.MagiciansRod) &&
            (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.GetMonsterCount() >= 4)
            && Duel.Phase == DuelPhase.Main2)
        {
            if (rod_count >= 2)
                AI.SelectCard(CardId.MagiciansRod, CardId.MagiciansRod);
            else
                AI.SelectCard(CardId.MagiciansRod, CardId.DarkMagician);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.MagiciansRod) &&
            Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) &&
            (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation))
            && Duel.Phase == DuelPhase.Main2)
        {
            if (rod_count >= 2)
                AI.SelectCard(CardId.MagiciansRod, CardId.MagiciansRod);
            else
                AI.SelectCard(CardId.MagiciansRod, CardId.DarkMagician);
            return true;
        }
        return false;
    }

    private bool ApprenticeWitchlingeff()
    {
        AI.SelectCard(CardId.MagiciansRod, CardId.DarkMagician, CardId.ApprenticeLllusionMagician);
        return true;
    }

    private bool VentriloauistsClaraAndLucikasp()
    {
        if (Bot.HasInSpellZone(CardId.LllusionMagic)) return false;
        if (Bot.HasInMonstersZone(CardId.MagiciansRod) && !Bot.HasInGraveyard(CardId.MagiciansRod) &&
            (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation)))
        {
            AI.SelectCard(CardId.MagiciansRod);
            return true;
        }
        return false;
    }
}
