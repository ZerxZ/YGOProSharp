namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool Odd_EyesMeteorburstDragonCheck()
    {
        if (!XyzModeCheck()) return false;
        var materials_lists = Util.GetXyzMaterials(MergeList(new List<ClientCard>() { Card },
            GetZoneCards(Bot, CardLocation.MonsterZone | CardLocation.PendulumZone, true)), 7, 2, false,
            card => { return !card.IsCode(CardId.F_A_DawnDragster) && !card.IsCode(CardId.TheMightyMasterofMagic); });
        if (materials_lists.Count <= 0) return false;
        List<ClientCard> pre_materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), SecretoftheYangZingCheck);
        var materials_sy_lists = Util.GetSynchroMaterials(pre_materials, 7, 1, 1, false, true, null, card => { return !card.IsCode(CardId.MythicalBeastJackalKing) && !card.IsCode(CardId.HeraldoftheArcLight); });
        if (materials_sy_lists.Count <= 0) return false;
        Odd_EyesMeteorburstDragon_materials.Clear();
        foreach (var materials in materials_sy_lists)
        {
            if (CountCards(materials, it => it.IsCode(CardId.SupremeKingGateZero)) > 0)
            {
                Odd_EyesMeteorburstDragon_materials.AddRange(materials);
                return true;
            }
        }
        Odd_EyesMeteorburstDragon_materials.AddRange(materials_sy_lists[0]);
        return true;
    }

    private bool Odd_EyesMeteorburstDragonSummon()
    {
        if (!Odd_EyesMeteorburstDragonCheck()) return false;
        AI.SelectMaterials(Odd_EyesMeteorburstDragon_materials);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool Odd_EyesMeteorburstDragonEffect()
    {
        AI.SelectCard(CardId.SupremeKingGateZero);
        return BeforeResult(ExecutorType.Activate);
    }

    private List<ClientCard> GetSynchroMaterials()
    {
        List<ClientCard> materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true),
            card => { return !IsNoLinkCards(card) && !card.HasType(CardType.Link | CardType.Xyz); });
        return materials;
    }

    private bool DestrudotheLostDragon_FrissonEffect()
    {
        if (Bot.HasInExtra(CardId.CrystronHalqifibrax)) return BeforeResult(ExecutorType.Activate);
        if (!Bot.HasInExtra(CardId.F_A_DawnDragster) && !Bot.HasInExtra(CardId.Odd_EyesMeteorburstDragon)) return false;
        List<ClientCard> pre_materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), card => { return SecretoftheYangZingCheck(card) && !IsNoLinkCards(card) && !card.HasType(CardType.Tuner) && card.Level > 0; });
        if (pre_materials.Count <= 0) return false;
        List<ClientCard> cards = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), card =>
        {
            return !IsNoLinkCards(card) && card.Level > 0 && !card.HasType(CardType.Tuner);
        });
        if (cards.Count <= 0) return false;
        AI.SelectCard(cards);
        return BeforeResult(ExecutorType.Activate);
    }

    private bool IsCanSynchroSummon(int level)
    {
        return AnyCard(GetSynchroMaterials(), card =>
        {
            return (card.Level + level == 8
            && AnyCard(Bot.ExtraDeck, synchro_card => { return MatchesCode(synchro_card, CardId.BorreloadSavageDragon, CardId.PSY_FramelordOmega); }))
            || (card.Level + level == 7 && SecretoftheYangZingCheck(card) && AnyCard(Bot.ExtraDeck, synchro_card => { return MatchesCode(synchro_card, CardId.Odd_EyesMeteorburstDragon, CardId.F_A_DawnDragster); }))
            || (card.Level + level == 5 && Bot.HasInExtra(CardId.Denglong_FirstoftheYangZing))
            || (card.Level + level == 4 && Bot.HasInExtra(CardId.HeraldoftheArcLight));
        });
    }

    private bool DDLamiaEffect()
    {
        if (Bot.HasInExtra(CardId.MechaPhantomBeastAuroradon) && Bot.GetMonstersInMainZone().Count >= 3) return false;
        if (!Bot.HasInExtra(CardId.CrystronHalqifibrax) && !IsCanSynchroSummon(Card.Level)) return false;
        AI.SelectCard(CardId.DarkContractwiththGate, CardId.DDSavantKepler);
        activate_DDLamia = true;
        return true;
    }

    private bool DragonShrineEffect()
    {
        return BeforeResult(ExecutorType.Activate);
    }

    private bool BorreloadSavageDragonSummon_2()
    {
        if (xyz_mode) return BorreloadSavageDragonSummon();
        return false;
    }

    private bool BorreloadSavageDragonSummon()
    {
        var materials_lists = Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), Card.Level, 1, 1, false, true, null,
             card => { return !card.IsCode(CardId.F_A_DawnDragster) && !card.IsCode(CardId.TheMightyMasterofMagic) && !card.IsCode(CardId.HeraldoftheArcLight); });
        if (materials_lists.Count <= 0) return false;
        foreach (var materials in materials_lists)
        {
            if (AnyCard(materials, it => it.IsCode(CardId.MechaPhantomBeastToken)))
            {
                AI.SelectMaterials(materials);
                return BeforeResult(ExecutorType.Summon);
            }
        }
        AI.SelectMaterials(materials_lists[0]);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool BorreloadSavageDragonEffect()
    {
        /*
         * effect1 bug: Unable to read card info in the func "OnselectCard"
         *              Unable to run in the "ActivateDescription == -1"
         */
        AI.SelectCard(new[]
            {
                CardId.SaryujaSkullDread,
                CardId.MechaPhantomBeastAuroradon,
                CardId.HeavymetalfoesElectrumite,
                CardId.CrystronHalqifibrax,
                CardId.Raidraptor_WiseStrix
            });
        return BeforeResult(ExecutorType.Activate);
    }

    private bool PSY_FramelordOmegaEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player == 0) return BeforeResult(ExecutorType.Activate);
            else
            {
                if (Bot.Banished.Count <= 0) return false;
                AI.SelectCard(CardsIdToClientCards(new List<int> { CardId.JetSynchron, CardId.DDLamia }, Bot.Banished));
                return BeforeResult(ExecutorType.Activate);
            }
        }
        else
        {
            if (Bot.Graveyard.Count <= 0) return false;
            AI.SelectCard(CardsIdToClientCards(new List<int> { CardId.Zefraath, CardId.CrystronHalqifibrax, CardId.Denglong_FirstoftheYangZing, CardId.BorreloadSavageDragon, CardId.DDLamia }, Bot.Graveyard));
            return BeforeResult(ExecutorType.Activate);
        }
    }

    private bool SecretoftheYangZingCheck(ClientCard card)
    {
        if (card.IsCode(CardId.SecretoftheYangZing) && Bot.HasInHandOrInSpellZone(CardId.NinePillarsofYangZing))
        {
            return CountCards(GetZoneCards(Bot, CardLocation.Hand | CardLocation.PendulumZone | CardLocation.MonsterZone, true), p_card =>
            {
                return p_card.HasSetcode(0xc4) && p_card.HasType(CardType.Pendulum);
            }) <= 0;
        }
        return true;
    }

    private bool F_A_DawnDragsterSummon()
    {
        List<ClientCard> pre_materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), SecretoftheYangZingCheck);
        var materials_lists = Util.GetSynchroMaterials(pre_materials, 7, 1, 1, false, true, null, card => { return !card.IsCode(CardId.MythicalBeastJackalKing) && !card.IsCode(CardId.HeraldoftheArcLight); });
        if (materials_lists.Count <= 0) return false;
        foreach (var materials in materials_lists)
        {
            if (CountCards(materials, card =>
            {
                return card.HasType(CardType.Tuner) && card.HasRace(CardRace.Machine);
            }) <= 0)
            {
                AI.SelectMaterials(materials);
                return BeforeResult(ExecutorType.Summon);
            }
        }
        AI.SelectMaterials(materials_lists[0]);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool Denglong_FirstoftheYangZingSummon_2()
    {
        if (xyz_mode) return Denglong_FirstoftheYangZingSummon();
        return false;
    }

    private bool Denglong_FirstoftheYangZingSummon()
    {
        var materials_lists = Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), 5, 1, 1, false, true, null,
            card => { return !card.IsCode(CardId.HeraldoftheArcLight); });
        if (materials_lists.Count <= 0) return false;
        AI.SelectMaterials(materials_lists[0]);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool Denglong_FirstoftheYangZingEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Denglong_FirstoftheYangZing, 1)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(CardId.NinePillarsofYangZing, CardId.SecretoftheYangZing, CardId.Zefraxi_TreasureoftheYangZing);
        }
        else
        {
            AI.SelectCard(CardId.SecretoftheYangZing, CardId.Zefraxi_TreasureoftheYangZing, CardId.LightoftheYangZing);
        }
        return true;
    }

    private bool JetSynchronEffect()
    {

        if (Card.Location == CardLocation.Grave)
        {
            if (!IsCanSynchroSummon(Card.Level)) return false;
            if (AnyCard(GetZoneCards(Bot, CardLocation.Extra), card => { return card.HasType(CardType.Synchro) || MatchesCode(card, CardId.CrystronHalqifibrax, CardId.Linkuriboh); }))
            {
                activate_JetSynchron = true;
                List<ClientCard> dcards = CardsIdToClientCards(GetDisabledIds(), Bot.Hand);
                if (!Bot.HasInExtra(CardId.CrystronHalqifibrax) && dcards.Count <= 0) return false;
                AI.SelectCard(dcards);
                return BeforeResult(ExecutorType.Activate);
            }
        }
        return false;
    }
}
