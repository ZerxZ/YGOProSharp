namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private bool SPNekoSycroCake()
    {
        return Count.CheckActivate(CardId.Neko_Sycro_Cake);
    }

    private bool SPNekoSycroLollipop()
    {
        return Count.CheckActivate(CardId.Neko_Sycro_Lollipop) && Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Neko) && !i.HasType(CardType.Link));
    }

    private bool SPNekoSycroCookie()
    {
        return Count.CheckActivate(CardId.Neko_Sycro_Cookie) && Enemy.GetMonsters().Count(i => i.IsFaceup() && !i.HasType(CardType.Link) && !Duel.ChainTargets.Contains(i)) > 1;
    }

    private bool SPSycro()
    {
        return !Bot.HasInMonstersZone(new[]{
            CardId.Neko_Sycro_Cake,
            CardId.Neko_Sycro_Cookie,
            CardId.Neko_Sycro_Lollipop
        }) && !(Bot.HasInMonstersZone(CardId.Neko_Link) && Bot.GetMonsters().Any(i => i.Level == 1));
    }

    private bool SpSummon()
    {
        if (Card.Location == CardLocation.Hand
            && ((Bot.GetMonsterCount() < 3
                && Count.CheckActivate(Card.Id)
            ) || (!Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Neko) && i.HasType(CardType.Synchro))
                && (
                    !Bot.GetMonsters().Any(i => i.Level == 1)
                    || !Bot.GetMonsters().Any(i => i.LinkCount == 1)
                ))
            )
        )
        {
            Count.AddSpSummon(Card.Id);
            return true;
        }
        return false;
    }

    private bool Summon()
    {
        if ((Bot.GetMonsterCount() < 3 && Count.CheckActivate(Card.Id)) || (!Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Neko) && i.HasType(CardType.Synchro))
                && (
                    !Bot.GetMonsters().Any(i => i.Level == 1)
                    || !Bot.GetMonsters().Any(i => i.LinkCount == 1)
                )))
        {
            Count.AddSummon();
            return true;
        }
        return false;
    }

    private bool Activate2()
    {
        return !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool ActivateLinkuriboh()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Duel.LastChainTargets.Any(i => i.Level == 0) && Duel.LastChainPlayer == 1)
                return true;
            return Bot.GetMonsters().Count(i => i.Level == 1) > Bot.GetMonsters().Count(i => i.LinkCount == 1) + 1;
        }
        return false;
    }

    private bool SPShamisenSamsaraSorrowcat()
    {
        if (!Bot.HasInExtra(CardId.Herald_of_the_Arc_Light) || Bot.HasInMonstersZone(CardId.Herald_of_the_Arc_Light))
            return false;
        int[] cards = new[]
        {
            CardId.Neko_Sycro_Cake,
            CardId.Neko_Sycro_Cookie,
            CardId.Neko_Sycro_Lollipop
        };
        int ct = Bot.GetMonsters().Count(i => i.Level == 1);
        return (Bot.HasInMonstersZone(cards) || Bot.HasInGraveyard(cards))
            && (ct > 2 || (!Bot.GetMonsters().Any(i => i.Sequence > 4) && Bot.HasInExtra(CardId.Gravity_Controller)
                && ((ct > 1 && Bot.HasInMonstersZone(CardId.Neko_Link))
                || (Bot.Hand.Any(i => (Count.CheckSpSummon(i.Id) || Count.CheckSummon()) && i.HasType(CardType.Monster) && i.HasSetcode(SetCode.Neko))
                    && (ct > 1 || Bot.GetMonsters().Any(i => i.Level == 2 && i.HasType(CardType.Synchro)))
                )))
            );
    }

    private bool ActivateShamisenSamsaraSorrowcat()
    {
        if (Card.Location == CardLocation.Grave)
        {
            Count.AddActivate(Card.Id);
            return true;
        }
        return false;
    }

    private bool SPHeraldoftheArcLight()
    {
        if (!Bot.HasInMonstersZone(CardId.Shamisen_Samsara_Sorrowcat) && Bot.HasInExtra(CardId.Shamisen_Samsara_Sorrowcat))
            return false;
        if ((Bot.GetMonsters().Count(i => i.Level == 1) > 1
            && Bot.GetMonsters().Any(i => i.LinkCount == 1))
            || !Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Neko) && i.HasType(CardType.Synchro))
        )
            return true;
        return false;
    }
}
