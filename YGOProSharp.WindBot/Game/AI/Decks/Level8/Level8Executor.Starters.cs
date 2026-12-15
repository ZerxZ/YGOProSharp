namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    private static readonly int[] HandCosts =
    {
        CardId.PerformageTrickClown,
        CardId.JetSynchron,
        CardId.MechaPhantomBeastOLion,
        CardId.ScrapGolem,
        CardId.WorldCarrotweightChampion
    };

    private static readonly int[] L4NonTuners =
    {
        CardId.PhotonThrasher,
        CardId.WorldCarrotweightChampion,
        CardId.PerformageTrickClown,
        CardId.Goblindbergh,
        CardId.WhiteRoseDragon
    };

    private static readonly int[] L4Tuners =
    {
        CardId.RaidenHandofTheLightsworn,
        CardId.ScrapBeast,
        CardId.AngelTrumpeter,
        CardId.MaskedChameleon
    };

    private bool UnexpectedDaiFirst() => Bot.HasInHand(new[]
    {
        CardId.ScrapRecycler, CardId.WorldCarrotweightChampion, CardId.PerformageTrickClown,
        CardId.Goblindbergh, CardId.WhiteRoseDragon
    });
    private bool PhotonThrasherSummonFirst() => Bot.HasInHand(CardId.ScrapRecycler) || Bot.HasInHand(L4Tuners);

    private bool ReinforcementofTheArmyEffect()
    {
        if (Bot.GetMonsterCount() == 0 && PhotonThrasherSummonFirst() && !Bot.HasInHand(CardId.PhotonThrasher))
        {
            AI.SelectCard(CardId.PhotonThrasher);
            return true;
        }
        if (GoblindberghSummonFirst() && !Bot.HasInHand(CardId.Goblindbergh))
        {
            AI.SelectCard(CardId.Goblindbergh);
            return true;
        }
        AI.SelectCard(new[] {
            CardId.Goblindbergh,
            CardId.RaidenHandofTheLightsworn,
            CardId.PhotonThrasher
        });
        return true;
    }

    private bool FoolishBurialEffect()
    {
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.ScrapRecycler))
        {
            AI.SelectCard(CardId.ScrapRecycler);
            return true;
        }
        if (L4NonTunerSummonFirst() && Bot.HasInDeck(CardId.PerformageTrickClown))
        {
            AI.SelectCard(CardId.PerformageTrickClown);
            return true;
        }
        AI.SelectCard(new[] {
            CardId.JetSynchron,
            CardId.MechaPhantomBeastOLion,
            CardId.ScrapBeast,
            CardId.PhotonThrasher
        });
        return true;
    }

    private bool GoblindberghSummonFirst() => Bot.HasInHand(L4Tuners);

    private bool GoblindberghEffect()
    {
        AI.SelectCard(L4Tuners);
        return true;
    }

    private bool MaskedChameleonSummonFirst() => Bot.HasInGraveyard(new[]
    {
        CardId.PhotonThrasher, CardId.WorldCarrotweightChampion, CardId.Goblindbergh
    });

    private bool MaskedChameleonEffect()
    {
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup() && !card.IsTuner()) == 0)
        {
            MaskedChameleonUsed = true;
            AI.SelectCard(L4NonTuners);
            return true;
        }
        return false;
    }

    private bool WhiteRoseDragonSummonFirst() => Bot.HasInGraveyard(CardId.RedRoseDragon);

    private bool WhiteRoseDragonEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Bot.HasInDeck(CardId.WorldCarrotweightChampion))
            {
                AI.SelectCard(CardId.WorldCarrotweightChampion);
                return true;
            }
            return false;
        }
        return true;
    }

    private bool L4TunerSummonFirst()
    {
        return Bot.HasInMonstersZone(L4NonTuners, faceUp: true);
    }

    private bool L4NonTunerSummonFirst()
    {
        return Bot.HasInMonstersZone(L4Tuners, faceUp: true);
    }

    private bool OtherTunerSummonFirst() => L4TunerSummonFirst();

    private bool PerformageTrickClownEffect()
    {
        if (Bot.LifePoints <= 1000)
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool WorldCarrotweightChampionEffect()
    {
        return !Bot.HasInMonstersZone(L4NonTuners);
    }
}
