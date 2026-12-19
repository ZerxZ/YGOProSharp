namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool GalateaSummonFirst()
    {
        // only summon with Mermaid and Orcust Knightmare
        IList<ClientCard> mats = Bot.MonsterZone.GetMatchingCards(card => card.IsCode(CardId.KnightmareMermaid, CardId.OrcustKnightmare));
        if (mats.Count >= 2)
        {
            AI.SelectMaterials(mats);
            return true;
        }
        return false;
    }

    private bool OrcustKnightmareEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (!HarpHorrorUsed && !Bot.HasInGraveyard(CardId.OrcustHarpHorror) && Bot.HasInDeck(CardId.OrcustHarpHorror))
        {
            AI.SelectCard(Util.GetBestBotMonster());
            AI.SelectNextCard(CardId.OrcustHarpHorror);
            return true;
        }
        else if (!Bot.HasInGraveyard(CardId.WorldLegacyWorldWand) && Bot.HasInDeck(CardId.WorldLegacyWorldWand))
        {
            AI.SelectCard(CardId.GalateaTheOrcustAutomaton);
            AI.SelectNextCard(CardId.WorldLegacyWorldWand);
            return true;
        }
        else if (!CymbalSkeletonUsed && !SheorcustDingirsuSummoned
            && !Bot.HasInGraveyard(CardId.OrcustCymbalSkeleton) && Bot.HasInDeck(CardId.OrcustCymbalSkeleton)
            && Bot.HasInGraveyard(CardId.SheorcustDingirsu))
        {
            AI.SelectCard(CardId.GalateaTheOrcustAutomaton);
            AI.SelectNextCard(CardId.OrcustCymbalSkeleton);
            return true;
        }
        return false;
    }

    private bool HarpHorrorEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        HarpHorrorUsed = true;
        AI.SelectCard(CardId.OrcustCymbalSkeleton);
        return true;
    }

    private bool WorldWandEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        AI.SelectCard(CardId.OrcustCymbalSkeleton);
        return true;
    }

    private bool GalateaSummonSecond()
    {
        if (!Util.IsTurn1OrMain2() || Bot.HasInMonstersZone(CardId.GalateaTheOrcustAutomaton)) return false;
        var dingirsu = Bot.HasInGraveyard(CardId.SheorcustDingirsu) ? null
            : Bot.MonsterZone.GetFirstMatchingFaceupCard(card => card.IsCode(CardId.SheorcustDingirsu));

        int[] priority = new[] {
            CardId.OrcustKnightmare,
            CardId.ThePhantomKnightsofSilentBoots,
            CardId.ThePhantomKnightsofAncientCloak,
            CardId.OrcustCymbalSkeleton,
            CardId.OrcustHarpHorror,
            CardId.ScrapRecycler,
            CardId.CrystronNeedlefiber,
            CardId.SkyStrikerAceKagari,
            CardId.KnightmareMermaid,
            CardId.ArmageddonKnight
        };
        return SelectLinkPair(dingirsu, priority, card => card.Level is > 0 and <= 7);
    }

    private bool GalateaEffect()
    {
        AI.SelectCard(CardId.OrcustKnightmare);
        AI.SelectNextCard(Duel.Player == 0 ? CardId.OrcustratedBabel : CardId.OrcustratedClimax);
        return true;
    }

    private bool BabelEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            IList<ClientCard> costCards = Bot.Hand.GetMatchingCards(card => card.IsCode(HandCosts));
            if (costCards.Count > 0)
            {
                AI.SelectCard(HandCosts);
                return true;
            }
            return false;
        }
        return Bot.HasInMonstersZoneOrInGraveyard(new[] {
            CardId.OrcustCymbalSkeleton,
            CardId.OrcustHarpHorror,
            CardId.OrcustKnightmare,
            CardId.GalateaTheOrcustAutomaton,
            CardId.LongirsuTheOrcustOrchestrator,
            CardId.SheorcustDingirsu
        });
    }

    private bool ClimaxEffect()
    {
        if (Card.Location == CardLocation.SpellZone)
        {
            return Duel.LastChainPlayer == 1;
        }
        else if (Duel.Phase == DuelPhase.End)
        {
            ClientCard target = null;
            target = Bot.Banished.GetFirstMatchingFaceupCard(card => card.IsCode(CardId.OrcustCymbalSkeleton));
            if (target == null)
                target = Bot.Banished.GetFirstMatchingFaceupCard(card => card.IsCode(CardId.OrcustHarpHorror));
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
            if (!Bot.HasInHand(CardId.OrcustHarpHorror) && Bot.GetCardCountInDeck(CardId.OrcustHarpHorror) > 1)
            {
                AI.SelectCard(CardId.OrcustHarpHorror);
                return true;
            }
        }
        return false;
    }
}
