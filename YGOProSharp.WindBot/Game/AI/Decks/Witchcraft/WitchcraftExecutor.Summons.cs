namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    /// <summary>
    /// Summon Witchcraft for special summoning from deck.
    /// </summary>
    public bool WitchcraftSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand)) return false;
        if (UseSSEffect.Contains(Card.Id)) return false;
        int count_spell = Bot.Hand.GetMatchingCardsCount(card => (card.IsSpell()));
        int count_target = Bot.GetCardCountInDeck(new[] { CardId.MadameVerre, CardId.Haine, CardId.GolemAruru });
        if (count_spell > 0 && count_target > 0)
        {
            summoned = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Summon Witchcraft for recycling spells
    /// </summary>
    public bool WitchcraftSummonForRecycle()
    {
        if (!Card.HasSetcode(Witchcraft_setcode) || Card.Level > 4)
        {
            return false;
        }
        if (CheckRecyclableCount(false, true) > 0 && Bot.MonsterZone.GetFirstMatchingFaceupCard(card => card.HasSetcode(Witchcraft_setcode)) == null)
        {
            summoned = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Check whether summon monster for link summon.
    /// </summary>
    public bool SummonForLink()
    {
        // reject advance summon
        if (Card.Level >= 5) return false;
        summoned = true;

        if (Card.HasType(CardType.Effect) && BorrelswordDragonSummonCheck(Card).Count >= 3)
        {
            Logger.DebugWriteLine("Summon for BorrelswordDragon.");
            List<ClientCard> list = BorrelswordDragonSummonCheck(Card);
            foreach (ClientCard c in list)
            {
                Logger.DebugWriteLine(c.Name ?? "???");
            }
            return true;
        }
        if (KnightmareUnicornSummonCheck(Card).Count >= 2)
        {
            Logger.DebugWriteLine("Summon for KnightmareUnicorn.");
            return true;
        }
        if (KnightmarePhoenixSummonCheck(Card).Count >= 2)
        {
            Logger.DebugWriteLine("Summon for KnightmarePhoenix.");
            return true;
        }
        if (RelinquishedAnimaSummonCheck(Card) != -1)
        {
            Logger.DebugWriteLine("Summon for RelinquishedAnima.");
            return true;
        }
        if (SalamangreatAlmirajSummonCheck(Card))
        {
            Logger.DebugWriteLine("Summon for SalamangreatAlmiraj.");
            return true;
        }

        summoned = false;
        return false;
    }

    /// <summary>
    /// Special Witchcraft from deck for all monsters, except spells/traps.
    /// </summary>
    /// <param name="level">max level can be special summoned.</param>
    public bool DeckSSWitchcraft()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (Duel.LastChainPlayer == 0) return false;
        if (NegatedCheck(false)) return false;
        if (Duel.Player == 0 && !FirstCheckSS.Contains(Card.Id))
        {
            // activate when ask twice
            FirstCheckSS.Add(Card.Id);
            return false;
        }

        int costs = CheckDiscardableSpellCount();
        if (costs == 0 && Bot.MonsterZone.GetFirstMatchingCard(c => c.HasSetcode(Witchcraft_setcode) && c.Level >= 6) != null)
            return false;

        bool needVerre = NeedsVerreBoost();
        bool stopDeckSummons = CheckShouldNoMoreSpSummon(CardLocation.Deck);
        int starter = 0;
        if (!stopDeckSummons && !needVerre && costs >= 2 && Duel.Player == 0)
            starter = SmallWitchcrafters.FirstOrDefault(id => !UseSSEffect.Contains(id) && Card.Id != id && Bot.HasInDeck(id)
                && Bot.MonsterZone.GetFirstMatchingCard(c => c.Id == id && c.IsFaceup()) == null);

        if (starter == 0)
        {
            // 仅限制从卡组特召时停手。增殖的 G 已适用时保留一次直接拉上级的选择。
            if (stopDeckSummons && !CheckShouldNoMoreSpSummon()) return false;
            bool attack = Util.GetOneEnemyBetterThanValue(Card.Attack) == null;
            if ((attack ^ Card.IsDefense()) && Duel.Player == 1) return false;
            if (!Bot.HasInDeck(CardId.Haine, CardId.MadameVerre, CardId.GolemAruru)) return false;
        }

        SelectDiscardSpell();
        if (starter != 0) AI.SelectNextCard(starter);
        else AI.SelectNextCard(WitchcrafterFinisherOrder(needVerre));
        UseSSEffect.Add(Card.Id);
        return true;
    }

    private static readonly int[] SmallWitchcrafters = [CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie];

    private int[] WitchcrafterFinisherOrder(bool needVerre) =>
        Bot.HasInMonstersZone(CardId.Haine) || (needVerre && !Bot.HasInMonstersZone(CardId.MadameVerre, true))
            ? [CardId.MadameVerre, CardId.Haine, CardId.GolemAruru]
            : [CardId.Haine, CardId.MadameVerre, CardId.GolemAruru];

    private bool NeedsVerreBoost()
    {
        int boost = CheckPlusAttackforMadameVerre(true, false, true);
        int best = Util.GetBestAttack(Bot);
        if (Bot.HasInDeck(CardId.Haine) && best < 2400) best = 2400;
        return Util.GetOneEnemyBetterThanValue(best) != null && Util.GetOneEnemyBetterThanValue(best + boost) == null
            && Util.GetOneEnemyBetterThanValue(best + boost - 1000) != null;
    }

    // recycle witchcraft spells in grave
    public bool WitchcraftRecycle()
    {
        if (Card.IsSpell() && Card.HasSetcode(Witchcraft_setcode) && Card.Location == CardLocation.Grave)
        {
            ActivatedCards.Add(Card.Id);
            if (Card.HasType(CardType.Continuous))
            {
                SelectSTPlace(Card);
            }
            return true;
        }
        return false;
    }
}
