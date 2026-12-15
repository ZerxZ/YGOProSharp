namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool RustyBardicheSummon()
    {

        IList<ClientCard> mats = Bot.MonsterZone.GetMatchingCards(card => card.IsCode(CardId.GalateaTheOrcustAutomaton));
        ClientCard mat2 = Bot.MonsterZone.GetMatchingCards(card => card.IsCode(CardId.OrcustCymbalSkeleton)).FirstOrDefault();
        if (mat2 != null)
            mats.Add(mat2);
        AI.SelectMaterials(mats);
        AI.SelectPlace(Zones.ExtraMonsterZones);
        return true;
    }

    private bool RustyBardicheEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.ThePhantomKnightsofRustyBardiche, 0))
        {
            ClientCard target = GetFogBladeTarget();
            if (target == null)
                target = Util.GetBestEnemyCard(false, true);
            if (target == null)
                return false;
            RustyBardicheTarget = target;
            AI.SelectCard(target);
            return true;
        }
        else
        {
            AI.SelectCard(CardId.ThePhantomKnightsofAncientCloak);
            if (Bot.HasInMonstersZone(CardId.JetSynchron) && !Bot.MonsterZone.IsExistingMatchingCard(card => card.Level == 4))
                AI.SelectNextCard(CardId.ThePhantomKnightsofShadeBrigandine);
            else
                AI.SelectNextCard(CardId.PhantomKnightsFogBlade);
            return true;
        }
    }

    private ClientCard GetFogBladeTarget()
    {
        return Enemy.MonsterZone.GetFirstMatchingCard(card => card.OwnTargets.Any(cont => cont.IsCode(CardId.PhantomKnightsFogBlade)));
    }

    private bool AncientCloakEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInMonstersZone(CardId.SalamangreatAlmiraj) && Bot.HasInExtra(CardId.KnightmarePhoenix))
            AI.SelectCard(CardId.ThePhantomKnightsofShadeBrigandine);
        else
            AI.SelectCard(CardId.ThePhantomKnightsofSilentBoots);
        return true;
    }

    private bool SilentBootsSummon()
    {
        return true;
    }

    private bool SilentBootsEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInMonstersZone(CardId.SalamangreatAlmiraj) && Bot.HasInExtra(CardId.KnightmarePhoenix))
            AI.SelectCard(CardId.ThePhantomKnightsofShadeBrigandine);
        else
            AI.SelectCard(CardId.PhantomKnightsFogBlade);
        return true;
    }

    private bool ShadeBrigandineSummonSecond()
    {
        if (DefaultOnBecomeTarget())
            return true;
        return (Bot.HasInMonstersZone(CardId.SalamangreatAlmiraj) && Bot.HasInExtra(CardId.KnightmarePhoenix)) ||
            (Bot.HasInMonstersZone(CardId.JetSynchron) && Bot.HasInMonstersZone(CardId.ThePhantomKnightsofSilentBoots));
    }

    private bool ShadeBrigandineSummonFirst()
    {
        return Bot.GetMonsterCount() < 2;
    }

    private bool FogBladeEffect()
    {
        if (Card.Location == CardLocation.SpellZone)
        {
            return !Util.HasChainedTrap(0) && DefaultDisableMonster();
        }
        else if (Bot.HasInGraveyard(CardId.ThePhantomKnightsofRustyBardiche) || Bot.GetMonsterCount() < 2)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            AI.SelectCard(CardId.ThePhantomKnightsofRustyBardiche);
            return true;
        }
        return false;
    }
}
