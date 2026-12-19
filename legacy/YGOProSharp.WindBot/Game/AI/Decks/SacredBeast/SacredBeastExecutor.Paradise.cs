namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool FallenParadise_Field_SummonByCost3()
    {
        if (paradise <= 0) return false;
        if (Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        int summonDesc = Util.GetStringId(CardId.FallenParadiseOfTheSacredBeasts, 0);
        if (ActivateDescription != summonDesc) return false;

        if (!HasFreeMonsterZone()) return false;

        int costCode = PickFallenParadiseCostCode();
        if (costCode == 0) return false;

        int target = PickFallenParadiseSummonTarget();
        if (target == 0) return false;

        fallenParadiseTarget = target;
        fallenParadiseCostCode = costCode;

        paradise--;
        return true;
    }

    private int PickFallenParadiseSummonTarget()
    {
        if (!Bot.HasInMonstersZone(CardId.TheOrchestratorOfTheSacredBeasts))
            return CardId.TheOrchestratorOfTheSacredBeasts;

        if (!Bot.HasInMonstersZone(CardId.RavielSacredBeastOfEndlessEternity))
            return CardId.RavielSacredBeastOfEndlessEternity;

        if (!Bot.HasInMonstersZone(CardId.HamonSacredBeastOfSinfulCatastrophe))
            return CardId.HamonSacredBeastOfSinfulCatastrophe;

        return SacredBeastMonsterSearchPriority().FirstOrDefault();
    }

    private List<ClientCard> PickCardsByIdPriority(IList<ClientCard> cards, IEnumerable<int> ids, int count)
    {
        List<ClientCard> result = new List<ClientCard>();

        foreach (int id in ids)
        {
            foreach (ClientCard card in cards.Where(c => c != null && c.IsCode(id)))
            {
                if (result.Contains(card)) continue;

                result.Add(card);
                if (result.Count >= count)
                    return result;
            }
        }

        return result;
    }

    private int PickFallenParadiseCostCode()
    {
        if (Bot.GetSpells().Count(c =>
            c != null
            && c.IsFaceup()
            && c.IsCode(CardId.SkyfireOfTheSacredBeast)) >= 3)
        {
            return CardId.SkyfireOfTheSacredBeast;
        }
        if (Bot.GetMonsters().Count(c =>
            c != null
            && c.IsFaceup()
            && c.IsCode(CardId.MartyrOfTheSacredBeasts)
            && !DefaultCheckWhetherCardIsNegated(c)
            && !c.IsDisabled()) >= 3)
        {
            return CardId.MartyrOfTheSacredBeasts;
        }
        if (Bot.GetSpells().Count(c =>
            c != null
            && c.IsFaceup()
            && c.IsCode(CardId.DivineAbyssOfTheSacredBeast)
            && !DefaultCheckWhetherCardIsNegated(c)
            && !c.IsDisabled()) >= 3)
        {
            return CardId.DivineAbyssOfTheSacredBeast;
        }

        return 0;
    }
}
