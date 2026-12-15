namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool SuperPolymerizationActivate()
    {
        if (Bot.Hand.All(c => c == Card) || ShouldStopRadiantSpecialSummon(CardLocation.Extra))
        {
            return false;
        }

        int fusionId;
        IList<ClientCard> fusionMaterials;
        if (!TryGetSuperPolymerizationPlan(out fusionId, out fusionMaterials))
        {
            return false;
        }

        List<ClientCard> discardPriority = Bot.Hand.Where(c => c != Card)
            .OrderBy(GetDiscardPriority).ToList();
        AI.SelectCard(discardPriority);
        AI.SelectNextCard(fusionId);
        AI.SelectMaterials(fusionMaterials);
        return true;
    }

    private bool TryGetSuperPolymerizationPlan(out int fusionId, out IList<ClientCard> fusionMaterials)
    {
        fusionId = 0;
        fusionMaterials = null;
        List<ClientCard> available = Bot.GetMonsters().Concat(Enemy.GetMonsters())
            .Where(c => c.IsFaceup() &&
                !(c.Controller == 0 && c.IsCode(CardId.RadiantTyphoonMeghala))).ToList();
        ClientCard problem = Util.GetProblematicEnemyMonster(0, false) ??
            Util.GetBestEnemyMonster(true, false);
        int bestScore = Int32.MinValue;

        for (int i = 0; i < available.Count; ++i)
        {
            for (int j = i + 1; j < available.Count; ++j)
            {
                ClientCard first = available[i];
                ClientCard second = available[j];
                if (first.Controller == 0 && second.Controller == 0)
                {
                    continue;
                }

                int candidateFusion = GetFusionForPair(first, second);
                if (candidateFusion == 0)
                {
                    continue;
                }

                int enemyMaterialCount = (first.Controller == 1 ? 1 : 0) + (second.Controller == 1 ? 1 : 0);
                bool containsProblem = problem != null && (first == problem || second == problem);
                if (enemyMaterialCount < 2 && !containsProblem)
                {
                    continue;
                }

                int score = enemyMaterialCount * 100;
                if (containsProblem)
                {
                    score += 80;
                }
                if (first.Controller == 1)
                {
                    score += Math.Max(first.Attack, first.Defense) / 100;
                }
                else
                {
                    score -= GetMaterialPriority(first) * 5;
                }
                if (second.Controller == 1)
                {
                    score += Math.Max(second.Attack, second.Defense) / 100;
                }
                else
                {
                    score -= GetMaterialPriority(second) * 5;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    fusionId = candidateFusion;
                    fusionMaterials = new List<ClientCard> { first, second };
                }
            }
        }
        return fusionId != 0;
    }

    private bool MudragonActivate()
    {
        if (IsDisabledOwnFieldMonster() || Card == null || Card.Location != CardLocation.MonsterZone ||
            !Card.IsFaceup())
        {
            return false;
        }

        // Mudragon's attribute-change effect can also be activated during the
        // opponent's turn. The server has already filtered the legal timing;
        // whenever it offers this sole effect, declare Wind for the Radiant
        // Typhoon lines that use this Fusion monster.
        AI.SelectAttribute(CardAttribute.Wind);
        return true;
    }

    private int GetFusionForPair(ClientCard first, ClientCard second)
    {
        if (Bot.HasInExtra(CardId.GaruraWingsOfResonantLife) &&
            CanUseGaruraMaterials(first, second))
        {
            return CardId.GaruraWingsOfResonantLife;
        }
        if (Bot.HasInExtra(CardId.MudragonOfTheSwamp) &&
            CanUseMudragonMaterials(first, second))
        {
            return CardId.MudragonOfTheSwamp;
        }
        if (Bot.HasInExtra(CardId.FavoriteHEROFlameWingman) &&
            CanUseFlameWingmanMaterials(first, second))
        {
            return CardId.FavoriteHEROFlameWingman;
        }
        if (Bot.HasInExtra(CardId.FavoriteHEROShiningFlareWingman) &&
            CanUseShiningFlareWingmanMaterials(first, second))
        {
            return CardId.FavoriteHEROShiningFlareWingman;
        }
        return 0;
    }

    private bool CanUseGaruraMaterials(ClientCard first, ClientCard second)
    {
        return IsFaceupSuperPolyMonster(first) && IsFaceupSuperPolyMonster(second) &&
            first.Race == second.Race && first.Attribute == second.Attribute &&
            first.Id != second.Id;
    }

    private bool CanUseMudragonMaterials(ClientCard first, ClientCard second)
    {
        return IsFaceupSuperPolyMonster(first) && IsFaceupSuperPolyMonster(second) &&
            first.Attribute == second.Attribute && first.Race != second.Race;
    }

    private bool CanUseFlameWingmanMaterials(ClientCard first, ClientCard second)
    {
        return IsFaceupSuperPolyMonster(first) && IsFaceupSuperPolyMonster(second) &&
            first.Race == second.Race && first.Attribute != second.Attribute;
    }

    private bool CanUseShiningFlareWingmanMaterials(ClientCard first, ClientCard second)
    {
        return IsFaceupSuperPolyMonster(first) && IsFaceupSuperPolyMonster(second) &&
            (first.HasType(CardType.Fusion) || second.HasType(CardType.Fusion));
    }

    private bool IsFaceupSuperPolyMonster(ClientCard card)
    {
        return card != null && card.IsMonster() && card.IsFaceup() &&
            card.Location == CardLocation.MonsterZone;
    }
}
