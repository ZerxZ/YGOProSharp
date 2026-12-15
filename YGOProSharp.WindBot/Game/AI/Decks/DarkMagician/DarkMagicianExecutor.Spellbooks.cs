namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool SpellbookMagicianOfProphecyeff()
    {
        Logger.DebugWriteLine("*********Secret_used= " + Secret_used);
        if (Secret_used)
            AI.SelectCard(CardId.SpellbookOfKnowledge);
        else
            AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
        return true;
    }

    private bool TheEyeOfTimaeuseff()
    {
        //AI.SelectPlace(Zones.z2, 2);
        return true;
    }

    private bool UpstartGoblineff()
    {
        //AI.SelectPlace(Zones.z2, 2);
        return true;
    }

    private bool SpellbookOfSecreteff()
    {
        if (lockbird_used) return false;
        //AI.SelectPlace(Zones.z2, 2);
        Secret_used = true;
        if (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy))
            AI.SelectCard(CardId.SpellbookOfKnowledge);
        else
            AI.SelectCard(CardId.SpellbookMagicianOfProphecy);
        return true;
    }

    private bool SpellbookOfKnowledgeeff()
    {
        int count = 0;
        foreach (ClientCard check in Bot.GetMonsters())
        {
            if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                count++;
        }
        Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
        if (lockbird_used) return false;
        if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
            return false;
        //AI.SelectPlace(Zones.z2, 2);
        if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
            Bot.HasInMonstersZone(CardId.MagiciansRod) ||
            Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
            Bot.HasInMonstersZone(CardId.WindwitchIceBell))
        {
            AI.SelectCard(CardId.SpellbookMagicianOfProphecy, CardId.MagiciansRod, CardId.WindwitchGlassBell);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
        {
            AI.SelectCard(CardId.ApprenticeLllusionMagician);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
        {
            AI.SelectCard(CardId.DarkMagician);
            return true;
        }
        return false;
    }

    private bool WonderWandeff()
    {
        if (lockbird_used) return false;
        int count = 0;
        foreach (ClientCard check in Bot.GetMonsters())
        {
            if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                count++;
        }
        Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
        if (Card.Location == CardLocation.Hand)
        {
            if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
                return false;
            //AI.SelectPlace(Zones.z2, 2);
            if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
            Bot.HasInMonstersZone(CardId.MagiciansRod) ||
            Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
            Bot.HasInMonstersZone(CardId.WindwitchIceBell))
            {
                AI.SelectCard(
                    CardId.SpellbookMagicianOfProphecy,
                    CardId.MagiciansRod,
                    CardId.WindwitchGlassBell,
                    CardId.WindwitchIceBell
                    );
                return UniqueFaceupSpell();
            }

            if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.DarkMagician);
                return UniqueFaceupSpell();
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.ApprenticeLllusionMagician);
                return UniqueFaceupSpell();
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetHandCount() <= 3 && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.ApprenticeLllusionMagician);
                return UniqueFaceupSpell();
            }
        }
        else
        {
            if (Duel.Turn != 1)
            {
                if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                Util.GetBestEnemyMonster(true, true) == null)
                    return false;
                if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                    Util.GetBestEnemyMonster().IsFacedown())
                    return true;
                if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                    Util.GetBestBotMonster(true) != null &&
                    Util.GetBestBotMonster(true).Attack > Util.GetBestEnemyMonster(true).Attack)
                    return false;
            }
            return true;
        }
        return false;
    }
}
