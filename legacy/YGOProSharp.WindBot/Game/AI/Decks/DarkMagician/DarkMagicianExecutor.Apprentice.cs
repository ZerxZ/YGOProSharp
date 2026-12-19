namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool ApprenticeLllusionMagiciansp()
    {
        //AI.SelectPlace(Zones.z2, 1);
        if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
        {
            if (Bot.HasInDeck(CardId.DarkMagician))
            {
                AI.SelectCard(CardId.DarkMagician);
                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }
            return false;
        }
        if ((Bot.HasInHand(CardId.SpellbookOfSecrets) ||
              Bot.HasInHand(CardId.DarkMagicAttack)))
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectCard(CardId.SpellbookOfSecrets, CardId.DarkMagicAttack);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician))
            return false;
        int count = 0;
        foreach (ClientCard check in Bot.Hand)
        {
            if (check.IsCode(CardId.WonderWand))
                count++;
        }
        if (count >= 2)
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectCard(CardId.WonderWand);
            return true;
        }
        if (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
            Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation) &&
            !Bot.HasInHand(CardId.DarkMagician) && Bot.GetHandCount() > 2 &&
            Bot.GetMonsterCount() == 0)
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectCard(CardId.MagicianOfLllusion, CardId.ApprenticeLllusionMagician, CardId.TheEyeOfTimaeus, CardId.DarkMagicInheritance, CardId.WonderWand);
            return true;
        }
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician))
        {
            if (Bot.HasInHandOrInSpellZone(CardId.LllusionMagic) && Bot.GetMonsterCount() >= 1)
                return false;
            AI.SelectPosition(CardPosition.FaceUpAttack);
            int Navigation_count = 0;
            foreach (ClientCard Navigation in Bot.Hand)
            {
                if (Navigation.IsCode(CardId.MagicianNavigation))
                    Navigation_count++;
            }
            if (Navigation_count >= 2)
            {
                AI.SelectCard(CardId.MagicianNavigation);
                return true;
            }
            AI.SelectCard(CardId.MagicianOfLllusion, CardId.ApprenticeLllusionMagician, CardId.TheEyeOfTimaeus, CardId.DarkMagicInheritance, CardId.WonderWand);
            return true;
        }
        return false;
    }

    private bool ApprenticeLllusionMagicianeff()
    {
        if (Util.ChainContainsCard(CardId.ApprenticeLllusionMagician)) return false;
        if (Duel.Phase == DuelPhase.Battle ||
            Duel.Phase == DuelPhase.BattleStart ||
            Duel.Phase == DuelPhase.BattleStep ||
            Duel.Phase == DuelPhase.Damage ||
            Duel.Phase == DuelPhase.DamageCal
           )
        {
            if (ActivateDescription == -1)
            {
                Logger.DebugWriteLine("ApprenticeLllusionMagicianadd");
                return true;
            }
            if (Card.IsDisabled()) return false;
            if ((Bot.BattlingMonster == null)) return false;
            if ((Enemy.BattlingMonster == null)) return false;
            if (Bot.BattlingMonster.Attack < Enemy.BattlingMonster.Attack)
                return true;
            else
                return false;
        }
        else
            return true;
    }
}
