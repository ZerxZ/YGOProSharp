namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool TheFallenTheVirtuousActivate()
    {
        if (!HasFallenExtraDeckCost())
        {
            return false;
        }

        ClientCard dodgeTarget = GetFallenNegationDodgeTarget();
        if (dodgeTarget != null)
        {
            _fallenDodgeTarget = dodgeTarget;
            return true;
        }

        bool canDestroy = GetOrderedFallenTargets(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Count > 0;
        if (canDestroy)
        {
            _fallenDodgeTarget = null;
        }
        return canDestroy;
    }

    private bool TheFallenNegationDodgeActivate()
    {
        ClientCard dodgeTarget = GetFallenNegationDodgeTarget();
        if (dodgeTarget == null || !HasFallenExtraDeckCost())
        {
            return false;
        }

        _fallenDodgeTarget = dodgeTarget;
        return true;
    }

    private bool HasFallenExtraDeckCost()
    {
        return Bot.HasInExtra(CardId.AlbionTheBrandedDragon) ||
            Bot.HasInExtra(CardId.EcclesiaAndTheDarkDragon);
    }

    private ClientCard GetFallenNegationDodgeTarget()
    {
        ChainInfo lastChain = Duel.CurrentChainInfo.LastOrDefault();
        if (lastChain == null || lastChain.ActivatePlayer != 1 ||
            !lastChain.IsActivateCode(CardId.EffectVeiler, CardId.InfiniteImpermanence))
        {
            return null;
        }

        return Duel.LastChainTargets.FirstOrDefault(c => c != null && c.Controller == 0 &&
            c.Location == CardLocation.MonsterZone && c.IsFaceup());
    }

    private bool GallantThiefActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.TheWorldsGreatestGallantThief, 1))
        {
            return Duel.LastChainPlayer == 1;
        }

        if (IsDescription(CardId.TheWorldsGreatestGallantThief, 2))
        {
            return Enemy.GetMonsters().Any(c => c.IsAttack());
        }
        return false;
    }

    private bool KroseaActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        // Krosea has an activated hand effect and a separate on-summon trigger.
        // The latter can be offered with ActivateDescription == -1, so location is
        // the reliable discriminator after the server has supplied a legal effect.
        if (Card.Location == CardLocation.Hand)
        {
            return CanSummonFromHandAfterPurulia();
        }

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (_enemyDrollResolved)
            {
                return false;
            }
            _usedKroseaSearch = true;
            return true;
        }
        return false;
    }

    private bool MeghalaActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        // Its self summon is a SpSummon procedure. Any legal Activate candidate
        // while Meghala is in the monster zone is therefore its deck-summon trigger.
        if (Card.Location != CardLocation.MonsterZone || _usedMeghalaDeckSummon ||
            ShouldStopRadiantSpecialSummon(CardLocation.Deck))
        {
            return false;
        }
        _usedMeghalaDeckSummon = true;
        return true;
    }

    private bool SwenActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        // Swen has only one activated effect; do not reject its summon trigger when
        // the protocol omits the effect description and reports -1.
        if (Card.Location != CardLocation.MonsterZone || _usedSwenSearch || _enemyDrollResolved ||
            !Bot.HasInDeck(CardId.RadiantTyphoonChant, CardId.RadiantTyphoonVision,
                CardId.RadiantTyphoonAscendance))
        {
            return false;
        }
        _usedSwenSearch = true;
        return true;
    }

    private bool DachsActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        // Dachs has only one activated effect; the legal field candidate is its
        // normal/special-summon search trigger regardless of description encoding.
        if (Card.Location != CardLocation.MonsterZone || _usedDachsSearch || _enemyDrollResolved)
        {
            return false;
        }
        _usedDachsSearch = true;
        return true;
    }

    private bool SmallRadiantSpecialSummon()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() || Bot.GetMonsterCount() >= 5 ||
            ShouldStopRadiantSpecialSummon(CardLocation.Hand))
        {
            return false;
        }

        // Keep Swen for a normal summon and its search only when a hand Meghala
        // is also present in the server-provided special-summon candidates.
        if (Card.IsCode(CardId.RadiantTyphoonSwen) &&
            Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala)) &&
            IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonMeghala))
        {
            return false;
        }

        // With Swen and Dachs together, preserve Dachs only when Swen is also
        // present in the server-provided special-summon candidates.
        if (Card.IsCode(CardId.RadiantTyphoonDachs) &&
            Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonSwen)) &&
            IsCurrentSpecialSummonCandidate(CardId.RadiantTyphoonSwen))
        {
            return false;
        }

        if (Card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            _usedMeghalaHandSummon = true;
        }
        if (Card.IsCode(CardId.RadiantTyphoonSwen))
        {
            _usedSwenHandSummon = true;
        }
        if (Card.IsCode(CardId.RadiantTyphoonDachs))
        {
            _usedDachsHandSummon = true;
        }
        return true;
    }

    private bool SmallRadiantNormalSummon()
    {
        return CanSummonFromHandAfterPurulia() && IsMainPhase();
    }

    private bool KroseaNormalSummon()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() || _enemyDrollResolved || HasRadiantSpellInHand() ||
            !CanUsePreferredKroseaTribute())
        {
            return false;
        }
        return true;
    }

    private bool GallantThiefSummon()
    {
        if (!CanSummonFromHandAfterPurulia() || !IsMainPhase() ||
            Bot.GetMonsterCount() != 0 || _skipGallantThiefSummonThisTurn ||
            !CanUseEnemyTributesForGallantThief())
        {
            return false;
        }

        _selectingGallantThiefTributes = true;
        return true;
    }

    private bool CanUseEnemyTributesForGallantThief()
    {
        List<ClientCard> usableMonsters = Enemy.GetMonsters()
            .Where(monster => !monster.IsMonsterNotBeSummonTribute()).ToList();
        return usableMonsters.Count >= 2 || usableMonsters.Any(IsSuitableGallantThiefTribute);
    }

    private bool IsSuitableGallantThiefTribute(ClientCard monster)
    {
        return monster != null && monster.IsFaceup() &&
            ((!monster.IsDisabled() && monster.IsFloodgate()) ||
                monster.IsMonsterDangerous() || monster.IsMonsterInvincible() ||
                monster.Attack >= 3000);
    }
}
