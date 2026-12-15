namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private void RankSendToGrave(List<int> ids)
    {
        var extra = CheckShouldSpsummonExtraMonster();
        bool canSendDarkwurm = !activate_SupremeKingDragonDarkwurm_2 && Bot.GetMonsterCount() <= 0;
        if (extra.Count == 0)
        {
            if (canSendDarkwurm) ids.Add(CardId.SupremeKingDragonDarkwurm);
            if (!activate_DestrudotheLostDragon_Frisson) ids.Add(CardId.DestrudotheLostDragon_Frisson);
            if (!activate_JetSynchron) ids.Add(CardId.JetSynchron);
            ids.Add(CardId.FlameBeastoftheNekroz);
            return;
        }

        if (extra.Count > 1 || extra.Contains(CardId.HeavymetalfoesElectrumite))
        {
            if (canSendDarkwurm) ids.Add(CardId.SupremeKingDragonDarkwurm);
            if (extra.Count > 1)
            {
                if (AnyCard(Bot.Hand, card => card.Level < 7 && card.HasType(CardType.Monster)))
                    ids.Add(CardId.DestrudotheLostDragon_Frisson);
                if (Bot.GetHandCount() > 0) ids.Add(CardId.JetSynchron);
            }
            if (!summoned && Bot.HasInHand(CardId.RitualBeastTamerZeframpilica)) ids.Add(CardId.FlameBeastoftheNekroz);
        }
        else if (extra.Contains(CardId.CrystronHalqifibrax))
        {
            var available = GetZoneCards(Bot, CardLocation.Hand | CardLocation.MonsterZone, true);
            if (canSendDarkwurm && AnyCard(available, it => it.HasType(CardType.Tuner)))
                ids.Add(CardId.SupremeKingDragonDarkwurm);
        }
        else return;

        ids.AddRange([CardId.DestrudotheLostDragon_Frisson, CardId.JetSynchron,
            CardId.SupremeKingDragonDarkwurm, CardId.FlameBeastoftheNekroz]);
    }

    private int DisabledSort(ClientCard cardA, ClientCard cardB)
    {
        bool RitualBeastTamerZeframpilica_flag = !summoned && Bot.HasInExtra(CardId.HeraldoftheArcLight) && IsCanSPSummonTunerLevel1();
        if (((cardA.IsCode(CardId.RitualBeastTamerZeframpilica) && RitualBeastTamerZeframpilica_flag) || MatchesCode(cardA, CardId.MaxxC, CardId.Zefraath, CardId.MythicalBeastJackalKing, CardId.TheMightyMasterofMagic) || cardA.HasType(CardType.Trap) || cardA.HasType(CardType.Tuner))
            && !cardB.IsCode(CardId.RitualBeastTamerZeframpilica) && !cardB.HasType(CardType.Trap) && !MatchesCode(cardB, CardId.MaxxC, CardId.Zefraath, CardId.MythicalBeastJackalKing, CardId.TheMightyMasterofMagic) && !cardB.HasType(CardType.Tuner)) return 1;
        else if (!cardA.IsCode(CardId.RitualBeastTamerZeframpilica) && !cardA.HasType(CardType.Trap) && !MatchesCode(cardA, CardId.MaxxC, CardId.Zefraath, CardId.MythicalBeastJackalKing, CardId.TheMightyMasterofMagic) && !cardA.HasType(CardType.Tuner)
            && ((cardB.IsCode(CardId.RitualBeastTamerZeframpilica) && RitualBeastTamerZeframpilica_flag) || MatchesCode(cardB, CardId.MaxxC, CardId.Zefraath, CardId.MythicalBeastJackalKing, CardId.TheMightyMasterofMagic) || cardB.HasType(CardType.Trap) || cardB.HasType(CardType.Tuner))) return -1;
        return 0;
    }

    private List<int> GetDisabledIds()
    {
        List<int> ids = new List<int>();
        ids.Add(CardId.DestrudotheLostDragon_Frisson);
        ids.Add(CardId.Blackwing_ZephyrostheElite);
        ids.Add(CardId.Raider_Wing);
        ids.Add(CardId.Raidraptor_SingingLanius);
        ids.Add(CardId.PSY_FrameDriver);
        if (!Bot.HasInGraveyard(CardId.Raidraptor_ArsenalFalcon) || !Bot.HasInExtra(CardId.TruKingofAllCalamities)) ids.Add(CardId.Rank_Up_MagicSoulShaveForce);
        if (Bot.HasInBanished(CardId.PSY_FrameDriver)) ids.Add(CardId.PSY_FramegearGamma);
        ids.Add(CardId.LightoftheYangZing);
        ids.Add(CardId.DDLamia);
        ids.AddRange(GetCardsRepeatCardsId(Bot.Hand));
        List<ClientCard> hands = GetZoneCards(Bot, CardLocation.Hand);
        hands.Sort(DisabledSort);
        List<int> hand_ids = ClientCardsToCardsId(hands, true);
        ids.AddRange(hand_ids);
        return ids;
    }

    private List<int> GetSendToDeckIds()
    {
        List<int> ids = new List<int>();
        List<int> repeat_ids = GetCardsRepeatCardsId(GetZoneCards(Bot, CardLocation.Hand));
        ids.Add(CardId.MechaPhantomBeastO_Lion);
        ids.AddRange(repeat_ids);
        ids.Add(CardId.Raidraptor_SingingLanius);
        ids.Add(CardId.Raider_Wing);
        ids.Add(CardId.Blackwing_ZephyrostheElite);
        ids.Add(CardId.PSY_FrameDriver);
        ids.Add(CardId.LightoftheYangZing);
        ids.Add(CardId.Rank_Up_MagicSoulShaveForce);
        if (activate_ZefraProvidence) ids.Add(CardId.ZefraProvidence);
        if (activate_OracleofZefra) ids.Add(CardId.OracleofZefra);
        if (activate_DragonShrine) ids.Add(CardId.DragonShrine);
        if (activate_SpellPowerMastery) ids.Add(CardId.SpellPowerMastery);
        List<ClientCard> hands = GetZoneCards(Bot, CardLocation.Hand);
        hands.Sort(DisabledSort);
        List<int> hand_ids = ClientCardsToCardsId(hands, true);
        ids.AddRange(hand_ids);
        return ids;
    }
}
