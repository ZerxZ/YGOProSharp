namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool IsNoLinkCards(ClientCard card)
    {
        if (card == null) return false;
        return ((card.IsCode(CardId.MythicalBeastJackalKing) || card.IsCode(CardId.TheMightyMasterofMagic)) && !card.IsDisabled())
            || card.IsCode(CardId.BorreloadSavageDragon) || card.IsCode(CardId.PSY_FramelordOmega) || card.IsCode(CardId.F_A_DawnDragster)
            || card.IsCode(CardId.TruKingofAllCalamities) || card.IsCode(CardId.HeraldoftheArcLight) || card.LinkCount >= 3;
    }

    private bool LinkuribohSummon()
    {
        List<ClientCard> materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.Level == 1);
        if (CountCards(materials, it => !it.HasType(CardType.Tuner)) <= 0 &&
            CountCards(materials, it => it.HasType(CardType.Tuner)) <= 1) return false;
        materials.Sort((cardA, cardB) =>
        {
            if (cardA.HasType(CardType.Tuner) && !cardB.HasType(CardType.Tuner)) return 1;
            if (!cardA.HasType(CardType.Tuner) && cardB.HasType(CardType.Tuner)) return -1;
            return 0;
        });
        AI.SelectMaterials(materials);
        return true;
    }

    private bool IsExtraZoneCard(ClientCard card)
    {
        if (card == null) return false;
        ClientCard ex_card = Bot.MonsterZone[5];
        if (ex_card == card) return true;
        ex_card = Bot.MonsterZone[6];
        if (ex_card == card) return true;
        return false;
    }

    private bool HeavymetalfoesElectrumiteSummon()
    {
        if (Odd_EyesMeteorburstDragonCheck()) return false;
        List<ClientCard> materials = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.HasType(CardType.Pendulum));
        if (materials.Count > 0)
        {
            materials.Sort((cardA, cardB) =>
            {
                if ((cardA.Level == 3 || cardA.HasType(CardType.Tuner)) && cardB.Level != 3 && !cardB.HasType(CardType.Tuner)) return -1;
                if (cardA.Level != 3 && !cardA.HasType(CardType.Tuner) && (cardB.Level == 3 || cardB.HasType(CardType.Tuner))) return 1;
                return CardContainer.CompareCardLevel(cardA, cardB);
            });
            materials.Reverse();
            List<ClientCard> result = new List<ClientCard>();
            foreach (var material in materials)
            {
                if (IsExtraZoneCard(material)) result.Insert(0, material);
                else if (IsNoLinkCards(material) || (material.HasType(CardType.Tuner) && Bot.HasInExtra(CardId.CrystronHalqifibrax)
                    && CountCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.HasType(CardType.Tuner)) <= 0)) continue;
                else result.Add(material);
            }
            if (result.Count < 2) return false;
            AI.SelectMaterials(result);
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    private bool CrystronHalqifibraxEffect()
    {
        return BeforeResult(ExecutorType.Activate);
    }

    private bool MechaPhantomBeastAuroradonSummon()
    {
        if (Bot.GetMonstersInMainZone().Count >= 4 || (!Bot.HasInDeck(CardId.MechaPhantomBeastO_Lion) && !IsCanSPSummonTunerLevel1()
            && !AnyCard(GetZoneCards(Bot, CardLocation.MonsterZone | CardLocation.Grave, true), it => it.IsCode(CardId.Deskbot001)))) return false;
        if (XyzModeCheck())
        {
            List<ClientCard> pre_materials = new List<ClientCard>();
            List<ClientCard> key_materials = FilterCards(GetZoneCards(Bot, CardLocation.Grave), card =>
            {
                return (card.IsCode(CardId.DDLamia) && !activate_DDLamia && CountCards(GetZoneCards(Bot, CardLocation.Onfield | CardLocation.Hand, true), scard =>
                { return MatchesSet(scard, 0xaf, 0xae) && scard.Id != CardId.DDLamia; }) > 0);
            });
            List<ClientCard> key_materials_2 = FilterCards(GetZoneCards(Bot, CardLocation.Grave), card => { return card.IsCode(CardId.JetSynchron) && !activate_JetSynchron; });
            pre_materials.AddRange(key_materials);
            pre_materials.AddRange(key_materials_2);
            if (!summoned) pre_materials.AddRange(FilterCards(Bot.Hand, card => { return !card.IsCode(CardId.DestrudotheLostDragon_Frisson) && card.Level < 5; }));
            pre_materials.AddRange(Bot.GetFaceupMonsters());
            var synchro_materials_lists = Util.GetSynchroMaterials(pre_materials, 7, 1, 1, false, true, null, card => { return !card.IsCode(CardId.MythicalBeastJackalKing); });
            var xyz_materials_lists = Util.GetXyzMaterials(GetZoneCards(Bot, CardLocation.MonsterZone | CardLocation.PendulumZone, true), 7, 1, false,
            card => { return !card.IsCode(CardId.F_A_DawnDragster) && !card.IsCode(CardId.TheMightyMasterofMagic); });
            var xyz_materials_lists_2 = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 7, 2, false,
           card => { return !card.IsCode(CardId.F_A_DawnDragster) && !card.IsCode(CardId.TheMightyMasterofMagic); });
            if ((synchro_materials_lists.Count > 0 && xyz_materials_lists.Count > 0) || xyz_materials_lists_2.Count > 0) return false;
        }
        List<ClientCard> cards = Bot.GetFaceupMonsters();
        cards.Sort(CardContainer.CompareCardLink);
        cards.Reverse();
        List<ClientCard> materials = Util.GetLinkMaterials(cards, 3, 2, 3,
            card => card.HasRace(CardRace.Machine) && !IsNoLinkCards(card)).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool SaryujaSkullDreadEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SaryujaSkullDread, 2))
        {
            AI.SelectCard(GetSendToDeckIds());
            return BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }

    private bool SaryujaSkullDreadSummon()
    {
        if (Bot.GetMonstersInMainZone().Count < 4 || (!Bot.HasInExtra(CardId.CrystronHalqifibrax) && !xyz_mode)) return false;
        List<ClientCard> temp_materials = Bot.GetFaceupMonsters();
        temp_materials.Sort((cardA, cardB) =>
        {
            if ((cardA.HasType(CardType.Tuner) && cardB.HasType(CardType.Tuner))
            || (!cardA.HasType(CardType.Tuner) && !cardB.HasType(CardType.Tuner)))
            {
                return CardContainer.CompareCardLevel(cardA, cardB);
            }
            else if (cardA.HasType(CardType.Tuner) && !cardB.HasType(CardType.Tuner)) return 1;
            return -1;
        });
        List<List<ClientCard>> materialLists = Util.GetLinkMaterials(temp_materials, 4, 3, 4,
            material => !IsNoLinkCards(material))
            .Where(list => list.Select(material => material.Id).Distinct().Count() == list.Count)
            .ToList();
        bool preferFourMaterials = Bot.Deck.Count > 4 &&
            ((CountCards(Bot.Hand, it => it.HasType(CardType.Tuner)) > 0
            || (Bot.HasInMonstersZone(CardId.DDLamia, false, false, true) && !activate_DDLamia && CountCards(
                GetZoneCards(Bot, CardLocation.Onfield | CardLocation.Hand, true),
                card => { return MatchesSet(card, 0xaf, 0xae) && card.Id != CardId.DDLamia; }) > 0)
            || (Bot.HasInMonstersZone(CardId.JetSynchron, false, false, true) && !activate_JetSynchron)) || xyz_mode);
        List<ClientCard> materials = preferFourMaterials
            ? materialLists.FirstOrDefault(list => list.Count == 4)
            : materialLists.FirstOrDefault();
        if (materials == null) return false;
        ClientCard extraZoneMaterial = materials.FirstOrDefault(IsExtraZoneCard);
        if (extraZoneMaterial != null)
        {
            materials.Remove(extraZoneMaterial);
            materials.Insert(0, extraZoneMaterial);
        }
        AI.SelectMaterials(materials);
        return BeforeResult(ExecutorType.Summon);
    }

    private bool CrystronHalqifibraxSummon()
    {
        List<ClientCard> materials = new List<ClientCard>();
        if (Bot.HasInExtra(CardId.MechaPhantomBeastAuroradon))
        {
            materials.Add(Bot.MonsterZone[5]);
            materials.Add(Bot.MonsterZone[6]);
        }
        List<ClientCard> mainMonsters = Bot.GetMonstersInMainZone();
        mainMonsters.Sort(CardContainer.CompareCardAttack);
        materials.AddRange(mainMonsters);
        AI.SelectMaterials(materials);
        if (materials.Distinct().Count() <= 3)
        {
            AI.SendCustomChat((int)CustomMessage.Surprise);
        }
        return true;
    }

    private bool MechaPhantomBeastAuroradonEffect()
    {
        if (ActivateDescription == -1) { link_summoned = true; return true; }
        else
        {
            if (!Bot.HasInDeck(CardId.MechaPhantomBeastO_Lion)
                && GetZoneCards(Enemy, CardLocation.Onfield).Count <= 0) return false;
            List<ClientCard> tRelease = new List<ClientCard>();
            List<ClientCard> nRelease = new List<ClientCard>();
            foreach (var card in Bot.GetMonsters())
            {
                if (card == null || IsNoLinkCards(card)) continue;
                if (card.Id == CardId.MechaPhantomBeastToken) tRelease.Add(card); else nRelease.Add(card);
            }
            int count = tRelease.Count() + nRelease.Count();
            opt_0 = false;
            opt_1 = false;
            opt_2 = false;
            if (count >= 3 && CountCards(Bot.Graveyard, it => it.HasType(CardType.Trap)) > 0) opt_2 = true;
            if (count >= 2 && Bot.HasInDeck(CardId.MechaPhantomBeastO_Lion)) opt_1 = true;
            if (count >= 1 && GetZoneCards(Enemy, CardLocation.Onfield).Count > 0) opt_0 = true;
            if (!opt_0 && !opt_1 && !opt_2) return false;
            return true;
        }
    }

    private void HeavymetalfoesElectrumiteAddIds(List<int> ids)
    {
        if (!summoned && Bot.HasInDeck(CardId.DarkContractwiththGate) && Bot.HasInDeck(CardId.DDLamia))
        {
            if (!AnyCard(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.HasType(CardType.Tuner)))
            {
                ids.Add(CardId.DDSavantKepler);
            }
            else
            {
                ids.Add(CardId.AstrographSorcerer);
                ids.Add(CardId.DDSavantKepler);
            }
        }
        ids.Add(CardId.AstrographSorcerer);
        ids.Add(CardId.FlameBeastoftheNekroz);
        ids.Add(CardId.DDSavantKepler);
    }

    private bool LinkuribohEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Duel.Player != 0) return BeforeResult(ExecutorType.Activate);
            return false;
        }
        return BeforeResult(ExecutorType.Activate);
    }

    private bool Raider_WingEffect()
    {
        if (!Bot.HasInMonstersZone(CardId.Raidraptor_ForceStrix, false, true, true)) return false;
        AI.SelectCard(CardId.Raidraptor_ForceStrix);
        return BeforeResult(ExecutorType.Activate);
    }

    private bool HeavymetalfoesElectrumiteEffect()
    {
        if (ActivateDescription != -1)
        {
            List<ClientCard> cards = FilterCards(GetZoneCards(Bot, CardLocation.SpellZone, true), it => !it.IsCode(CardId.DarkContractwiththGate));
            if (cards.Count <= 0)
            {
                HeavymetalfoesElectrumite_activate = true;
                return false;
            }
            HeavymetalfoesElectrumite_activate = false;
            return BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }
}
