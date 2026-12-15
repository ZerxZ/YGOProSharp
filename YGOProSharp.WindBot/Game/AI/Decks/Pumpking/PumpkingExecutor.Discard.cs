namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectDiscard(IList<ClientCard> cards, int min, int max)
    {

        int[] priority =
        {
            CardId.DoomkingBalerdroch,
            CardId.Mezuki,
            CardId.VampireGrace,
            CardId.OfficiatingReverie,
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao,
            CardId.EldlichTheGoldenLord,
            CardId.GreatMammothOfTheNetherworld,
            CardId.DeltaOfInvitation,
            CardId.StareOfTheSnakeHair,
            CardId.Hublot,
            CardId.PumpkingTheKingOfGraveGhosts,
            CardId.CallOfTheHaunted,
            CardId.EctoplasmicFortification,
            CardId.VortexOfTime,
            CardId.GhostBelle,
            CardId.MaxxC,
            CardId.AshBlossom,
            CardId.InfiniteImpermanence,
            CardId.DominusImpulse
        };
        return SelectByIdPriority(cards, min, max, priority);
    }

    private int GetReverieDiscardScore(
        ClientCard card,
        IList<ClientCard> candidates)
    {
        if (card == null)
            return int.MaxValue;

        int score = 500;
        int copies = candidates.Count(c => c != null && c.IsCode(card.Id));

        if (card.IsCode(CardId.Mezuki))
            return 0;

        if (card.IsCode(CardId.DoomkingBalerdroch))
            score = HasFaceupFieldSpell() ? 10 : 110;
        else if (card.IsCode(CardId.ArmyOfTheHaunted))
            score = HasFaceupCall() ? 15 : 105;
        else if (card.IsCode(CardId.EldlichTheGoldenLord))
            score = HasFaceupFieldSpell() ? 20 : 115;
        else if (card.IsCode(CardId.VampireGrace))
            score = CanDiscardVampireGraceForReverie() ? 5 : 170;
        else if (card.IsCode(CardId.GreatMammothOfTheNetherworld))
            score = 55;
        else if (card.IsCode(CardId.ChangshiTheSpiridao))
            score = 70;
        else if (IsGenericHandTrap(card))
        {

            score = activatedThisTurn.Contains(card.Id) ? 30 : 80;
        }
        else
        {
            score = GetGenericHandDispositionScore(card, candidates);
        }

        if (copies > 1)
            score -= 45 + Math.Min(copies - 1, 3) * 10;

        if (card.IsCode(CardId.Hublot,
                CardId.StareOfTheSnakeHair,
                CardId.EctoplasmicFortification))
        {
            score += 260;
        }
        if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
            && !HasPumpkingInGrave())
        {
            score += 220;
        }
        if (card.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall())
            score += 190;
        if (card.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell())
            score += 170;

        return score;
    }

    private IList<ClientCard> SelectReverieDiscard(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || cards.Count < min)
            return null;

        if (changshiHandRescueRouteActive)
        {
            ClientCard changshi = cards.FirstOrDefault(c => c != null
                && c.IsCode(CardId.ChangshiTheSpiridao));
            if (changshi != null)
            {
                DebugRoute("REVERIE RESCUE DISCARD Changshi");
                return Util.CheckSelectCount(
                    new List<ClientCard> { changshi }, cards, min, max);
            }

            DebugRoute("ABORT Changshi-hand rescue: Reverie prompt has no Changshi");
            changshiHandRescueRouteActive = false;
        }

        List<ClientCard> ordered = cards
            .Where(c => c != null)
            .OrderBy(c => GetReverieDiscardScore(c, cards))
            .ThenByDescending(c => cards.Count(x => x != null && x.IsCode(c.Id)))
            .ThenBy(c => c.Id)
            .ToList();

        IList<ClientCard> selected = Util.CheckSelectCount(ordered, cards, min, max);
        if (selected != null)
        {
            if (selected.Any(c => c != null && c.IsCode(CardId.VampireGrace)))
            {
                vampireGraceRouteActive = true;
                DebugRoute("REVERIE DISCARD Vampire Grace: Reverie summon will open Grace trigger");
            }
            DebugRoute("REVERIE DISCARD selected="
                + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
        }
        return selected;
    }

    private bool IsGenericHandTrap(ClientCard card)
    {
        return card != null && card.IsCode(
            CardId.GhostBelle,
            CardId.MaxxC,
            CardId.AshBlossom,
            CardId.InfiniteImpermanence,
            CardId.DominusImpulse);
    }

    private bool HasGenericGraveyardValue(ClientCard card)
    {
        if (card == null)
            return false;
        if (card.IsCode(CardId.VampireGrace))
            return CanDiscardVampireGraceForReverie();

        return card.IsCode(
            CardId.DoomkingBalerdroch,
            CardId.Mezuki,
            CardId.OfficiatingReverie,
            CardId.ArmyOfTheHaunted,
            CardId.ChangshiTheSpiridao,
            CardId.EldlichTheGoldenLord,
            CardId.GreatMammothOfTheNetherworld);
    }

    private int GetGenericHandDispositionScore(
        ClientCard card,
        IList<ClientCard> handCandidates)
    {
        if (card == null)
            return int.MaxValue;

        int score = 500;
        int copies = handCandidates.Count(c => c != null && c.IsCode(card.Id));

        if (copies > 1)
            score -= 500 + Math.Min(copies - 1, 3) * 20;

        if (IsGenericHandTrap(card) && activatedThisTurn.Contains(card.Id))
            score -= 400;

        if (HasGenericGraveyardValue(card))
            score -= 180;

        if (IsGenericHandTrap(card))
            score -= 40;
        if (card.IsCode(CardId.Terraforming)
            && (HasFaceupFieldSpell()
                || Bot.HasInHand(CardId.DeltaOfInvitation)))
        {
            score -= 140;
        }
        if (card.IsCode(CardId.CallOfTheHaunted) && HasFaceupCall())
            score -= 100;

        if (card.IsCode(CardId.Hublot,
                CardId.StareOfTheSnakeHair,
                CardId.EctoplasmicFortification))
        {
            score += 320;
        }
        if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
        {
            score += HasPumpkingInGrave() ? 80 : 260;
            if (HasFaceupCall())
                score -= 120;
        }
        if (card.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell())
            score += 180;
        if (card.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall())
            score += 160;

        return score;
    }

    private IList<ClientCard> SelectGenericHandDisposition(
        IList<ClientCard> cards,
        int min,
        int max,
        int hint)
    {
        if (cards == null || min <= 0)
            return null;

        List<ClientCard> hand = cards
            .Where(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Hand)
            .ToList();
        if (hand.Count != cards.Count || hand.Count < min)
            return null;

        List<ClientCard> ordered = hand
            .OrderBy(c => GetGenericHandDispositionScore(c, hand))
            .ThenByDescending(c => hand.Count(x => x != null && x.IsCode(c.Id)))
            .ThenBy(c => c.Id)
            .ToList();

        int take = Math.Min(Math.Max(min, 1), Math.Min(max, ordered.Count));
        List<ClientCard> selected = ordered.Take(take).ToList();
        DebugRoute("GENERIC HAND DISPOSITION hint=" + hint
            + " selected="
            + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private IList<ClientCard> SelectEldlichHandSpellTrapCost(
        IList<ClientCard> cards,
        int min,
        int max)
    {
        if (cards == null || min <= 0)
            return null;

        List<ClientCard> costs = cards
            .Where(c => c != null
                && c.Controller == 0
                && c.Location == CardLocation.Hand
                && (c.IsSpell() || c.IsTrap()))
            .OrderBy(c => activatedThisTurn.Contains(c.Id) ? 0 : 1)
            .ThenByDescending(c => cards.Count(x => x != null && x.IsCode(c.Id)))
            .ThenBy(c => c.IsCode(CardId.CallOfTheHaunted) && !HasFaceupCall() ? 1 : 0)
            .ThenBy(c => c.IsCode(CardId.DeltaOfInvitation) && !HasFaceupFieldSpell() ? 1 : 0)
            .ThenBy(c => GetGenericHandDispositionScore(c, cards))
            .ThenBy(c => c.Id)
            .ToList();

        if (costs.Count < min)
            return null;

        int take = Math.Min(min, Math.Min(max, costs.Count));
        List<ClientCard> selected = costs.Take(take).ToList();
        DebugRoute("ELDLICH HAND COST selected="
            + string.Join(",", selected.Select(c => c.Id.ToString()).ToArray()));
        return selected;
    }
}
