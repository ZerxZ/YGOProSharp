namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool IsLightOrDark(ClientCard card)
    {
        if (card == null) return false;
        return card.HasAttribute(CardAttribute.Light | CardAttribute.Dark);
    }

    public bool IsChaosAngelTunerSlot(ClientCard card)
    {
        return card != null && (card.IsTuner() || IsLightOrDark(card));
    }

    public bool IsChaosAngelNonTunerLd(ClientCard card)
    {
        return card != null && !card.IsTuner() && IsLightOrDark(card);
    }

    public bool ChaosAngelPairOk(ClientCard a, ClientCard b)
    {
        if (a == null || b == null || a == b) return false;
        if (a.Level + b.Level != 10) return false;
        return (IsChaosAngelTunerSlot(a) && IsChaosAngelNonTunerLd(b))
            || (IsChaosAngelTunerSlot(b) && IsChaosAngelNonTunerLd(a));
    }

    public List<ClientCard> GetChaosAngelMaterialPool(bool allowFaLine)
    {
        List<ClientCard> monsters = Bot.GetMonsters().Where(c => c != null && c.IsFaceup()).ToList();
        monsters = monsters.Where(c => !c.IsCode(CardId.CrystalWing, CardId.BaronneDeFleur, CardId.White10)).ToList();
        if (ShouldKeepAssaultBlackwingForBattle())
            monsters = monsters.Where(c => !c.IsCode(CardId.AssaultBlackwing) || c.IsDisabled()).ToList();
        if (!allowFaLine)
            monsters = monsters.Where(c => !c.IsCode(CardId.FormulaAthleteLightning)).ToList();
        else
            monsters = monsters.Where(c => !c.IsCode(CardId.FormulaAthleteLightning) || c.Level == 5).ToList();
        return monsters;
    }

    /// <summary>
    /// Chaos Angel: 10-star. Tuner slot is a tuner or Light/Dark; extra materials are Light/Dark non-tuners.
    /// Prefer Yellow+Medius, then other non-FA pairs, then Librarian+FA at 5 (after ④).
    /// </summary>
    public List<ClientCard> FindChaosAngelMaterials(bool allowFaLine)
    {
        List<ClientCard> monsters = GetChaosAngelMaterialPool(allowFaLine);
        ClientCard yellow = monsters.FirstOrDefault(c => c.IsCode(CardId.ElvenotesYellow));
        ClientCard medius = monsters.FirstOrDefault(c => c.IsCode(CardId.MediusTheInnocent));
        if (ChaosAngelPairOk(yellow, medius))
            return new List<ClientCard> { yellow, medius };

        for (int i = 0; i < monsters.Count; ++i)
        {
            for (int j = i + 1; j < monsters.Count; ++j)
            {
                if (monsters[i].IsCode(CardId.FormulaAthleteLightning) || monsters[j].IsCode(CardId.FormulaAthleteLightning))
                    continue;
                if (ChaosAngelPairOk(monsters[i], monsters[j]))
                    return new List<ClientCard> { monsters[i], monsters[j] };
            }
        }

        if (allowFaLine)
        {
            ClientCard librarian = monsters.FirstOrDefault(c => c.IsCode(CardId.SuperLibrarian));
            ClientCard fa = monsters.FirstOrDefault(c => c.IsCode(CardId.FormulaAthleteLightning) && c.Level == 5);
            if (ChaosAngelPairOk(librarian, fa))
                return new List<ClientCard> { librarian, fa };
        }

        for (int i = 0; i < monsters.Count; ++i)
        {
            for (int j = i + 1; j < monsters.Count; ++j)
            {
                for (int k = j + 1; k < monsters.Count; ++k)
                {
                    ClientCard a = monsters[i];
                    ClientCard b = monsters[j];
                    ClientCard c = monsters[k];
                    if (a.Level + b.Level + c.Level != 10) continue;
                    if (!allowFaLine && (a.IsCode(CardId.FormulaAthleteLightning)
                        || b.IsCode(CardId.FormulaAthleteLightning) || c.IsCode(CardId.FormulaAthleteLightning)))
                        continue;
                    bool ok = (IsChaosAngelTunerSlot(a) && IsChaosAngelNonTunerLd(b) && IsChaosAngelNonTunerLd(c))
                        || (IsChaosAngelTunerSlot(b) && IsChaosAngelNonTunerLd(a) && IsChaosAngelNonTunerLd(c))
                        || (IsChaosAngelTunerSlot(c) && IsChaosAngelNonTunerLd(a) && IsChaosAngelNonTunerLd(b));
                    if (ok)
                        return new List<ClientCard> { a, b, c };
                }
            }
        }
        return null;
    }

    public bool EnemyHasChaosAngelBanishTarget()
    {
        if (BanishRedirectPrevented()) return false;
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card == null || card.HasType(CardType.Token)) continue;
            if (CheckCanBeTargeted(card, true, CardType.Monster))
                return true;
        }
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card == null) continue;
            if (CheckCanBeTargeted(card, true, CardType.Monster))
                return true;
        }
        return false;
    }

    public bool ShouldSummonChaosAngel()
    {
        if (!Bot.HasInExtra(CardId.ChaosAngel)) return false;
        bool banish = EnemyHasChaosAngelBanishTarget();
        List<ClientCard> mats = FindChaosAngelMaterials(banish);
        if (mats == null) return false;
        if (CanMakeWhite10Synchro() && !ShouldRerouteChickenSixUnderBanish()) return false;
        if (banish) return true;
        if (CanSynchroLevel(10)) return false;
        // No banish: only convert if the materials are weaker than Chaos Angel, or already Main 2.
        if (Duel.Phase == DuelPhase.Main2) return true;
        int atk = 0;
        foreach (ClientCard mat in mats)
        {
            if (mat != null)
                atk += mat.Attack;
        }
        return atk < 3500;
    }

    public bool NeedCenterCard(int cardId)
    {
        return cardId == CardId.ElvenotesRed || cardId == CardId.ElvenotesBlue || cardId == CardId.ElvenotesYellow
            || cardId == CardId.White7 || cardId == CardId.White10;
    }

    public int CountHandNegates()
    {
        int count = 0;
        count += Bot.Hand.Count(c => c != null && c.IsCode(_CardId.MaxxC));
        count += Bot.Hand.Count(c => c != null && c.IsCode(_CardId.AshBlossom));
        count += Bot.Hand.Count(c => c != null && c.IsCode(_CardId.LockBird));
        count += Bot.Hand.Count(c => c != null && c.IsCode(_CardId.EffectVeiler));
        return count;
    }

    public bool CheckThousandSpearGoingFirstLine()
    {
        // Librarian still live + 4 cards: ① has discard fodder after Accel draws.
        if (Bot.Hand.Count >= 4
            && Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.SuperLibrarian) && !c.IsDisabled()))
            return true;
        if (CountHandNegates() < 2) return false;
        if (!(Bot.HasInSpellZone(CardId.RedField, true, true) || Bot.HasInHand(CardId.RedField) || Bot.HasInDeck(CardId.RedField)
            || Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.ElvenotesYellow))))
            return false;
        return true;
    }

    /// <summary>
    /// Going-second ① needs a card worth banishing: extra (including Link-1), face-up monsters,
    /// face-up Continuous/Equip/Field/Pendulum S/T (not a resolving Normal Spell), GY count ≥ 2,
    /// or the existing danger / problematic lists.
    /// </summary>
    public bool EnemyHasThousandSpearBanishWorth()
    {
        if (Enemy.Graveyard.Count >= 2) return true;
        if (GetDangerousCardinEnemyGrave(false).Count > 0) return true;
        if (GetProblematicEnemyCardList(false, false, 0).Count > 0) return true;
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card == null) continue;
            if (card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz | CardType.Link))
                return true;
            if (card.IsFaceup())
                return true;
        }
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card == null || !card.IsFaceup()) continue;
            if (card.HasType(CardType.Continuous | CardType.Equip | CardType.Field | CardType.Pendulum))
                return true;
        }
        return false;
    }

    public bool CheckThousandSpearGoingSecondLine()
    {
        // Going-second line exists to fire ①. Empty hand cannot pay the discard cost.
        if (!Bot.Hand.Any(c => c != null))
            return false;
        int banisable = 0;
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card != null) banisable++;
        }
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card != null) banisable++;
        }
        banisable += Enemy.Graveyard.Count;
        if (banisable < 2) return false;
        return EnemyHasThousandSpearBanishWorth();
    }
}
