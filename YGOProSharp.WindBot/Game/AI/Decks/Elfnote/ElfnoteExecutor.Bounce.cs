namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Face-up Continuous / Equip / Field S/T can return to hand.
    /// Skip pendulum, disabled, and cards already marked to negate this chain.
    /// Normal Spells (and similar one-use cards) cannot, even while activating.
    /// </summary>
    public bool CanYellowBounceToHand(ClientCard card)
    {
        if (card == null || !card.IsFaceup()) return false;
        if (card.IsDisabled()) return false;
        if (card.HasType(CardType.Pendulum)) return false;
        if (!card.IsSpell() && !card.IsTrap()) return false;
        return card.HasType(CardType.Continuous | CardType.Equip | CardType.Field);
    }

    public bool EnemyHasYellowBounceTarget()
    {
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (CanYellowBounceToHand(card) && !IsAlreadyMarkedNegate(card))
                return true;
        }
        return false;
    }

    public int RedBounceStat(ClientCard card)
    {
        if (card == null) return 0;
        int atk = card.Attack;
        int def = card.GetDefensePower();
        if (atk > def) return atk;
        return def;
    }

    public List<ClientCard> GetRedBounceableMonsters()
    {
        List<ClientCard> result = new List<ClientCard>();
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card == null || !card.IsFaceup()) continue;
            if (card.Level < 1 || card.Level > 6) continue;
            if (IsAlreadyMarkedNegate(card)) continue;
            result.Add(card);
        }
        return result;
    }

    /// <summary>
    /// True if bouncing this body leaves the opponent without both a tuner and a non-tuner.
    /// </summary>
    public bool RedBounceBreaksSynchroPair(ClientCard bounce)
    {
        if (bounce == null) return false;
        bool hadTuner = false;
        bool hadNonTuner = false;
        bool tunerLeft = false;
        bool nonTunerLeft = false;
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card == null || !card.IsFaceup()) continue;
            bool tuner = card.IsTuner();
            if (tuner) hadTuner = true;
            else hadNonTuner = true;
            if (card == bounce) continue;
            if (tuner) tunerLeft = true;
            else nonTunerLeft = true;
        }
        return hadTuner && hadNonTuner && !(tunerLeft && nonTunerLeft);
    }

    public bool ShouldActivateRedSwap()
    {
        List<ClientCard> bounceable = GetRedBounceableMonsters();
        if (bounceable.Count == 0) return false;
        if ((Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby)
            && GetProblematicEnemyMonster() == null
            && !DefaultOnBecomeTarget())
            return false;

        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, CardType.Monster);
        foreach (ClientCard card in bounceable)
        {
            if (problems.Contains(card))
                return true;
        }

        foreach (ClientCard a in bounceable)
        {
            foreach (ClientCard b in bounceable)
            {
                if (a != b && a.Level == b.Level)
                    return true;
            }
        }

        foreach (ClientCard card in bounceable)
        {
            if (RedBounceBreaksSynchroPair(card))
                return true;
        }

        bool hasLink = Enemy.GetMonsters().Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Link));
        if (hasLink)
            return true;

        if (DefaultOnBecomeTarget())
            return true;
        return false;
    }

    public IList<ClientCard> SelectRedBounceTarget(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> bounceable = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card == null || card.Controller != 1) continue;
            if (!card.IsFaceup() || card.Level < 1 || card.Level > 6) continue;
            if (IsAlreadyMarkedNegate(card)) continue;
            bounceable.Add(card);
        }

        List<ClientCard> ranked = new List<ClientCard>();
        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, CardType.Monster);
        foreach (ClientCard card in problems)
        {
            if (bounceable.Contains(card) && !ranked.Contains(card))
                ranked.Add(card);
        }

        List<ClientCard> breakers = new List<ClientCard>();
        foreach (ClientCard card in bounceable)
        {
            if (RedBounceBreaksSynchroPair(card) && !ranked.Contains(card))
                breakers.Add(card);
        }
        bool canBreakTuner = false;
        bool canBreakNonTuner = false;
        foreach (ClientCard card in breakers)
        {
            if (card.IsTuner()) canBreakTuner = true;
            else canBreakNonTuner = true;
        }
        if (canBreakTuner && canBreakNonTuner)
        {
            foreach (ClientCard card in breakers)
            {
                if (card.IsTuner() && !ranked.Contains(card))
                    ranked.Add(card);
            }
        }
        foreach (ClientCard card in breakers)
        {
            if (!ranked.Contains(card))
                ranked.Add(card);
        }

        List<ClientCard> sameLevel = new List<ClientCard>();
        foreach (ClientCard card in bounceable)
        {
            if (ranked.Contains(card)) continue;
            int count = 0;
            foreach (ClientCard other in bounceable)
            {
                if (other.Level == card.Level) count++;
            }
            if (count >= 2)
                sameLevel.Add(card);
        }
        sameLevel = sameLevel.OrderByDescending(c => RedBounceStat(c)).ToList();
        foreach (ClientCard card in sameLevel)
        {
            if (!ranked.Contains(card))
                ranked.Add(card);
        }

        List<ClientCard> rest = bounceable.Where(c => !ranked.Contains(c))
            .OrderByDescending(c => RedBounceStat(c)).ToList();
        ranked.AddRange(rest);

        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
        {
            string bounceStr = "";
            foreach (ClientCard card in bounceable)
            {
                bounceStr += " " + CardStr(card) + " lv=" + card.Level
                    + " stat=" + RedBounceStat(card)
                    + " problem=" + problems.Contains(card);
            }
            ElfnoteLog("Red bounce pick=" + CardStr(ranked[0]) + " bounceable=" + bounceStr);
        }
        return Util.CheckSelectCount(ranked, cards, min, max);
    }
}
