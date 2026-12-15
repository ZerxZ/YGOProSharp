namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool NeedsNonZombieExtraDeckSummon()
    {
        return !zombieLockedThisTurn && !CanAcceptZombieLock();
    }

    private bool HasVampireGraceInRouteState()
    {
        if (Bot.HasInGraveyard(CardId.VampireGrace)
            || Bot.HasInMonstersZone(CardId.VampireGrace, faceUp: true))
        {
            return true;
        }

        return Bot.GetMonsters().Any(xyz => xyz != null
            && xyz.Overlays != null
            && xyz.Overlays.Contains(CardId.VampireGrace));
    }

    private bool IsVampireGraceRouteLive()
    {
        return vampireGraceRouteActive && HasVampireGraceInRouteState();
    }

    private bool IsUnlinkedFaceupCall(ClientCard card)
    {
        return card != null
            && card.Controller == 0
            && card.Location == CardLocation.SpellZone
            && card.IsFaceup()
            && card.IsCode(CardId.CallOfTheHaunted)
            && GetCallLinkedMonster(card) == null;
    }

    private ClientCard GetCallLinkedMonster(ClientCard call)
    {
        if (call == null
            || !call.IsCode(CardId.CallOfTheHaunted)
            || call.TargetCards == null)
        {
            return null;
        }

        return Bot.GetMonsters().FirstOrDefault(monster => monster != null
            && monster.Controller == 0
            && monster.Location == CardLocation.MonsterZone
            && call.TargetCards.Any(target => MatchesCard(monster, target)));
    }

    private bool CanCommitFreshSetCallToEldlichRoute()
    {
        return Duel.Player == 0
            && callSetByPumpking
            && !zombieLockedThisTurn
            && !dominusImpulseHandLock
            && HasEldlichRouteExtraDeck()
            && HasEldlichLinkSeedOnField()
            && HasOpenMainMonsterZone()
            && Bot.HasInGraveyard(CardId.EldlichTheGoldenLord);
    }

    private bool IsFreshSetCallForEldlich(ClientCard card)
    {
        return card != null
            && card.Controller == 0
            && card.Location == CardLocation.SpellZone
            && card.IsFacedown()
            && card.IsCode(CardId.CallOfTheHaunted)
            && MatchesCard(card, freshSetCallByPumpkingInstance)
            && CanCommitFreshSetCallToEldlichRoute();
    }

    private bool IsSpentDeltaFieldCost(ClientCard card)
    {
        return card != null
            && card.Controller == 0
            && card.Location == CardLocation.SpellZone
            && card.IsFaceup()
            && card.IsCode(CardId.DeltaOfInvitation)
            && MatchesCard(card, spentDeltaFieldInstance);
    }

    private int GetEldlichGraveFieldCostScore(ClientCard card)
    {
        if (card == null
            || card.Controller != 0
            || card.Location != CardLocation.SpellZone)
        {
            return int.MaxValue;
        }

        if (IsUnlinkedFaceupCall(card))
            return 0;
        if (IsSpentDeltaFieldCost(card))
            return 10;
        if (card.IsCode(CardId.FlyingMary))
            return 20;
        if (card.IsFacedown() && card.IsCode(CardId.VortexOfTime))
            return 30;
        if (IsFreshSetCallForEldlich(card))
            return 40;

        return int.MaxValue;
    }

    private ClientCard GetBestEldlichGraveFieldCost(
        IEnumerable<ClientCard> source = null)
    {
        IEnumerable<ClientCard> pool = source ?? Bot.GetSpells();
        return pool
            .Where(c => GetEldlichGraveFieldCostScore(c) < int.MaxValue)
            .OrderBy(GetEldlichGraveFieldCostScore)
            .ThenBy(c => c.Sequence)
            .FirstOrDefault();
    }

    private bool HasSafeEldlichGraveFieldCost()
    {
        return GetBestEldlichGraveFieldCost() != null;
    }
}
