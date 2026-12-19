namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private List<ClientCard> GetDeployableHandMonsters()
    {
        List<ClientCard> handMonsters = Bot.Hand.Where(IsEnneacraftMonster)
            .OrderBy(DeploymentPriority)
            .ToList();
        HashSet<ClientCard> reserved = new HashSet<ClientCard>(GetReservedScaleCards());
        return handMonsters.Where(c => !reserved.Contains(c)).ToList();
    }

    private List<ClientCard> GetReservedScaleCards()
    {
        int reserveCount = Math.Max(0, 2 - PendulumScaleCount());
        if (reserveCount == 0)
            return new List<ClientCard>();

        List<ClientCard> scaleCandidates = Bot.Hand.Where(c => c != null
                && IsEnneacraftMonster(c) && IsLevel1(c.Id))
            .ToList();
        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        int protectedScaleCount = protectedAnchor != null
            && scaleCandidates.Contains(protectedAnchor) ? 1 : 0;
        int availableForScales = scaleCandidates.Count - protectedScaleCount;
        reserveCount = Math.Min(reserveCount, Math.Max(0, availableForScales));

        return scaleCandidates.Where(c => !Object.ReferenceEquals(c, protectedAnchor))
            .OrderBy(ScaleReservationPriority)
            .ThenBy(FinalScalePriority)
            .Take(reserveCount)
            .ToList();
    }

    private ClientCard GetProtectedBoardAnchor(IEnumerable<ClientCard> source)
    {
        if (!NeedsBoardAnchor())
            return null;

        return source.Where(c => c != null && IsEnneacraftMonster(c))
            .OrderBy(c => c.Id == CardId.Atori ? 0 : 1)
            .ThenBy(DeploymentPriority)
            .FirstOrDefault();
    }

    private bool NeedsBoardAnchor()
    {
        return OpenMonsterZones() > 0
            && !Bot.GetMonsters().Any(c => c != null && IsEnneacraftMonster(c));
    }

    private bool ShouldPrioritizeBoardOverScales()
    {
        return scaleRouteAborted && NeedsBoardAnchor()
            && Bot.Hand.Any(IsEnneacraftMonster);
    }

    private int ScaleReservationPriority(ClientCard card)
    {
        if (card == null || !IsLevel1(card.Id))
            return Int32.MaxValue;
        bool represented = HasCoreOnMonsterZone(card.Id)
            || Bot.Hand.Count(c => c != null && c.Id == card.Id) >= 2;
        if (!IsCore(card.Id))
            return 0;
        if (represented)
            return 10;
        return 40;
    }

    private List<ClientCard> GetRecoveryRouteScaleCandidates()
    {
        if (ShouldPrioritizeBoardOverScales())
            return new List<ClientCard>();

        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        List<ClientCard> safe = GetScaleCandidates(false)
            .Where(c => !Object.ReferenceEquals(c, protectedAnchor))
            .ToList();
        if (safe.Count > 0)
            return safe;
        return GetScaleCandidates(true)
            .Where(c => !Object.ReferenceEquals(c, protectedAnchor))
            .ToList();
    }

    private void RegisterScaleRouteInterruption(ClientCard card)
    {
        scaleRouteInterruptions++;
        if (scaleRouteInterruptions >= 2)
            scaleRouteAborted = true;
    }

    private List<ClientCard> GetPreFieldScaleCandidates()
    {
        if (PendulumScaleCount() >= 2 || ShouldPrioritizeBoardOverScales())
            return new List<ClientCard>();

        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        return Bot.Hand.Where(c => c != null && IsLevel1(c.Id)
                && !pendulumSearchAttempted.Contains(c.Id)
                && !Object.ReferenceEquals(c, protectedAnchor))
            .OrderBy(RouteScalePriority)
            .ToList();
    }

    private List<ClientCard> GetPostReturnScaleCandidates()
    {
        if (PendulumScaleCount() >= 2 || ShouldPrioritizeBoardOverScales())
            return new List<ClientCard>();
        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        return Bot.Hand.Where(c => c != null && IsLevel1(c.Id)
                && !pendulumSearchAttempted.Contains(c.Id)
                && !Object.ReferenceEquals(c, protectedAnchor))
            .OrderBy(c => IsCore(c.Id) ? 1 : 0)
            .ThenBy(RouteScalePriority)
            .ToList();
    }

    private List<ClientCard> GetRecoverySearchScaleCandidates()
    {
        if (PendulumScaleCount() >= 2 || ShouldPrioritizeBoardOverScales())
            return new List<ClientCard>();
        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        return Bot.Hand.Where(c => c != null && IsLevel1(c.Id)
                && !pendulumSearchAttempted.Contains(c.Id)
                && CanUseCoreAsTemporaryScale(c)
                && !Object.ReferenceEquals(c, protectedAnchor))
            .OrderBy(RouteScalePriority)
            .ToList();
    }

    private List<ClientCard> GetScaleCandidates(bool allowLastCore)
    {
        return Bot.Hand.Where(c => c != null && IsLevel1(c.Id)
                && IsEnneacraftMonster(c))
            .Where(c => allowLastCore || CanUseCoreAsScale(c))
            .OrderBy(FinalScalePriority)
            .ToList();
    }

    private List<ClientCard> GetFinalScaleCandidates()
    {
        List<ClientCard> reserved = GetReservedScaleCards();
        if (reserved.Count > 0)
            return reserved.OrderBy(FinalScalePriority).ToList();

        ClientCard protectedAnchor = GetProtectedBoardAnchor(Bot.Hand);
        List<ClientCard> safe = GetScaleCandidates(false)
            .Where(c => !Object.ReferenceEquals(c, protectedAnchor))
            .ToList();
        if (safe.Count > 0)
            return safe;
        return GetScaleCandidates(true)
            .Where(c => !Object.ReferenceEquals(c, protectedAnchor))
            .ToList();
    }

    private bool CanUseCoreAsTemporaryScale(ClientCard card)
    {
        if (card == null || !IsCore(card.Id))
            return true;
        if (HasCoreOnMonsterZone(card.Id))
            return true;
        return Bot.Hand.Count(c => c != null && c.Id == card.Id) >= 2;
    }

    private bool CanUseCoreAsScale(ClientCard card)
    {
        if (card == null || !IsCore(card.Id))
            return true;
        if (HasCoreOnMonsterZone(card.Id))
            return true;
        return Bot.Hand.Count(c => c != null && c.Id == card.Id) >= 2;
    }
}
