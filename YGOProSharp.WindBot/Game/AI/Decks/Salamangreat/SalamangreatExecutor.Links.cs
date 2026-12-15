namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private static readonly int[] WolfMaterials =
    {
        CardId.Veilynx,
        CardId.JackJaguar,
        CardId.Falco,
        CardId.Foxy,
        CardId.MirageStallio,
        CardId.Gazelle
    };

    private bool Charmer_summon()
    {
        if (Duel.Phase != DuelPhase.Main1 || Duel.Turn == 1) return false;
        if (!Enemy.Graveyard.Any(card => card.HasAttribute(CardAttribute.Fire))) return false;
        var extra = Bot.GetMonstersInExtraZone();
        if (extra.Count != 0 && extra.Count(c => c.Owner == 0 && c.IsCode(CardId.Veilynx, CardId.MirageStallio)) != 1)
            return false;

        var materials = Util.GetLinkMaterials(WeakestFirst(), 2, 2, 2,
            card => !card.HasType(CardType.Link) || card.LinkCount < 2)
            .FirstOrDefault(list => list.Any(card => card.HasAttribute(CardAttribute.Fire)));
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private List<ClientCard> WeakestFirst()
    {
        var monsters = Bot.GetFaceupMonsters();
        monsters.Sort(CardContainer.CompareCardAttack);
        return monsters;
    }

    private bool Charmer_activate()
    {
        if (Card.Location == CardLocation.MonsterZone)
            AI.SelectCard(CardId.Veilynx);
        return true;
    }

    private bool HeatLeo_summon()
    {
        if (Duel.Turn == 1 || Duel.Phase != DuelPhase.Main1) return false;
        if (wasWolfSummonedUsingItself && Bot.GetMonsterCount() <= 3) return false;
        if (!Enemy.GetSpells().Any(card => card.IsFloodgate())) return false;

        int ownAttack = Util.GetBestBotMonster(true)?.Attack ?? 0;
        int enemyPower = Util.GetBestEnemyMonster(true)?.GetDefensePower() ?? 0;
        if (enemyPower < ownAttack) return false;

        var materials = Util.GetLinkMaterials(WeakestFirst(), 3, 2, 3,
            card => card.HasAttribute(CardAttribute.Fire) && card.HasType(CardType.Effect)
                && (!card.HasType(CardType.Link) || card.LinkCount < 2)).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool SunlightWolf_summon()
    {
        if (Bot.HasInMonstersZone(CardId.SunlightWolf))
            return ReincarnateSunlightWolf();

        wasWolfSummonedUsingItself = false;
        if (!Bot.HasInMonstersZone(CardId.Veilynx)) return true;

        if (Bot.HasInMonstersZone(CardId.MirageStallio) && Bot.HasInMonstersZone(CardId.Gazelle))
        {
            AI.SelectCard(CardId.Veilynx);
            AI.SelectNextCard(CardId.MirageStallio);
        }
        else
        {
            AI.SelectCard(WolfMaterials);
            AI.SelectNextCard(WolfMaterials);
        }

        var material = Bot.GetMonstersInExtraZone().FirstOrDefault(c => c.IsCode(CardId.Veilynx));
        sunlightPosition = material == null ? SelectSetPlace() : 1 << material.Sequence;
        AI.SelectPlace(sunlightPosition);
        return true;
    }

    private bool ReincarnateSunlightWolf()
    {
        if (wasWolfSummonedUsingItself) return false;
        bool canRecover = !wasFieldspellUsedThisTurn && Bot.HasInGraveyard(SalamangreatBackRow);
        if (!canRecover && !Bot.HasInHandOrInSpellZone(CardId.SalamangreatRage)) return false;

        AI.SelectOption(1);
        AI.SelectMaterials(new[] { CardId.SunlightWolf, CardId.Veilynx, CardId.JackJaguar, CardId.Gazelle });
        wasWolfSummonedUsingItself = true;
        AI.SelectPlace(sunlightPosition);
        return true;
    }

    private bool Wolf_activate()
    {
        wasWolfActivatedThisTurn = true;
        AI.SelectCard(new List<int>() {
            CardId.Gazelle,
            CardId.SalamangreatRoar,
            CardId.SalamangreatRage,
            CardId.Foxy,
            CardId.AshBlossom,
            CardId.Fowl,
            CardId.SunlightWolf,
            CardId.Veilynx,
            CardId.HeatLeo,
            CardId.Spinny
        });
        return true;
    }

    private bool Veilynx_summon()
    {
        if (wasStallioActivated || wasWolfActivatedThisTurn) return false;

        var monsters = Bot.GetMonstersInMainZone();
        bool hasVeilynx = Bot.HasInMonstersZone(CardId.Veilynx);
        bool triggerGazelle = Bot.HasInHand(CardId.Gazelle) && !wasGazelleSummonedThisTurn
            && !Bot.HasInGraveyard(CardId.JackJaguar) && monsters.Count(c => c.Level == 3) <= 1;
        bool searchSanctuary = Bot.HasInMonstersZone(CardId.SunlightWolf)
            && !Bot.HasInSpellZoneOrInGraveyard(CardId.Sanctuary) && !wasWolfSummonedUsingItself;
        bool openExtraZone = !hasVeilynx && monsters.Count >= 3 && !Bot.GetMonstersInExtraZone().Any(c => c.Owner == 0);

        if (triggerGazelle || searchSanctuary || openExtraZone)
        {
            if (hasVeilynx && monsters.Count == 2) return false;
            monsters.Sort(CardContainer.CompareCardLevel);
            monsters.Reverse();
            AI.SelectMaterials(monsters);
            return true;
        }

        if (HasOtherStarterInHand() || !Bot.HasInHand(CardId.Spinny)) return false;
        if (Bot.HasInMonstersZone(CardId.Gazelle) && Bot.HasInMonstersZone(CardId.SunlightWolf))
        {
            AI.SelectMaterials(CardId.Gazelle);
            return true;
        }
        if (wasVeilynxSummonedThisTurn) return false;
        wasVeilynxSummonedThisTurn = true;
        return true;
    }
}
