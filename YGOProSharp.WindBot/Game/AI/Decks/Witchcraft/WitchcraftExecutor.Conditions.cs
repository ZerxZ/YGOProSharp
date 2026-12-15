namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (Util.GetProblematicEnemyMonster() == null
            && Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode)) != null)
            return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon()
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw())
            return true;
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc)
    {
        if (CheckShouldNoMoreSpSummon()) return true;
        if (!CheckAtAdvantage() || !DefaultCheckWhetherEnemyCanDraw()) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;
        return false;
    }

    // check negated time count of id
    public int CheckCalledbytheGrave(int id) =>
        currentNegatingIdList.Contains(id) || DefaultCheckWhetherCardIdIsNegated(id) ? 1 : 0;

    // check enemy's dangerous card in grave
    public List<ClientCard> CheckDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
        (!onlyMonster || card.IsMonster()) && card.HasSetcode(0x11b)).ToList();
        return result;
    }

    /// <summary>
    /// Check count of discardable spells for witchcraft monsters.
    /// </summary>
    /// <param name="except">Card that prepared to use and can't discard.</param>
    public int CheckDiscardableSpellCount(ClientCard except = null)
    {
        int discardable_hands = 0;
        int count_witchcraftspell = Bot.Hand.GetMatchingCardsCount(card => (card.IsSpell() && (card.HasSetcode(Witchcraft_setcode)) && card != except));
        int count_remainhands = Bot.GetCardCountInDeck(new[] { CardId.MagiciansLeftHand, CardId.MagicianRightHand });
        int count_MagiciansRestage = Bot.Hand.GetMatchingCardsCount(card => card.Id == CardId.MagiciansRestage && card != except);
        int count_MetalfoesFusion = Bot.Hand.GetCardCount(CardId.MetalfoesFusion);
        int count_WitchcrafterBystreet = Bot.SpellZone.GetMatchingCardsCount(card => card.IsFaceup() && card.Id == CardId.WitchcrafterBystreet && !card.IsDisabled());
        if (count_MagiciansRestage > 0)
        {
            discardable_hands += (count_MagiciansRestage > count_remainhands ? count_remainhands : count_MagiciansRestage);
        }
        if (!ActivatedCards.Contains(CardId.WitchcrafterBystreet) && (count_WitchcrafterBystreet >= 2 || (count_WitchcrafterBystreet >= 1 && Duel.Phase > DuelPhase.Battle)))
        {
            discardable_hands += 1;
        }
        discardable_hands += count_witchcraftspell + count_MetalfoesFusion;
        return discardable_hands;
    }

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(TimeLord_setcode) && Duel.Phase == DuelPhase.Standby) return false;
        if (DefaultCheckWhetherCardIdIsNegated(lastcard.GetOriginCode())) return false;

        // MagiciansLeftHand / MagicianRightHand
        if (!MagicianRightHand_used && lastcard.IsSpell())
        {
            if (Bot.MonsterZone.GetFirstMatchingCard(c => c.HasRace(CardRace.SpellCaster) && c.IsFaceup()) != null
                && Bot.HasInSpellZone(CardId.MagicianRightHand, true))
            {
                return true;
            }
        }
        if (!MagiciansLeftHand_used && lastcard.IsTrap())
        {
            if (Bot.MonsterZone.GetFirstMatchingCard(c => c.HasRace(CardRace.SpellCaster) && c.IsFaceup()) != null
                && Bot.HasInSpellZone(CardId.MagiciansLeftHand, true))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Check problematic cards on enemy's field.
    /// </summary>
    /// <param name="canBeTarget">whether can be targeted</param>
    /// <param name="OnlyDanger">only check danger monsters</param>
    public ClientCard CheckProblematicCards(bool canBeTarget = false, bool OnlyDanger = false)
    {
        ClientCard card = Enemy.MonsterZone.GetFloodgate(canBeTarget);
        if (card != null)
            return card;

        card = Enemy.MonsterZone.GetDangerousMonster(canBeTarget);
        if (card != null
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
            return card;

        card = Enemy.MonsterZone.GetInvincibleMonster(canBeTarget);
        if (card != null
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
            return card;

        List<ClientCard> enemy_monsters = Enemy.MonsterZone.GetMatchingCards(c => c.IsFaceup()).ToList();
        enemy_monsters.Sort(CardContainer.CompareCardAttack);
        enemy_monsters.Reverse();
        foreach (ClientCard target in enemy_monsters)
        {
            if (target.HasType(CardType.Fusion) || target.HasType(CardType.Ritual) || target.HasType(CardType.Synchro) || target.HasType(CardType.Xyz) || (target.HasType(CardType.Link) && target.LinkCount >= 2))
            {
                if (!canBeTarget || !(target.IsShouldNotBeTarget() || target.IsShouldNotBeMonsterTarget())) return target;
            }
        }

        if (OnlyDanger) return null;

        int highest_self = Util.GetBestPower(Bot);
        if (!MadameVerreGainedATK && Bot.HasInMonstersZone(CardId.MadameVerre, true, false, true))
        {
            highest_self += CheckPlusAttackforMadameVerre();
        }
        return Util.GetProblematicEnemyCard(highest_self, canBeTarget);
    }

    /// <summary>
    /// Check how many spells can be recylced to hand.
    /// </summary>
    public int CheckRecyclableCount(bool tohand = false, bool ignore_monster = false)
    {
        if (!ignore_monster && Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode)) == null) return 0;
        int result = 0;
        List<int> spell_checklist = new List<int> { CardId.Holiday, CardId.Creation, CardId.Draping, CardId.Unveiling, CardId.Collaboration };
        if (!tohand)
        {
            spell_checklist.Add(CardId.WitchcrafterBystreet);
            spell_checklist.Add(CardId.Scroll);
        }
        foreach (int cardid in spell_checklist)
        {
            if (Bot.HasInGraveyard(cardid) && !ActivatedCards.Contains(cardid))
            {
                result++;
            }
        }
        return result;
    }

    /// <summary>
    /// 只按实际结算确认的列检查魔陷无效。
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool SpellNegatable(bool isCounter = false, ClientCard target = null)
    {
        target ??= Card;
        return target != null && (CheckCalledbytheGrave(target.GetOriginCode()) > 0 || SpellOrTrapWillBeNegated(target, isCounter));
    }

    /// <summary>
    /// 检查当前效果是否会被无效。
    /// </summary>
    public bool NegatedCheck(bool disablecheck = true)
    {
        if (Card.IsSpell() || Card.IsTrap())
        {
            if (SpellNegatable()) return true;
        }
        if (CheckCalledbytheGrave(Card.GetOriginCode()) > 0)
        {
            return true;
        }
        if (Card.IsMonster() && Card.Location == CardLocation.MonsterZone && Card.IsDefense())
        {
            if (Enemy.MonsterZone.GetFirstMatchingFaceupCard(card => card.Id == CardId.Numbe41BagooskatheTerriblyTiredTapir && card.IsDefense() && !card.IsDisabled()) != null
                || Bot.MonsterZone.GetFirstMatchingFaceupCard(card => card.Id == CardId.Numbe41BagooskatheTerriblyTiredTapir && card.IsDefense() && !card.IsDisabled()) != null)
            {
                return true;
            }
        }
        if (disablecheck)
        {
            return Card.IsDisabled();
        }
        return false;
    }
}
