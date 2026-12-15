namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    public int GetSpecialSummonDrawCount(CardLocation loc) =>
        CountDrawsOnSpecialSummon(loc);

    public bool Level4MonsterSummon()
    {
        if (!Card.IsCode(CardId.PMBeryl, CardId.Highness))
        {
            return false;
        }

        bool canSummonDragon = Bot.HasInHand(CardId.PMBeryl);
        if (!activatedCardIdList.Contains(CardId.PMLL) && DefaultCheckWhetherBotCanSearch())
        {
            canSummonDragon |= Bot.HasInHand(CardId.PMLL) && Bot.GetSpellCountWithoutField() < 5;
            canSummonDragon |= Bot.GetSpells().Any(c => c.IsCode(CardId.PMLL) && c.IsFacedown());
        }
        if (canSummonDragon)
        {
            bool summonFlag = false;
            // summon to search?
            if (!CheckWhetherNegated(true, true))
            {
                summonFlag |= !activatedCardIdList.Contains(CardId.PMLL) && !Bot.HasInHandOrInSpellZone(CardId.PMLL) && Bot.HasInDeck(CardId.PMLL);
                summonFlag |= Bot.HasInDeck(CardId.PMDR);
            }

            // summon to recycle beam
            if (!Bot.HasInMonstersZone(CardId.PMBeryl, faceUp: true) && !activatedCardIdList.Contains(CardId.PMDR + 1)
                && Bot.HasInGraveyard(CardId.PMDR) && Bot.GetSpellCountWithoutField() < 5)
            {
                summonFlag = true;
            }

            if (summonFlag && Card.IsCode(CardId.PMBeryl))
            {
                summonCount--;
                return true;
            }
        }
        bool canSummonHighness = ShouldNormalSummonHighness();

        if (canSummonHighness && Card.IsCode(CardId.Highness))
        {
            summonCount--;
            return true;
        }

        return false;
    }

    private bool ShouldNormalSummonHighness()
    {
        if (!Bot.HasInHand(CardId.Highness)) return false;

        if (IsArchfiendCardUsedThisTurn(CardId.Highness)) return false;

        if (Bot.HasInMonstersZone(CardId.Highness, faceUp: true)) return false;

        if (IsArchfiendBoardReady()) return false;

        if (!DefaultCheckWhetherBotCanSearch()) return false;

        if (!Bot.Graveyard.Any(card => card != null && card.HasSetcode(SetcodeArchfiend))) return false;

        return true;
    }

    private bool ShouldPMLLSearchDrillbeam()
    {
        if (!Bot.HasInDeck(CardId.PMDR)) return false;

        if (Bot.HasInHand(CardId.PMDR) || Bot.HasInSpellZone(CardId.PMDR))
            return false;

        if (Bot.HasInHandOrHasInMonstersZone(CardId.PMBeryl))
            return true;

        if (Bot.HasInHandOrHasInMonstersZone(CardId.SMSkull))
            return true;

        if (Bot.GetSpells().Any(c => c.IsFacedown() || Duel.CurrentChain.Contains(c)))
            return true;

        if (summonCount <= 0)
            return true;

        return false;
    }
}
