namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private int GetMaterialValue(ClientCard card)
    {
        if (card == null) return 999;
        if (card.IsCode(CardId.GreatMammothOfTheNetherworld)) return 0;
        if (card.IsCode(CardId.StareOfTheSnakeHair)) return 1;
        if (card.IsCode(CardId.ArmyOfTheHaunted)) return 2;
        if (card.IsCode(CardId.VampireGrace)) return 3;
        if (card.IsCode(CardId.ChangshiTheSpiridao)) return 3;
        if (card.IsCode(CardId.OfficiatingReverie)) return 4;
        if (IsHublot(card)) return 5;
        if (card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)) return 6;
        if (card.IsCode(CardId.DoomkingBalerdroch)) return 20;
        if (card.IsCode(CardId.EldlichTheGoldenLord)) return 21;
        return 10;
    }

    private List<ClientCard> GetRank6Materials(bool zombiesOnly)
    {
        return Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.Level == 6 && !c.HasType(CardType.Xyz | CardType.Link)
                && (!zombiesOnly || IsZombie(c)))
            .OrderBy(GetMaterialValue)
            .ThenBy(c => c.Attack)
            .ToList();
    }

    private bool SelectRank6Materials(bool zombiesOnly)
    {
        List<ClientCard> materials = GetRank6Materials(zombiesOnly);
        if (materials.Count < 2)
            return false;
        AI.SelectMaterials(materials.Take(2).ToList());
        return true;
    }

    private ClientCard GetCallLinkedLevel6(
        IEnumerable<ClientCard> candidates)
    {
        if (candidates == null)
            return null;

        List<ClientCard> legal = candidates
            .Where(c => c != null && c.IsFaceup() && c.Level == 6
                && !c.HasType(CardType.Xyz | CardType.Link))
            .ToList();
        foreach (ClientCard call in Bot.GetSpells().Where(c => c != null
            && c.IsFaceup() && c.IsCode(CardId.CallOfTheHaunted)))
        {
            ClientCard linked = GetCallLinkedMonster(call);
            ClientCard match = legal.FirstOrDefault(c => MatchesCard(c, linked));
            if (match != null)
                return match;
        }
        return null;
    }

    private int GetChangshiRescueMaterialRoleScore(ClientCard card)
    {
        if (card == null)
            return 999;
        if (GetCallLinkedLevel6(new[] { card }) != null)
            return 0;

        if (card.IsCode(CardId.VampireGrace))
            return 5;
        if (card.IsDisabled())
            return 10;
        if (IsHublot(card))
            return 15;
        if (card.IsCode(CardId.ChangshiTheSpiridao)
            && !changshiMillResolved)
        {
            return 100;
        }
        return 20;
    }

    private List<ClientCard> GetChangshiRescueRank6Materials(
        IEnumerable<ClientCard> candidates)
    {
        List<ClientCard> legal = (candidates ?? Enumerable.Empty<ClientCard>())
            .Where(c => c != null && c.IsFaceup() && c.Level == 6
                && !c.HasType(CardType.Xyz | CardType.Link)
                && IsZombie(c))
            .ToList();
        if (legal.Count < 2)
            return new List<ClientCard>();

        List<ClientCard> selected = new List<ClientCard>();
        ClientCard linked = GetCallLinkedLevel6(legal);
        if (linked != null)
            selected.Add(linked);

        selected.AddRange(legal
            .Where(c => !selected.Contains(c))
            .OrderBy(GetChangshiRescueMaterialRoleScore)
            .ThenBy(c => c.Attack)
            .ThenBy(c => c.Sequence)
            .Take(2 - selected.Count));

        return selected.Count == 2
            ? selected
            : new List<ClientCard>();
    }

    private List<ClientCard> GetSamuelMaterials()
    {
        if (IsVampireGraceRouteLive())
        {

            if (!HasGreatPumpkingOnField())
                return new List<ClientCard>();
            return GetChangshiRescueRank6Materials(Bot.GetMonsters());
        }

        if (changshiHandRescueRouteActive
            && HasGreatPumpkingOnField()
            && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
        {

            return GetChangshiRescueRank6Materials(Bot.GetMonsters());
        }

        if (ashReplayLineActive)
        {

            List<ClientCard> ashMaterials = Bot.GetMonsters()
                .Where(c => c.IsFaceup() && c.Level == 6
                    && !c.HasType(CardType.Xyz | CardType.Link))
                .OrderBy(c => c.IsCode(CardId.ArmyOfTheHaunted) ? 0
                    : c.IsCode(CardId.ChangshiTheSpiridao) ? 1
                    : c.IsCode(CardId.OfficiatingReverie) ? 2
                    : c.IsCode(CardId.GreatMammothOfTheNetherworld) ? 3
                    : IsHublot(c) ? 9 : 5)
                .ThenBy(GetMaterialValue)
                .ToList();

            ClientCard army = ashMaterials.FirstOrDefault(c =>
                c.IsCode(CardId.ArmyOfTheHaunted));
            ClientCard changshi = ashMaterials.FirstOrDefault(c =>
                c.IsCode(CardId.ChangshiTheSpiridao));
            if (army != null && changshi != null)
                return new List<ClientCard> { army, changshi };

            if (changshi != null)
            {
                ClientCard second = ashMaterials.FirstOrDefault(c => c != changshi);
                if (second != null)
                    return new List<ClientCard> { changshi, second };
            }

            return ashMaterials.Take(2).ToList();
        }

        ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
            && c.Level == 6 && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
        if (pumpking == null)
            return new List<ClientCard>();

        ClientCard secondNormal = Bot.GetMonsters()
            .Where(c => c != pumpking && c.IsFaceup() && c.Level == 6
                && !c.HasType(CardType.Xyz | CardType.Link))
            .OrderBy(c => c.IsCode(CardId.ChangshiTheSpiridao) ? 0 : 1)
            .ThenBy(c => IsHublot(c) ? 10 : GetMaterialValue(c))
            .FirstOrDefault();
        if (secondNormal == null)
            return new List<ClientCard>();

        return new List<ClientCard> { pumpking, secondNormal };
    }

    private bool CanNormalSamuelFirstReachGreatPumpking(
        IList<ClientCard> materials)
    {
        if (ashReplayLineActive || materials == null || materials.Count != 2)
            return ashReplayLineActive;

        int remainingLevel6 = Bot.GetMonsters().Count(c =>
            IsLevel6Zombie(c) && !materials.Contains(c));
        if (remainingLevel6 <= 0)
            return false;

        return Bot.Graveyard.Any(c => c != null
            && IsLevel6Zombie(c)
            && c.IsCanRevive()
            && !c.IsCode(CardId.AshBlossom));
    }

    private List<ClientCard> GetGreatPumpkingMaterials()
    {
        if (IsVampireGraceRouteLive()
            && !HasGreatPumpkingOnField()
            && GetRank6Materials(true).Count >= 4)
        {

            return GetChangshiRescueRank6Materials(Bot.GetMonsters());
        }

        if (changshiHandRescueRouteActive
            && !HasGreatPumpkingOnField()
            && Bot.HasInGraveyard(CardId.ChangshiTheSpiridao))
        {

            return GetChangshiRescueRank6Materials(Bot.GetMonsters());
        }

        if (ashReplayLineActive)
        {
            ClientCard ashLineHublot = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                && c.Level == 6 && IsHublot(c));
            ClientCard pumpking = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
                && c.Level == 6 && c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
            bool hasChangshi = Bot.HasInMonstersZone(CardId.ChangshiTheSpiridao, faceUp: true);
            if (ashLineHublot != null && pumpking != null && hasChangshi)
                return new List<ClientCard> { ashLineHublot, pumpking };
            return new List<ClientCard>();
        }

        if (!Bot.HasInMonstersZone(CardId.OfficiatorOfDoomSamuel, faceUp: true)
            || !HasPumpkingInGrave())
        {
            return new List<ClientCard>();
        }

        ClientCard hublot = Bot.GetMonsters().FirstOrDefault(c =>
            c.IsFaceup() && c.Level == 6 && IsHublot(c));
        ClientCard revived = Bot.GetMonsters().FirstOrDefault(c =>
            c.IsFaceup() && c.Level == 6 && c.IsCode(samuelRevivedCardId));
        if (hublot != null && revived != null && hublot != revived)
            return new List<ClientCard> { hublot, revived };

        List<ClientCard> fallback = GetRank6Materials(true)
            .Where(c => !c.IsCode(CardId.PumpkingTheKingOfGraveGhosts))
            .OrderBy(c => IsHublot(c) ? 0 : 1)
            .ThenBy(c => c.IsCode(samuelRevivedCardId) ? 0 : 1)
            .ThenBy(GetMaterialValue)
            .Take(2)
            .ToList();
        return fallback.Count == 2 ? fallback : new List<ClientCard>();
    }

    private List<ClientCard> GetRank10Materials()
    {
        List<ClientCard> materials = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.Level == 10
                && !c.HasType(CardType.Xyz | CardType.Link))
            .OrderBy(c => c.IsCode(CardId.EldlichTheMadGoldenLord) ? 0
                : c.IsCode(CardId.EldlichTheGoldenLord) ? 1 : 2)
            .ThenBy(c => c.Attack)
            .Take(2)
            .ToList();
        return materials.Count == 2 ? materials : new List<ClientCard>();
    }

    private bool IsDeltaToken(ClientCard card)
    {
        return card != null && card.HasType(CardType.Token) && IsZombie(card);
    }

    private bool IsReverieRecoverableXyz(ClientCard card)
    {

        return IsSpentZombieXyz(card);
    }

    private bool IsAllowedZombieLinkMaterial(ClientCard card)
    {
        if (card == null || !card.IsFaceup() || !IsZombie(card)
            || card.HasType(CardType.Link))
        {
            return false;
        }

        if (card.HasType(CardType.Xyz))
            return IsSpentZombieXyz(card);

        return true;
    }

    private int GetZombieLinkMaterialValue(ClientCard card)
    {
        if (IsDeltaToken(card)) return 0;

        if (IsSpentZombieXyz(card)) return 1;
        if (card != null && card.Level != 6 && !card.HasType(CardType.Xyz)) return 2;
        if (card != null && card.IsCode(CardId.GreatMammothOfTheNetherworld)) return 10;
        if (card != null && card.IsCode(CardId.OfficiatingReverie)) return 11;
        if (card != null && card.IsCode(CardId.ChangshiTheSpiridao)) return 12;
        if (card != null && card.IsCode(CardId.ArmyOfTheHaunted)) return 13;
        if (card != null && IsHublot(card)) return 14;
        if (card != null && card.IsCode(CardId.PumpkingTheKingOfGraveGhosts)) return 15;
        return 20;
    }

    private List<ClientCard> GetPreferredZombieLinkMaterials(ClientCard required, int total)
    {
        List<ClientCard> result = new List<ClientCard>();
        if (required != null)
            result.Add(required);

        result.AddRange(Bot.GetMonsters()
            .Where(c => c != required && IsAllowedZombieLinkMaterial(c))
            .OrderBy(GetZombieLinkMaterialValue)
            .ThenBy(GetMaterialValue)
            .ThenBy(c => c.Attack)
            .Take(Math.Max(0, total - result.Count)));

        return result.Count == total ? result : new List<ClientCard>();
    }

    private List<ClientCard> GetFlyingMaryEldlichMaterials()
    {
        ClientCard fallen = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()
            && c.IsCode(CardId.FallenAngelOfTheGoldenLand));
        if (fallen == null)
            return new List<ClientCard>();

        return GetPreferredZombieLinkMaterials(fallen, 2);
    }

    private List<ClientCard> GetLinkZombieMaterials()
    {
        return Bot.GetMonsters()
            .Where(IsAllowedZombieLinkMaterial)
            .OrderBy(GetZombieLinkMaterialValue)
            .ThenBy(GetMaterialValue)
            .ThenBy(c => c.Attack)
            .ToList();
    }
}
