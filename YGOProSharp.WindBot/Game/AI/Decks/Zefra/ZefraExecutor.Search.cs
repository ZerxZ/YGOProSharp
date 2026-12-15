namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private void RankSearch(IList<ClientCard> cards, List<int> ids)
    {
        if (AnyCard(cards, card => card.Location == CardLocation.Deck && card.HasSetcode(0xc4)))
            RankZefraSearch(cards, ids);
        else if (AllCards(cards, it => it.Location == CardLocation.Extra))
            HeavymetalfoesElectrumiteAddIds(ids);
        else if (AllCards(cards, it => it.HasSetcode(0x12a)))
        {
            if (!HasInZone(Bot, CardLocation.PendulumZone | CardLocation.Hand, CardId.ServantofEndymion, true)
                || !Bot.HasInDeck(CardId.TheMightyMasterofMagic) || !Bot.HasInDeck(CardId.MythicalBeastJackalKing))
                ids.Add(CardId.ServantofEndymion);
            ids.Add(CardId.TheMightyMasterofMagic);
            ids.Add(CardId.MythicalBeastJackalKing);
        }
        else if (AllCards(cards, it => it.HasSetcode(0xaf)))
            ids.AddRange([CardId.DDLamia, CardId.DDSavantKepler]);
    }

    private void RankZefraSearch(IList<ClientCard> cards, List<int> ids)
    {
        if (!activate_ZefraProvidence) ids.Add(CardId.ZefraProvidence);
        if (p_summoned)
        {
            if (!summoned && Bot.HasInExtra(CardId.HeavymetalfoesElectrumite)
                && CountCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.HasType(CardType.Pendulum)) == 1)
            {
                ids.AddRange([CardId.Zefraxi_TreasureoftheYangZing, CardId.StellarknightZefraxciton,
                    CardId.RitualBeastTamerZeframpilica, CardId.NinePillarsofYangZing, CardId.ShaddollZefracore]);
            }
            ids.Add(CardId.ZefraDivineStrike);
        }
        if (!activate_OracleofZefra) ids.Add(CardId.OracleofZefra);
        const CardLocation scales = CardLocation.Hand | CardLocation.PendulumZone;
        if (!activate_p_Zefraath && !HasInZone(Bot, scales, CardId.Zefraath, true))
            ids.Add(CardId.Zefraath);
        if (HasInZone(Bot, scales, CardId.SupremeKingGateZero, true)
            && !AnyCard(Bot.Hand, it => it.HasType(CardType.Tuner))
            && !Bot.HasInHand(CardId.Zefraxi_TreasureoftheYangZing))
            ids.Add(CardId.Zefraxi_TreasureoftheYangZing);

        var pendulums = FilterCards(Bot.Hand, card => card.HasType(CardType.Pendulum) && !card.IsCode(CardId.Zefraath));
        var zefra = FilterCards(pendulums, it => it.HasSetcode(0xc4));
        if (zefra.Count > 0)
        {
            RankPartnerScale(cards, ids, zefra.Min(c => c.RScale));
            return;
        }

        if (pendulums.Count == 0 && !activate_p_Zefraath && HasInZone(Bot, scales, CardId.Zefraath, true))
            ids.AddRange([CardId.Zefraxi_TreasureoftheYangZing, CardId.SatellarknightZefrathuban, CardId.RitualBeastTamerZeframpilica]);
        ids.AddRange([CardId.SecretoftheYangZing, CardId.FlameBeastoftheNekroz, CardId.StellarknightZefraxciton,
            CardId.SatellarknightZefrathuban, CardId.RitualBeastTamerZeframpilica, CardId.Zefraxi_TreasureoftheYangZing]);
    }

    private void RankPartnerScale(IList<ClientCard> cards, List<int> ids, int minScale)
    {
        if (!Bot.HasInHand(CardId.Zefraath))
        {
            if (Bot.HasInGraveyard(CardId.FlameBeastoftheNekroz)) ids.Add(CardId.RitualBeastTamerZeframpilica);
            ids.Add(CardId.SecretoftheYangZing);
            ids.Add(CardId.Zefraxi_TreasureoftheYangZing);
            return;
        }

        // 已有另一侧的多个可选刻度时，优先保留展开资源。
        int partners = minScale < 5
            ? CountCards(cards, IsZefraScaleAbove)
            : CountCards(cards, IsZefraScaleBelow);
        if (partners > 1)
        {
            ids.Add(CardId.ShaddollZefracore);
            if (!Bot.HasInHand(CardId.Zefraxi_TreasureoftheYangZing)) ids.Add(CardId.Zefraxi_TreasureoftheYangZing);
            ids.Add(CardId.SecretoftheYangZing);
            ids.Add(CardId.FlameBeastoftheNekroz);
            ids.Add(CardId.StellarknightZefraxciton);
            ids.Add(CardId.SatellarknightZefrathuban);
            ids.Add(CardId.RitualBeastTamerZeframpilica);
        }
        else if (minScale < 5)
        {
            ids.Add(CardId.Zefraxi_TreasureoftheYangZing);
            ids.Add(CardId.RitualBeastTamerZeframpilica);
            ids.Add(CardId.SatellarknightZefrathuban);
        }
        else
        {
            ids.Add(CardId.StellarknightZefraxciton);
            ids.Add(CardId.SecretoftheYangZing);
            ids.Add(CardId.FlameBeastoftheNekroz);
            ids.Add(CardId.ShaddollZefracore);
        }
    }

    private void RankZefraathScale(List<int> ids)
    {
        int[] pScales = GetPScales(Bot);
        int rScale = pScales[0];
        int lScale = pScales[1];
        int pScale = (rScale != 5) ? rScale : lScale;
        if (pScale < 5)
        {
            if (!activate_SecretoftheYangZing && !AnyCard(GetZoneCards(Bot, CardLocation.Hand | CardLocation.Extra, true), it => it.IsCode(CardId.SecretoftheYangZing))) ids.Add(CardId.SecretoftheYangZing);
            if (!activate_ShaddollZefracore && AnyCard(GetZoneCards(Bot, CardLocation.PendulumZone, true), card => { return !card.IsCode(CardId.Zefraath) && card.HasSetcode(0xc4); })) ids.Add(CardId.ShaddollZefracore);
            ids.Add(CardId.StellarknightZefraxciton);
            ids.Add(CardId.SecretoftheYangZing);
            ids.Add(CardId.ShaddollZefracore);
        }
        else
        {
            ids.Add(CardId.Zefraxi_TreasureoftheYangZing);
            ids.Add(CardId.SatellarknightZefrathuban);
            ids.Add(CardId.RitualBeastTamerZeframpilica);
        }
    }
}
