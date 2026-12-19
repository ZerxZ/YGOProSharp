namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool LllusionMagicset()
    {
        if (Bot.GetMonsterCount() >= 1 &&
            !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon)) &&
            !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.ClearWingFastDragon)) &&
            !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika)))
            return true;
        return false;
    }

    private bool LllusionMagiceff()
    {
        if (lockbird_used || Duel.LastChainPlayer == 0) return false;
        if (!soul_used && HasFaceUpSoul() && Bot.HasInMonstersZone(CardId.MagiciansRod))
            AI.SelectCard(CardId.MagiciansRod);
        else if (!(Duel.Player == 0 ? SelectTargetedTribute() : SelectIllusionTribute()))
            return false;
        AI.SelectNextCard(CardId.DarkMagician, CardId.DarkMagician);
        return true;
    }

    private bool SelectTargetedTribute()
    {
        if (Enemy.Graveyard.Count(c => c.IsCode(CardId.Ghost)) != ghost_done && Duel.CurrentChain.Count >= 2
            && Util.GetLastChainCard().IsCode(0))
        {
            AI.SelectCard(CardId.MagiciansRod);
            return true;
        }

        var target = Bot.GetMonsters().FirstOrDefault(c => Util.IsChainTarget(c));
        if (target == null) return false;
        if (target.IsCode(CardId.WindwitchGlassBell, CardId.WindwitchIceBell)
            && Bot.HasInMonstersZone(CardId.WindwitchIceBell) && Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            return false;
        AI.SelectCard(target);
        return true;
    }

    private bool SelectIllusionTribute()
    {
        if (Bot.HasInMonstersZone(CardId.MagiciansRod) || Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy))
        {
            AI.SelectCard(CardId.MagiciansRod, CardId.SpellbookMagicianOfProphecy);
            return true;
        }
        if (Duel.Player != 1) return false;
        foreach (var id in new[] { CardId.WindwitchGlassBell, CardId.WindwitchIceBell, CardId.WindwitchSnowBell })
        {
            if (!Bot.HasInMonstersZone(id)) continue;
            AI.SelectCard(id);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician)
            && (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation)))
        {
            AI.SelectCard(CardId.ApprenticeLllusionMagician);
            return true;
        }
        if ((Bot.GetCardCountInDeck(CardId.DarkMagician) >= 2 || Bot.HasInGraveyard(CardId.DarkMagician))
            && Bot.HasInSpellZone(CardId.MagicianNavigation) && !Bot.HasInHand(CardId.DarkMagician)
            && (Bot.HasInMonstersZone(CardId.DarkMagician) || Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician)))
        {
            AI.SelectCard(CardId.DarkMagician, CardId.ApprenticeLllusionMagician);
            return true;
        }
        return false;
    }
}
