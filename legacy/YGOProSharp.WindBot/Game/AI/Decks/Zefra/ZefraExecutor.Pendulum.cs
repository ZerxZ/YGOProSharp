namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool ZefraProvidenceEffect()
    {
        if (ActivateDescription == 96)
        {
            if (should_destory)
            {
                should_destory = false;
                return false;
            }
            return BeforeResult(ExecutorType.Activate);
        }
        else
        {
            activate_ZefraProvidence = true;
            return BeforeResult(ExecutorType.Activate);
        }

    }

    private bool DefaultPActivate()
    {
        if (PendulumActivate() && MatchesCode(Card, CardId.Zefraxi_TreasureoftheYangZing, CardId.SecretoftheYangZing))
        {
            return Bot.HasInHandOrInSpellZone(CardId.NinePillarsofYangZing) && CountCards(GetZoneCards(Bot, CardLocation.SpellZone,
                true), card => { return MatchesCode(Card, CardId.Zefraxi_TreasureoftheYangZing, CardId.SecretoftheYangZing); }) <= 0 && BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool IsActivateBlackwing_ZephyrostheElite()
    {
        return (Blackwing_ZephyrostheElite_activate || HeavymetalfoesElectrumite_activate) && GetZoneCards(Bot, CardLocation.PendulumZone, true).Count <= 0;
    }

    private bool PendulumDefaultActivate()
    {
        return IsActivateBlackwing_ZephyrostheElite() || (checkPActivate() && IsActivateScale());
    }

    private bool ServantofEndymionEffect()
    {
        if (PendulumActivate())
        {
            if (IsActivateBlackwing_ZephyrostheElite()) return BeforeResult(ExecutorType.Activate);
            if ((!Bot.HasInDeck(CardId.TheMightyMasterofMagic) && !Bot.HasInDeck(CardId.MythicalBeastJackalKing)) || GetSpellActivateCount() < 2) return false;
            return BeforeResult(ExecutorType.Activate);
        }
        else if (Card.Location == CardLocation.SpellZone)
        {
            if (HasInZone(Bot, CardLocation.Hand | CardLocation.PendulumZone, CardId.Zefraath, true))
            {
                return AnyCard(Bot.Hand, IsSpsummonPMonster) && BeforeResult(ExecutorType.Activate);
            }
            return BeforeResult(ExecutorType.Activate);
        }
        else if (Card.Location == CardLocation.MonsterZone) return BeforeResult(ExecutorType.Activate);
        else return false;
    }

    private bool IsZefraScaleAbove(ClientCard card)
    {
        return MatchesCode(card, CardId.StellarknightZefraxciton, CardId.SecretoftheYangZing, CardId.FlameBeastoftheNekroz, CardId.ShaddollZefracore);
    }

    private bool IsZefraScaleBelow(ClientCard card)
    {
        return MatchesCode(card, CardId.RitualBeastTamerZeframpilica, CardId.Zefraxi_TreasureoftheYangZing, CardId.SatellarknightZefrathuban);
    }

    private bool TerraformingEffect()
    {
        return Bot.HasInHand(CardId.OracleofZefra) && BeforeResult(ExecutorType.Activate);
    }

    private bool DDSavantKeplerEffect()
    {
        if (PendulumActivate()) return false;
        return BeforeResult(ExecutorType.Activate);
    }

    private bool FoolishBurialEffect()
    {
        return BeforeResult(ExecutorType.Activate);
    }

    private bool ZefraathEffect()
    {
        if (PendulumActivate()) return !activate_p_Zefraath || IsActivateBlackwing_ZephyrostheElite();
        if (Card.Location == CardLocation.SpellZone)
        {
            activate_p_Zefraath = true;
            return BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool RitualBeastTamerZeframpilicaEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }

    private bool TheMightyMasterofMagicEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        else if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.LastChainPlayer == 0) return false;
            AI.SelectCard(CardId.ServantofEndymion, CardId.TheMightyMasterofMagic);
            return BeforeResult(ExecutorType.Activate);
        }
        else
        {
            return BeforeResult(ExecutorType.Activate);
        }
    }

    private bool checkPActivate()
    {
        if (p_summoned) return false;
        if (HasInZone(Bot, CardLocation.PendulumZone, CardId.Zefraath, true)) return true;
        if (Bot.HasInHand(CardId.Zefraath) && (Bot.SpellZone[0] != null || Bot.SpellZone[4] != null)) return false;
        if (Bot.SpellZone[0] == null && Bot.SpellZone[4] == null)
        {
            if (!Bot.HasInHand(CardId.Zefraath) && !AnyCard(Bot.Hand, card =>
            {
                return IsSpsummonPMonster(card) &&
(Card.LScale >= 5 ? card.LScale < 5 : card.LScale > 5) && GetPSpSummonMonster(Bot, card, Card)?.Count > 0;
            })) return false;
        }
        else
        {
            if (GetPSpSummonMonster(Bot, Bot.SpellZone[0], Card)?.Count <= 0 && GetPSpSummonMonster(Bot, Bot.SpellZone[4], Card)?.Count <= 0) return false;
        }

        return true;
    }

    private bool SecretoftheYangZingEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        activate_SecretoftheYangZing = true;
        return BeforeResult(ExecutorType.Activate);
    }

    private bool SatellarknightZefrathubanEffect()
    {

        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool BorreloadSavageDragonEffect_2()
    {
        if (Duel.LastChainPlayer == 1)
        {
            ClientCard card = Util.GetLastChainCard();
            return card != null && !card.HasType(CardType.Continuous | CardType.Field) && card.HasType(CardType.Spell | CardType.Trap) && BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool Zefraxi_TreasureoftheYangZingEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }

    private bool OracleofZefraEffect()
    {
        activate_OracleofZefra = true;
        return BeforeResult(ExecutorType.Activate);

    }

    private bool FlameBeastoftheNekrozEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        else
        {
            return BeforeResult(ExecutorType.Activate);
        }

    }

    private bool AstrographSorcererEffect()
    {
        if (PendulumActivate()) return false;
        return BeforeResult(ExecutorType.Activate);
    }

    private bool StellarknightZefraxcitonEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        else
        {
            return BeforeResult(ExecutorType.Activate);
        }
    }

    private bool ShaddollZefracoreEffect()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        else
        {
            return BeforeResult(ExecutorType.Activate);
        }
    }

    private bool Psummon()
    {
        //if (ActivateDescription == P_SPSUMMON_DESC)
        if (Card.Location == CardLocation.SpellZone)
        {
            p_summoned = true;
            return true;
        }
        return false;
    }

    private bool PendulumActivate()
    {
        return IsPendulumActivation(ActivateDescription, Card);
    }

    private bool IsActivateScale()
    {
        return CanActivateScale(Bot, Card);
    }

    private bool SpellActivate()
    {
        return IsSpellActivation(Card);
    }

    private bool SupremeKingGateZeroEffect()
    {
        if (PendulumActivate()) return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        return false;
    }

    private bool MythicalBeastJackalKingEffect()
    {
        if (PendulumActivate()) return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        return BeforeResult(ExecutorType.Activate);
    }
}
