namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool DDSavantKeplerSummon()
    {
        if (Bot.HasInDeck(CardId.DarkContractwiththGate))
        {
            summoned = true;
            return BeforeResult(ExecutorType.Summon);
        }
        return false;
    }

    //        private void DebugCards(string msg, IList<ClientCard> cards)
    //        {
    //#if DEBUG
    //            Logger.DebugWriteLine(cards.Count + msg);
    //            foreach (var card in cards)
    //            {
    //                if (card == null) continue;
    //                NamedCard namedCard = CardDatabase.Get(card.Id);
    //                if (namedCard == null) continue;
    //                Logger.DebugWriteLine(msg + namedCard.Name);
    //            }
    //#endif
    //        }
    private bool ServantofEndymionEffect_2()
    {
        if (Card.Location == CardLocation.SpellZone) return BeforeResult(ExecutorType.Activate);
        return false;
    }

    private bool IsSpsummonPMonster(ClientCard card)
    {
        return IsZefraScaleAbove(card) || IsZefraScaleBelow(card) || card.Id == CardId.SupremeKingGateZero || card.Id == CardId.ServantofEndymion;
    }

    private int GetSpellActivateCount()
    {
        int count = 0;
        if (!activate_DragonShrine && AnyCard(Bot.Hand, it => it.IsCode(CardId.DragonShrine)) &&
            (Bot.HasInDeck(CardId.FlameBeastoftheNekroz) || Bot.HasInDeck(CardId.DestrudotheLostDragon_Frisson) || Bot.HasInDeck(CardId.SupremeKingDragonDarkwurm))) ++count;
        if (!activate_SpellPowerMastery && AnyCard(Bot.Hand, it => it.IsCode(CardId.SpellPowerMastery))
            && (Bot.HasInDeck(CardId.TheMightyMasterofMagic) || Bot.HasInDeck(CardId.ServantofEndymion))) ++count;
        if (AnyCard(Bot.Hand, it => it.IsCode(CardId.DarkContractwiththGate))) ++count;
        if (!activate_ZefraProvidence && AnyCard(Bot.Hand, it => it.IsCode(CardId.ZefraProvidence)))
        {
            if (CountCards(Bot.Hand, it => it.IsCode(CardId.OracleofZefra)) <= 0 && !activate_OracleofZefra
                && Bot.HasInDeck(CardId.OracleofZefra))
            {
                count += 2;
            }
            else
            {
                ++count;
            }
        }
        if (!activate_OracleofZefra && AnyCard(Bot.Hand, it => it.IsCode(CardId.OracleofZefra))) ++count;
        if (AnyCard(Bot.Hand, it => it.IsCode(CardId.Terraforming)) && Bot.HasInDeck(CardId.OracleofZefra)) ++count;
        if (AnyCard(Bot.Hand, it => it.IsCode(CardId.FoolishBurial))) ++count;
        if (CountCards(Bot.Hand, it => it.HasType(CardType.Pendulum)) > 1 && Bot.SpellZone[0] == null &&
            Bot.SpellZone[4] == null) ++count;
        if (!summoned && Bot.HasInHand(CardId.DDSavantKepler) && Bot.HasInDeck(CardId.DarkContractwiththGate)) ++count;
        return count;
    }

    private bool ServantofEndymionEffect_3()
    {
        if (PendulumActivate())
        {
            return PendulumDefaultActivate() && BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool DarkContractwiththGateEffect()
    {
        if (SpellActivate())
        {
            return (Bot.HasInDeck(CardId.DDLamia) || HasInZone(Bot, CardLocation.PendulumZone, CardId.ServantofEndymion, true, true)) && BeforeResult(ExecutorType.Activate);
        }
        return BeforeResult(ExecutorType.Activate);
    }
}
