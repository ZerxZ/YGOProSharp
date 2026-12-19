namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Clever enough.
    /// </summary>
    protected bool DefaultDimensionalBarrier()
    {
        const int RITUAL = 0;
        const int FUSION = 1;
        const int SYNCHRO = 2;
        const int XYZ = 3;
        const int PENDULUM = 4;
        if (Duel.Player != 0)
        {
            List<ClientCard> monsters = Enemy.GetMonsters();
            HashSet<int> levels = new HashSet<int>();
            bool sameLevel = false;
            bool tuner = false;
            bool nontuner = false;
            foreach (ClientCard monster in monsters)
            {
                if (!monster.HasType(CardType.Xyz | CardType.Link))
                {
                    if (monster.HasType(CardType.Tuner)) tuner = true;
                    else nontuner = true;
                    if (!monster.HasType(CardType.Token) && monster.Level > 0 && !levels.Add(monster.Level))
                        sameLevel = true;
                }

                if (monster.IsOneForXyz())
                {
                    AI.SelectOption(XYZ);
                    return true;
                }
            }
            if (tuner && nontuner)
            {
                AI.SelectOption(SYNCHRO);
                return true;
            }
            if (sameLevel)
            {
                AI.SelectOption(XYZ);
                return true;
            }
            ClientCard l = Enemy.SpellZone[6];
            ClientCard r = Enemy.SpellZone[7];
            if (l != null && r != null && l.LScale != r.RScale)
            {
                AI.SelectOption(PENDULUM);
                return true;
            }
        }
        ClientCard lastchaincard = Util.GetLastChainCard();
        if (Duel.LastChainPlayer == 1 && lastchaincard != null && !lastchaincard.IsDisabled()
            && (lastchaincard.HasType(CardType.Spell | CardType.Trap) || lastchaincard.Location == CardLocation.MonsterZone))
        {
            if (lastchaincard.HasType(CardType.Ritual))
            {
                AI.SelectOption(RITUAL);
                return true;
            }
            if (lastchaincard.HasType(CardType.Fusion))
            {
                AI.SelectOption(FUSION);
                return true;
            }
            if (lastchaincard.HasType(CardType.Synchro))
            {
                AI.SelectOption(SYNCHRO);
                return true;
            }
            if (lastchaincard.HasType(CardType.Xyz))
            {
                AI.SelectOption(XYZ);
                return true;
            }
            if (lastchaincard.IsFusionSpell())
            {
                AI.SelectOption(FUSION);
                return true;
            }
        }
        if (Util.IsChainTarget(Card))
        {
            AI.SelectOption(XYZ);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Clever enough
    /// </summary>
    protected bool DefaultInterruptedKaijuSlumber()
    {
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(
                _CardId.GamecieltheSeaTurtleKaiju,
                _CardId.KumongoustheStickyStringKaiju,
                _CardId.GadarlatheMysteryDustKaiju,
                _CardId.RadiantheMultidimensionalKaiju,
                _CardId.DogorantheMadFlameKaiju,
                _CardId.ThunderKingtheLightningstrikeKaiju,
                _CardId.JizukirutheStarDestroyingKaiju
                );
            return true;
        }

        if (DefaultDarkHole())
        {
            AI.SelectCard(
                _CardId.JizukirutheStarDestroyingKaiju,
                _CardId.ThunderKingtheLightningstrikeKaiju,
                _CardId.DogorantheMadFlameKaiju,
                _CardId.RadiantheMultidimensionalKaiju,
                _CardId.GadarlatheMysteryDustKaiju,
                _CardId.KumongoustheStickyStringKaiju,
                _CardId.GamecieltheSeaTurtleKaiju
                );
            AI.SelectNextCard(
                _CardId.SuperAntiKaijuWarMachineMechaDogoran,
                _CardId.GamecieltheSeaTurtleKaiju,
                _CardId.KumongoustheStickyStringKaiju,
                _CardId.GadarlatheMysteryDustKaiju,
                _CardId.RadiantheMultidimensionalKaiju,
                _CardId.DogorantheMadFlameKaiju,
                _CardId.ThunderKingtheLightningstrikeKaiju
                );
            return true;
        }

        return false;
    }

    /// <summary>
    /// Clever enough.
    /// </summary>
    protected bool DefaultKaijuSpsummon()
    {
        IList<int> kaijus = new[] {
            _CardId.JizukirutheStarDestroyingKaiju,
            _CardId.GadarlatheMysteryDustKaiju,
            _CardId.GamecieltheSeaTurtleKaiju,
            _CardId.RadiantheMultidimensionalKaiju,
            _CardId.KumongoustheStickyStringKaiju,
            _CardId.ThunderKingtheLightningstrikeKaiju,
            _CardId.DogorantheMadFlameKaiju,
            _CardId.SuperAntiKaijuWarMachineMechaDogoran
        };
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster.IsCode(kaijus))
                return Card.GetDefensePower() > monster.GetDefensePower();
        }
        ClientCard card = Enemy.MonsterZone.GetFloodgate();
        if (card != null)
        {
            AI.SelectCard(card);
            return true;
        }
        card = Enemy.MonsterZone.GetDangerousMonster();
        if (card != null)
        {
            AI.SelectCard(card);
            return true;
        }
        card = Util.GetOneEnemyBetterThanValue(Card.GetDefensePower());
        if (card != null)
        {
            AI.SelectCard(card);
            return true;
        }
        return false;
    }
}
