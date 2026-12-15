namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool PostExpansionNormalSummon()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsPostExpansionNormalSummonWindow() || Card == null ||
            !IsRadiantCard(Card) || !Card.IsMonster() ||
            Bot.GetMonsters().Any(c => c.IsCode(Card.Id)))
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex,
            CardId.RadiantTyphoonFonixTheGreatFlame))
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonKrosea) && HasRadiantSpellInHand())
        {
            return false;
        }
        if (Card.IsCode(CardId.RadiantTyphoonKrosea) && !CanUsePreferredKroseaTribute())
        {
            return false;
        }
        return true;
    }

    private bool TotemBirdSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra))
        {
            return false;
        }

        List<ClientCard> materials = Bot.GetMonsters().Where(c => c.Level == 3 &&
                CanUseAsExtraDeckMaterial(c) &&
                c.Attribute == (int)CardAttribute.Wind && !ShouldWaitForRadiantTrigger(c))
            .OrderBy(GetMaterialPriority).Take(2).ToList();
        if (materials.Count < 2)
        {
            return false;
        }
        AI.SelectMaterials(materials);
        return true;
    }

    private bool EnterblathnirSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra) ||
            (Duel.Turn <= 1 && Duel.Phase != DuelPhase.Main2))
        {
            return false;
        }

        List<ClientCard> materials = Bot.GetMonsters().Where(c => c.Level == 9 && c.IsFaceup() &&
                CanUseAsExtraDeckMaterial(c))
            .OrderBy(GetMaterialPriority).Take(2).ToList();
        if (materials.Count < 2 || !HasEnterblathnirFieldOrHandTarget())
        {
            return false;
        }
        AI.SelectMaterials(materials);
        return true;
    }

    private bool EnterblathnirActivate()
    {
        return Enemy.Hand.Count > 0 || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0 ||
            Enemy.Graveyard.Count > 0 || Enemy.Deck.Count > 0;
    }

    private bool HasEnterblathnirFieldOrHandTarget()
    {
        // The summon itself is only worthwhile when the opponent has a
        // visible field card or a hand card. Graveyard and Deck are kept as
        // resolution fallbacks after the Extra Deck monster is established.
        return Enemy.Hand.Count > 0 || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
    }

    private bool SPLittleKnightSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra) ||
            Util.GetProblematicEnemyCard(0, true) == null)
        {
            return false;
        }

        List<ClientCard> materials = Bot.GetMonsters().Where(c => c.IsFaceup() &&
                c.HasType(CardType.Effect) && CanUseAsLinkMaterial(c))
            .OrderBy(GetMaterialPriority).ToList();
        ClientCard linkMaterial = materials.FirstOrDefault(c => c.IsCode(
            CardId.WynnTheWindCharmerVerdant,
            CardId.RadiantTyphoonVaruroonTheMarineEidolon));
        ClientCard nonExtraMaterial = materials.FirstOrDefault(c =>
            c != linkMaterial && !c.IsExtraCard());
        if (linkMaterial == null || nonExtraMaterial == null)
        {
            return false;
        }

        AI.SelectMaterials(new List<ClientCard> { linkMaterial, nonExtraMaterial });
        return true;
    }

    private bool HraesvelgrSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra))
        {
            return false;
        }

        List<ClientCard> candidates = Bot.GetMonsters().Where(c => c.IsFaceup() &&
                CanUseAsLinkMaterial(c) &&
                c.Attribute == (int)CardAttribute.Wind && !ShouldWaitForRadiantTrigger(c) &&
                !IsValuableDisruptionMonster(c))
            .OrderBy(GetMaterialPriority).ToList();
        for (int i = 0; i < candidates.Count; ++i)
        {
            for (int j = i + 1; j < candidates.Count; ++j)
            {
                List<ClientCard> materials = new List<ClientCard> { candidates[i], candidates[j] };
                if (Util.CanMakeLinkRating(materials, 3))
                {
                    AI.SelectMaterials(materials);
                    return true;
                }
            }
        }

        if (candidates.Count >= 3)
        {
            AI.SelectMaterials(candidates.Take(3).ToList());
            return true;
        }
        return false;
    }

    private bool HraesvelgrActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        bool opponentActivatedFromGrave = Duel.CurrentChainInfo.Any(chain =>
            chain.ActivatePlayer == 1 && chain.HasLocation(CardLocation.Grave));
        bool opponentGraveCardTargeted = Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 1 && chain.Targets.Any(c => c != null &&
                    c.Controller == 1 && c.Location == CardLocation.Grave)) ||
            Duel.ChainTargets.Concat(Duel.LastChainTargets).Any(c => c != null &&
                c.Controller == 1 && c.Location == CardLocation.Grave);
        if (!opponentActivatedFromGrave && !opponentGraveCardTargeted)
        {
            return false;
        }

        ClientCard target = Enemy.Graveyard.Where(c => c.IsMonster() &&
                !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .OrderByDescending(c => c.Attack)
            .ThenByDescending(c => c.Defense)
            .FirstOrDefault();
        if (target == null)
        {
            return false;
        }
        AI.SelectCard(target);
        return true;
    }

    private bool WynnSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra) ||
            !Enemy.Graveyard.Any(c => c.Attribute == (int)CardAttribute.Wind))
        {
            return false;
        }
        return SelectGenericLinkTwoMaterials(true);
    }

    private bool WynnActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.WynnTheWindCharmerVerdant, 0))
        {
            ClientCard target = Enemy.Graveyard.Where(c => c.IsMonster() &&
                    c.Attribute == (int)CardAttribute.Wind)
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null)
            {
                return false;
            }
            AI.SelectCard(target);
            return true;
        }
        if (IsDescription(CardId.WynnTheWindCharmerVerdant, 1))
        {
            return !_enemyDrollResolved;
        }
        return false;
    }

    private bool GreatflyPrioritySummon()
    {
        if (Duel.Turn <= 1 || ShouldStopRadiantSpecialSummon(CardLocation.Extra) ||
            !IsMainPhase() || Bot.GetMonsterCount() < 5)
        {
            return false;
        }
        return SelectGenericLinkTwoMaterials(true, CardId.RadiantTyphoonFonixTheGreatFlame);
    }

    private bool GreatflyActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        ClientCard target = Bot.Graveyard.Where(c => c.IsMonster() &&
                c.Attribute == (int)CardAttribute.Wind)
            .OrderByDescending(c => c.Attack).FirstOrDefault();
        if (target == null)
        {
            return false;
        }
        AI.SelectCard(target);
        return true;
    }

    private List<ClientCard> GetGenericLinkTwoMaterials(bool requireWind, int excludedCardId = 0)
    {
        return Bot.GetMonsters().Where(c => c.IsFaceup() &&
                CanUseAsLinkMaterial(c) &&
                (!requireWind || c.Attribute == (int)CardAttribute.Wind) &&
                (excludedCardId == 0 || !c.IsCode(excludedCardId)) &&
                !ShouldWaitForRadiantTrigger(c))
            .OrderBy(GetMaterialPriority).Take(2).ToList();
    }

    private bool SelectGenericLinkTwoMaterials(bool requireWind, int excludedCardId = 0)
    {
        List<ClientCard> materials = GetGenericLinkTwoMaterials(requireWind, excludedCardId);
        if (materials.Count < 2)
        {
            return false;
        }
        AI.SelectMaterials(materials);
        return true;
    }

    private bool TyphonSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra))
        {
            return false;
        }
        bool emergency = Enemy.GetMonsters().Any(c => c != null && c.IsFaceup() &&
            c.IsExtraCard() && c.Attack >= 3000);
        return emergency && (Duel.Phase == DuelPhase.Main2 || !CanContinueRadiantEngine());
    }

    private bool TyphonActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        ClientCard target = Util.GetProblematicEnemyMonster(0, false) ?? Util.GetBestEnemyMonster(false, false);
        if (target == null)
        {
            return false;
        }
        // TY-PHON's return effect is non-targeting. Do not queue a card at
        // activation time: the server supplies the legal return candidates
        // only when the effect resolves. SelectResolutionCard will then
        // restrict that candidate list to opponent monsters.
        // The server asks for TY-PHON's single overlay material separately.
        AI.SelectCard(Card.Overlays);
        return true;
    }
}
