namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private const int SetcodeTimeLord = 0x4a;
    private static readonly int[] IgnoreForNegation = [58699500, 20343502, 19403423];

    public bool AshBlossomActivate()
    {
        if (_throne.IsActive || CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard().IsCode(_CardId.MaxxC) && CheckAtAdvantage())
            return false;
        return DefaultAshBlossomAndJoyousSpring();
    }

    public bool MaxxCActivate() => !_throne.IsActive && !CheckWhetherNegated()
        && Duel.LastChainPlayer != 0 && DefaultMaxxC();

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;
        var target = FindImpermanenceTarget();
        if (target == null) return false;

        if (Card.Location == CardLocation.SpellZone)
        {
            int column = Array.IndexOf(Bot.SpellZone, Card, 0, 5);
            if (column >= 0) _impermanenceColumns.Add(column);
        }
        else if (Card.Location == CardLocation.Hand)
            SelectSTPlace(Card, avoidImpermanence: true);

        AI.SelectCard(target);
        return true;
    }

    private ClientCard FindImpermanenceTarget()
    {
        if (Duel.LastChainPlayer != 0)
        {
            var urgent = Enemy.GetMonsters().FirstOrDefault(c => c.IsMonsterShouldBeDisabledBeforeItUseEffect() && !c.IsDisabled());
            if (urgent != null) return urgent;
        }

        var last = Util.GetLastChainCard();
        if (Card.Location == CardLocation.SpellZone)
        {
            int column = Array.IndexOf(Bot.SpellZone, Card, 0, 5);
            var opposite = column >= 0 ? Enemy.SpellZone[4 - column] : null;
            bool blockColumn = opposite != null && (opposite == last ||
                (Duel.Player == 0 && Util.GetProblematicEnemySpell() != null && opposite.IsFloodgate()));
            if (blockColumn || Util.IsChainTarget(Card) || (last?.Controller == 1 && last.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                var target = GetProblematicEnemyMonster(canBeTarget: true);
                if (target != null) return target;
            }
        }

        return last is { Controller: 1, Location: CardLocation.MonsterZone }
            && !last.IsDisabled() && !last.IsShouldNotBeTarget() && !last.IsShouldNotBeSpellTrapTarget()
            ? last : null;
    }

    public bool CrossoutDesignatorActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated() || Duel.LastChainPlayer != 1) return false;
        var last = Util.GetLastChainCard();
        int code = NamedCard.IsAltartAlias(last.Id, last.Alias) ? last.Alias : last.Id;
        if (code == 0 || DefaultCheckWhetherCardIdIsNegated(code) || !Bot.HasInDeck(code)) return false;

        if (Card.Location != CardLocation.SpellZone) SelectSTPlace(avoidImpermanence: true);
        AI.SelectAnnounceID(code);
        _negateTargets.AddRange(Enemy.MonsterZone.Where(c => c != null && c.IsFaceup() && c.IsCode(code)));
        return true;
    }

    public bool CalledbytheGraveActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        var last = Util.GetLastChainCard();
        if (Duel.LastChainPlayer == 1 && last.IsCode(_CardId.MaxxC) && CheckAtAdvantage()) return false;

        var target = FindCalledByTarget(last);
        if (target == null) return false;
        if (Card.Location != CardLocation.SpellZone) SelectSTPlace(avoidImpermanence: true);
        AI.SelectCard(target);
        _removalTargets.Add(target);
        return true;
    }

    private ClientCard FindCalledByTarget(ClientCard last)
    {
        if (Duel.LastChainPlayer != 1) return GetDangerousCardinEnemyGrave(true).FirstOrDefault();

        if (last.IsMonster())
        {
            int code = last.GetOriginCode();
            if (code == 0 || DefaultCheckWhetherCardIdIsNegated(code)) return null;
            var matching = Enemy.Graveyard.GetFirstMatchingCard(c => c.IsMonster() && c.GetOriginCode() == code);
            if (matching != null) return matching;
        }

        var targeted = Enemy.Graveyard.FirstOrDefault(c => Duel.ChainTargets.Contains(c) && c.IsMonster());
        if (targeted != null || !Duel.ChainTargets.Contains(Card)) return targeted;
        var monsters = Enemy.Graveyard.GetMatchingCards(c => c.IsMonster()).ToList();
        monsters.Sort(CardContainer.CompareCardAttack);
        return monsters.LastOrDefault();
    }

    public bool SpellSetCheck()
    {
        if (Card.Id == CardId.FIENDSMITHS_PARADISE) return false;
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        if (Card.Id == CardId.ABOMINABLE_CHAMBER && Bot.HasInSpellZone(Card.Id)) return false;
        if (!Card.IsTrap() && !Card.HasType(CardType.QuickPlay)) return false;

        if (!Bot.HasInHand(_CardId.InfiniteImpermanence))
        {
            SelectSTPlace();
            return true;
        }

        // 为无限泡影预留对方表侧魔陷所在的列。
        List<int> reserved = [];
        int mask = 0;
        for (int i = 0; i < 5; i++)
        {
            if (Enemy.SpellZone[i]?.IsFaceup() != true || Bot.SpellZone[4 - i] != null) continue;
            reserved.Add(4 - i);
            mask |= 1 << (4 - i);
        }

        if (Card.IsCode(_CardId.InfiniteImpermanence))
            AI.SelectPlace(mask);
        else
            SelectSTPlace(Card, avoidList: reserved);
        return true;
    }

    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0)
    {
        bool isMonster = type == 0 && Card.IsMonster();
        isMonster |= ((int)type & (int)CardType.Monster) != 0;
        bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
        isSpellOrTrap |= (((int)type & (int)CardType.Spell) != 0) || (((int)type & (int)CardType.Trap) != 0);
        bool isCounter = ((int)type & (int)CardType.Counter) != 0;
        if (isSpellOrTrap && toFieldCheck && CheckSpellWillBeNegate(isCounter))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense())
            {
                if (DefaultCheckWhetherNumber41IsActive()) return true;
            }
            if (Enemy.HasInSpellZone(CardId.SkillDrain, true)) return true;
        }
        if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
        return false;
    }

    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
    {
        card ??= Card;
        List<int> available = [];
        for (int seq = 0; seq < 5; ++seq)
        {
            if (Bot.SpellZone[seq] != null || avoidList?.Contains(seq) == true) continue;
            if (avoidImpermanence && card?.Location == CardLocation.Hand && _impermanenceColumns.Contains(seq)) continue;
            available.Add(seq);
        }

        Util.ShuffleListInPlace(available);
        if (avoidImpermanence && Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled()))
        {
            foreach (int seq in available)
            {
                if (Enemy.SpellZone[4 - seq]?.IsFacedown() == true) continue;
                AI.SelectPlace(1 << seq);
                return;
            }
        }
        AI.SelectPlace(available.Count == 0 ? 0 : 1 << available[0]);
    }

    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
    {
        if (target == null) target = Card;
        if (target.Location != CardLocation.SpellZone && target.Location != CardLocation.Hand) return false;

        if (Enemy.HasInMonstersZone(CardId.NaturalExterio, true) && !isCounter) return true;
        if (target.IsSpell())
        {
            if (Enemy.HasInMonstersZone(CardId.NaturalBeast, true)) return true;
            if (Enemy.HasInSpellZone(CardId.ImperialOrder, true) || Bot.HasInSpellZone(CardId.ImperialOrder, true)) return true;
            if (Enemy.HasInMonstersZone(CardId.SwordsmanLV7, true) || Bot.HasInMonstersZone(CardId.SwordsmanLV7, true)) return true;
        }
        if (target.IsTrap() && (Enemy.HasInSpellZone(CardId.RoyalDecree, true) || Bot.HasInSpellZone(CardId.RoyalDecree, true))) return true;
        if (target.Location == CardLocation.SpellZone && (target.IsSpell() || target.IsTrap()))
        {
            int column = Array.IndexOf(Bot.SpellZone, target, 0, 5);
            return column >= 0 && _impermanenceColumns.Contains(column);
        }
        return false;
    }

    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (IgnoreForNegation.Contains(lastcard.Id)) return false;
        if (DefaultCheckWhetherCardIsNegated(lastcard)) return false;
        if (Duel.Turn == 1 && lastcard.IsCode(_CardId.MaxxC)) return false;

        return true;
    }
}
