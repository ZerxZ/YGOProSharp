namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private bool ActivateNekoLink()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        ClientCard LastChainCard = Util.GetLastChainCard();
        if (Duel.CurrentChain.Any(i => i.Controller == 0 && i.IsCode(new[] { CardId.Linkuriboh, CardId.Neko_Link }))
            && (LastChainCard == null || LastChainCard.Controller == 0)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.Neko_Link, 1))// 同调召唤
        {
            if (Duel.Player == 1 && ActivateNekoQuick())
                return false;
            if (Duel.CurrentChain.Any(i => i.IsCode(CardId.Neko_Quick)) && (Duel.Player == 1 || Activate_Neko_Quick))
                return true;
            if (Bot.HasInExtra(CardId.Herald_of_the_Arc_Light)
                && Duel.Player == 1
                && ((Bot.GetMonsters().Any(i => i.Level == 1 && i.HasSetcode(SetCode.Neko))
                        && Bot.GetMonsters().Count(i => i.Level == 1) >= 3
                        && Bot.GetMonsters().Any(i => i.Level == 2 && i.HasType(CardType.Tuner))
                    )
                    || (Bot.GetMonsters().Any(i => i.Level == 1 && i.HasSetcode(SetCode.Neko))
                        && Bot.GetMonsters().Count(i => i.Level == 1) >= 2
                        && Bot.GetMonsters().Any(i => i.Level == 3 && i.HasType(CardType.Tuner))
                        )
                    || (Bot.GetMonsters().Count(i => i.Level == 1) >= 2
                        && Bot.GetMonsters().Any(i => i.Level == 2 && i.HasType(CardType.Tuner)
                            && Bot.GetMonsters().Any(j => j != i && j.HasType(CardType.Synchro) && !DefaultCheckWhetherCardIsNegated(j))))
                    ))
                return true;
            if (Duel.Player == 1
                && !Bot.GetMonsters().Any(i => i.HasType(CardType.Synchro) && i.HasSetcode(SetCode.Neko) && Count.CheckActivate(i.Id + 1))
                && Bot.ExtraDeck.Any(i => i.HasType(CardType.Synchro) && i.HasSetcode(SetCode.Neko) && !Count.CheckActivate(i.Id + 1))
            )
                return true;
            return ((
                    (Bot.HasInExtra(CardId.Neko_Sycro_Cake) && SPNekoSycroCake() && Count.CheckActivate(CardId.Neko_Sycro_Cake + 1))
                    || (Bot.HasInExtra(CardId.Neko_Sycro_Cookie) && SPNekoSycroCookie() && Count.CheckActivate(CardId.Neko_Sycro_Cookie + 1))
                    || (Bot.HasInExtra(CardId.Neko_Sycro_Lollipop) && SPNekoSycroLollipop() && Count.CheckActivate(CardId.Neko_Sycro_Lollipop + 1))
                ) && Duel.Player == 1 && !Bot.GetMonsters().Any(i => i.HasType(CardType.Synchro) && i.HasSetcode(SetCode.Neko) && Count.CheckActivate(i.Id + 1)))
                || Duel.LastChainTargets.Any(i => i.HasSetcode(SetCode.Neko) && !i.HasType(CardType.Synchro) && Bot.GetMonsters().Contains(i));
        }
        if (Duel.Player == 0 && (!Count.CheckActivate(CardId.Neko_Field)
            || Bot.GetSpells().Any(i => i.IsCode(CardId.Neko_Field))))
            return false;
        else if (Duel.Player == 1 && Bot.GetSpells().Any(i => i.IsCode(CardId.Neko_Field_II)))
            return false;
        // 放置场地魔法
        Count.AddActivate(CardId.Neko_Link);
        return true;
    }

    private bool SpNekoLinkII()
    {
        if (Bot.HasInMonstersZone(new[] {
            CardId.Neko_Sycro_Cake,
            CardId.Neko_Sycro_Cookie,
            CardId.Neko_Sycro_Lollipop
        }))
            return false;
        return !Bot.GetMonsters().Any(i => i.LinkCount == 1) && !Bot.GetMonsters().Any(i => i.Level != 1);
    }

    private bool SpNekoLink()
    {
        return !Bot.GetMonsters().Any(i => i.IsCode(CardId.Neko_Link) && !DefaultCheckWhetherCardIsNegated(i))
            && (Count.CheckActivate(CardId.Neko_Link)
                || Bot.GetMonsters().Count(i => i.HasSetcode(SetCode.Neko) && i.Level == 1) > 2
                    || !Bot.GetMonsters().Any(i =>
                            i.HasSetcode(SetCode.Neko)
                                && Bot.GetMonsters().Any(j => j != i && j.IsCode(CardId.Neko_Link))
                        )
                    );
    }

    private bool SPLinkuriboh()
    {
        int[] cards = new[]
        {
            CardId.Neko_Sycro_Cake,
            CardId.Neko_Sycro_Cookie,
            CardId.Neko_Sycro_Lollipop
        };
        return Bot.GetMonsters().Count(i => i.Level == 1) > 1 || (
            Bot.HasInMonstersZone(CardId.Neko_Link) && (Bot.HasInMonstersZone(cards) || Bot.GetMonsters().Count(i => i.Level == 1) > 1)
        );
    }
}
