namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool SeaSpiritSummon()
    {
        if (!IsMainPhase() || ShouldStopRadiantSpecialSummon(CardLocation.Extra) ||
            !CanSummonSeaSpiritNow())
        {
            return false;
        }

        if (ShouldPrioritizeKroseaTributeOverSeaSpirit())
        {
            return false;
        }

        List<ClientCard> materials = Bot.GetMonsters().Where(IsRadiantMonster)
            .Where(CanUseAsLinkMaterial)
            .Where(c => !ShouldWaitForRadiantTrigger(c))
            .OrderBy(GetMaterialPriority).Take(2).ToList();
        if (materials.Count < 2)
        {
            return false;
        }

        AI.SelectMaterials(materials);
        _seaSpiritSummoned = true;
        return true;
    }

    private bool SeaSpiritActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheMarineEidolon, 0) ||
            IsMarineEidolonSummonTrigger())
        {
            return true;
        }

        if (IsDescription(CardId.RadiantTyphoonVaruroonTheMarineEidolon, 1))
        {
            ClientCard enemyTarget = GetMarineEidolonEnemyTarget(Enemy.GetMonsters());
            ClientCard ownTarget = GetMarineEidolonOwnTarget(Bot.GetMonsters());
            if (enemyTarget == null || ownTarget == null)
            {
                return false;
            }
            return true;
        }

        if (IsMarineEidolonQuickPlayTrigger())
        {
            if (Bot.HasInSpellZone(CardId.RadiantTyphoonMandate))
            {
                return false;
            }
            _marineQuickPlayTriggerPending = false;
            _marineTrapPlacementPending = true;
            return true;
        }
        return false;
    }

    private bool EcclesiaActivate()
    {
        return IsMainPhase() && Card != null &&
            Card.IsCode(CardId.EcclesiaAndTheDarkDragon) &&
            Card.Location == CardLocation.Grave;
    }

    private bool GaruraActivate()
    {
        return Card != null && Card.IsCode(CardId.GaruraWingsOfResonantLife) &&
            Card.Location == CardLocation.Grave;
    }

    private bool AlbionActivate()
    {
        return Card != null && Card.IsCode(CardId.AlbionTheBrandedDragon) &&
            Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End;
    }

    private bool FavoriteHEROFlameWingmanActivate()
    {
        if (IsDisabledOwnFieldMonster() || Card == null || !Card.IsCode(CardId.FavoriteHEROFlameWingman) ||
            Card.Location != CardLocation.MonsterZone || !Card.IsFaceup())
        {
            return false;
        }

        // The attack-announcement effect is only offered when its battle
        // target is face-up with at least 2200 ATK.
        if (IsDescription(CardId.FavoriteHEROFlameWingman, 0))
        {
            return true;
        }

        // Use the Quick Effect as the intended upgrade into Shining Flare
        // Wingman. Flame Wingman itself supplies the Fusion-monster material;
        // preserve Meghala when choosing the other face-up field material.
        if (IsDescription(CardId.FavoriteHEROFlameWingman, 1))
        {
            return !ShouldStopRadiantSpecialSummon(CardLocation.Extra) &&
                Bot.HasInExtra(CardId.FavoriteHEROShiningFlareWingman) &&
                Bot.GetMonsters().Any(c => c != Card && c.IsFaceup() &&
                    CanUseAsExtraDeckMaterial(c));
        }
        return false;
    }

    private bool FavoriteHEROShiningFlareWingmanActivate()
    {
        if (IsDisabledOwnFieldMonster() || Card == null || !Card.IsCode(CardId.FavoriteHEROShiningFlareWingman) ||
            Card.Location != CardLocation.MonsterZone || !Card.IsFaceup())
        {
            return false;
        }

        if (IsDescription(CardId.FavoriteHEROShiningFlareWingman, 0))
        {
            return !_enemyDrollResolved;
        }

        // Its battle-destruction damage is mandatory. Normally the server
        // forces it directly, but accept it if several mandatory triggers
        // are being ordered through the executor list.
        return IsDescription(CardId.FavoriteHEROShiningFlareWingman, 1);
    }
}
