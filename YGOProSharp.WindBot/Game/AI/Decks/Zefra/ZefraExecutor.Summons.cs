namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private void RankSpecialSummon(IList<ClientCard> cards, List<int> ids)
    {
        if (AllCards(cards, it => it.Location == CardLocation.Hand))
        {
            int[] tuners = [CardId.DestrudotheLostDragon_Frisson, CardId.PSY_FrameDriver,
                CardId.JetSynchron, CardId.PSY_FramegearGamma, CardId.LightoftheYangZing];
            int[] others = [CardId.TheMightyMasterofMagic, CardId.MythicalBeastJackalKing, CardId.SecretoftheYangZing];
            bool tunerFirst = NeedsHandTuner();
            ids.AddRange(tunerFirst ? tuners : others);
            ids.AddRange(tunerFirst ? others : tuners);
        }
        else if (AllCards(cards, card =>
        {
            return MatchesCode(card, CardId.LightoftheYangZing, CardId.PSY_FramegearGamma,
            CardId.MechaPhantomBeastO_Lion, CardId.JetSynchron, CardId.Deskbot001, CardId.DDLamia);
        }))
        {
            if (Bot.GetMonstersInMainZone().Count <= 1) ids.Add(CardId.Deskbot001);
            ids.Add(CardId.JetSynchron);
            ids.Add(CardId.Deskbot001);
            ids.Add(CardId.LightoftheYangZing);
            ids.Add(CardId.PSY_FramegearGamma);
        }
    }

    private bool NeedsHandTuner()
    {
        if (!summoned || !Bot.HasInExtra(CardId.CrystronHalqifibrax)
            || AnyCard(Bot.MonsterZone, card => card.IsFaceup() && card.HasType(CardType.Tuner)))
            return false;
        if (Bot.HasInGraveyard(CardId.DDLamia) && !activate_DDLamia
            && !AnyCard(GetZoneCards(Bot, CardLocation.Onfield | CardLocation.Hand, true),
                card => MatchesSet(card, 0xaf, 0xae) && card.Id != CardId.DDLamia))
            return false;
        return !(Bot.HasInGraveyard(CardId.JetSynchron) && !activate_JetSynchron)
            && !(Bot.HasInGraveyard(CardId.DestrudotheLostDragon_Frisson) && !activate_DestrudotheLostDragon_Frisson);
    }

    private List<int> CheckShouldSpsummonExtraMonster()
    {
        List<int> extra_ids = new List<int>() { CardId.HeavymetalfoesElectrumite, CardId.CrystronHalqifibrax };
        if (!Bot.HasInExtra(CardId.HeavymetalfoesElectrumite)) extra_ids.Remove(CardId.HeavymetalfoesElectrumite);
        if (!Bot.HasInExtra(CardId.CrystronHalqifibrax)) extra_ids.Remove(CardId.CrystronHalqifibrax);
        if (extra_ids.Count <= 0) return extra_ids;
        bool DD_summon_check = false;
        if (Bot.HasInExtra(CardId.CrystronHalqifibrax) && ((!summoned && Bot.HasInDeck(CardId.DDSavantKepler) && (Bot.HasInDeck(CardId.DarkContractwiththGate) || Bot.HasInHandOrInSpellZone(CardId.DarkContractwiththGate)
            ) && !activate_DarkContractwiththGate && Bot.HasInDeck(CardId.DDLamia)) || (AnyCard(Bot.Hand, it => it.HasType(CardType.Tuner)) &&
            (Bot.HasInDeck(CardId.AstrographSorcerer) || Bot.HasInHand(CardId.AstrographSorcerer)))))
        {
            DD_summon_check = true;
        }
        if (Bot.SpellZone[0] != null && Bot.SpellZone[4] != null)
        {
            List<ClientCard> spSummonMonster = GetPSpSummonMonster(Bot, Bot.SpellZone[0], Bot.SpellZone[4]);
            if (DD_summon_check && spSummonMonster != null)
            {

                List<ClientCard> pSpsummonMonster = FilterCards(spSummonMonster, it => it.HasType(CardType.Pendulum));
                List<ClientCard> monsterCards = FilterCards(GetZoneCards(Bot, CardLocation.MonsterZone), card =>
                { return card.IsFaceup() && card.HasType(CardType.Pendulum); });
                if (MergeList(pSpsummonMonster, monsterCards).Count <= 0) extra_ids.Remove(CardId.HeavymetalfoesElectrumite);
            }
            else
            {
                extra_ids.Remove(CardId.HeavymetalfoesElectrumite);
            }
        }
        else
        {
            if (!((Bot.HasInHand(CardId.OracleofZefra) && !activate_OracleofZefra) || (Bot.HasInHand(CardId.ZefraProvidence)
                  && !activate_ZefraProvidence) || (Bot.HasInHand(CardId.Zefraath) && !activate_p_Zefraath)))
            {
                extra_ids.Clear();
            }
        }
        if (!DD_summon_check) extra_ids.Remove(CardId.HeavymetalfoesElectrumite);
        return extra_ids;
    }

    private bool DDLamiaSummon()
    {
        if (!IsCanSynchroSummon(Card.Level)) return false;
        if (Bot.HasInExtra(CardId.Linkuriboh) || (Bot.HasInExtra(CardId.CrystronHalqifibrax) &&
            GetZoneCards(Bot, CardLocation.MonsterZone, true).Count > 0))
        {
            summoned = true;
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    private bool SupremeKingDragonDarkwurmEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            activate_SupremeKingDragonDarkwurm_1 = true;
            return BeforeResult(ExecutorType.Activate);
        }
        if (Card.Location == CardLocation.MonsterZone)
        {
            activate_SupremeKingDragonDarkwurm_2 = true;
            return BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool SupremeKingDragonDarkwurmSummon()
    {
        if ((!activate_p_Zefraath && Bot.HasInHand(CardId.Zefraath) && !activate_SupremeKingDragonDarkwurm_1 && Bot.HasInDeck(CardId.SupremeKingGateZero) && AnyCard(Bot.Hand, it => it.HasType(CardType.Tuner)))
            || (AnyCard(GetZoneCards(Bot, CardLocation.Hand), card => { return card.LinkCount > 5; }) &&
            !Bot.HasInHand(CardId.SupremeKingGateZero) && !activate_SupremeKingDragonDarkwurm_2))
        {
            summoned = true;
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    private bool DefaultSummon_2()
    {
        if (Card.Location == CardLocation.Hand && Card.Level <= 4
            && Bot.HasInExtra(CardId.CrystronHalqifibrax) && (AnyCard(GetZoneCards(Bot, CardLocation.MonsterZone, true), card => { return Card.HasType(CardType.Tuner) ? true : card.HasType(CardType.Tuner); })))
        {
            summoned = true;
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    private bool IsCanSPSummonTunerLevel1()
    {
        return AnyCard(GetZoneCards(Bot, CardLocation.MonsterZone | CardLocation.Grave, true), card =>
        {
            return (card.IsCode(CardId.DDLamia) && !activate_DDLamia && CountCards(GetZoneCards(Bot, CardLocation.Onfield | CardLocation.Hand, true), scard => { return MatchesSet(scard, 0xaf, 0xae) && scard.Id != CardId.DDLamia; })
                > 0) || (card.IsCode(CardId.JetSynchron) && !activate_JetSynchron) && Bot.GetMonstersInMainZone().Count <= 3;
        });
    }

    private bool DefaultSummon()
    {
        if (Card.Level > 4) return false;
        if ((!link_summoned && Bot.HasInExtra(CardId.HeavymetalfoesElectrumite) && CountCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), it => it.HasType(CardType.Pendulum)) > 0
            && Card.HasType(CardType.Pendulum))
            || (IsCanSPSummonTunerLevel1() && ((Card.Level == 3 && Bot.HasInExtra(CardId.HeraldoftheArcLight)) || (
            Card.Level == 4 && Bot.HasInExtra(CardId.Denglong_FirstoftheYangZing)))) ||
            (Card.Id == CardId.SupremeKingDragonDarkwurm && !activate_SupremeKingDragonDarkwurm_2)
            || (Bot.HasInExtra(CardId.CrystronHalqifibrax) && Bot.HasInHandOrInGraveyard(CardId.DestrudotheLostDragon_Frisson) && !activate_DestrudotheLostDragon_Frisson))
        {
            summoned = true;
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    private bool OneforOneEffect()
    {
        AI.SelectCard(GetDisabledIds());
        AI.SelectNextCard(CardId.JetSynchron, CardId.LightoftheYangZing, CardId.DDLamia);
        return BeforeResult(ExecutorType.Activate);
    }
}
