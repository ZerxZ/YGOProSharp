namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private IList<ClientCard> SelectSynchroCard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (!cards.Any(i => i.Location != CardLocation.Grave))
        {
            if (!Bot.HasInMonstersZone(CardId.Herald_of_the_Arc_Light)
                && Bot.HasInMonstersZone(CardId.Neko_Link)
                && ((Bot.GetMonsters().Any(i => i.HasType(CardType.Synchro) && i.HasSetcode(SetCode.Neko))
                        && Bot.GetMonsters().Any(i => i.Level == 1 && i.HasSetcode(SetCode.Neko))
                    ) || Bot.GetMonsters().Any(i => i.HasType(CardType.Tuner) && i.Level == 3)
                )
            )
                return Util.CheckSelectCount(cards.Where(i => i.Level == 1).ToList(), cards, max, max);
            List<ClientCard> result = cards.Where(i => Count.CheckActivate(i.Id))
                .Concat(cards.Where(i => i.IsCode(CardId.Neko_Link)))
                .Concat(cards.Where(i => i.IsCode(CardId.Neko_Cake)))
                .Concat(cards.Where(i => i.IsCode(CardId.Neko_Marshmallow)))
                .Concat(cards.Where(i => !i.IsCode(new[] { CardId.Neko_Marshmallow, CardId.Neko_Cake })))
                .ToList();
            return Util.CheckSelectCount(result.DistinctBy(c => c.Id).ToList(), cards, max, max);
        }
        else if (hint == HintMsg.AddToHand)
        {
            List<ClientCard> result = cards.Where(i => Count.CheckActivate(i.Id)).ToList();
            result = result.Where(i => i.IsCode(CardId.Neko_Marshmallow))
                .Concat(result.Where(i => i.IsCode(CardId.Neko_Cake)))
                .Concat(result.Where(i => !i.IsCode(new[] { CardId.Neko_Marshmallow, CardId.Neko_Cake })))
                .ToList();
            return Util.CheckSelectCount(result.DistinctBy(c => c.Id).ToList(), cards, min, max);
        }
        else if (hint == HintMsg.PosChange)
        {
            List<ClientCard> result = cards.Where(i => i.Controller == 1).ToList();
            return Util.CheckSelectCount(result, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectLollipopOnField(CardSelectionPrompt prompt)
    {
        var (cards, _, max, _, _) = prompt;
        List<ClientCard> result = new List<ClientCard>();
        if (HasActiveNekoLink()
            || (Duel.Player == 1 && cards.Count(i => i.IsCode(CardId.Neko_Link)) > 1 && Bot.GetMonsters().Any(i => i.HasType(CardType.Synchro) && i.HasSetcode(SetCode.Neko) && !DefaultCheckWhetherCardIsNegated(i)))
        )
            result = cards.Where(i => i.IsCode(CardId.Neko_Link)).ToList();
        result = result
            .Concat(cards.Where(i => i.IsCode(CardId.Neko_Cake)))
            .Concat(cards.Where(i => i.IsCode(CardId.Neko_Marshmallow)))
            .Concat(cards.Where(i => !i.HasType(CardType.Link) && !i.IsCode(new[] { CardId.Neko_Marshmallow, CardId.Neko_Cake })))
            .Concat(cards.Where(i => i.HasType(CardType.Link)))
            .ToList();
        return Util.CheckSelectCount(result.DistinctBy(c => c.Id).ToList(), cards, max, max);
    }

    private IList<ClientCard> SelectLollipopOffField(CardSelectionPrompt prompt)
    {
        var (cards, _, max, _, _) = prompt;
        List<ClientCard> result = cards.Where(i => Count.CheckActivate(i.Id))
            .Concat(Duel.Player == 0 || HasActiveNekoLink()
                ? cards.Where(i => i.IsCode(CardId.Neko_Link)) : new List<ClientCard>()
            )
            .Concat(cards.Where(i => i.IsCode(CardId.Neko_Cake)))
            .Concat(cards.Where(i => i.IsCode(CardId.Neko_Marshmallow)))
            .Concat(cards.Where(i => !i.IsCode(new[] { CardId.Neko_Marshmallow, CardId.Neko_Cake })))
            .ToList();
        return Util.CheckSelectCount(result.DistinctBy(c => c.Id).ToList(), cards, max, max);
    }

    private bool HasActiveNekoLink() =>
        Bot.GetMonsters().Any(c => c.IsCode(CardId.Neko_Link) && !DefaultCheckWhetherCardIsNegated(c));

    private bool CanPrepareHerald()
    {
        var monsters = Bot.GetMonsters();
        int levelOne = monsters.Count(c => c.Level == 1);
        if (levelOne < 2) return false;
        bool hasNeko = monsters.Any(c => c.Level == 1 && c.HasSetcode(SetCode.Neko));
        if (hasNeko && monsters.Any(c => c.Level == 3 && c.HasType(CardType.Tuner))) return true;
        return monsters.Any(tuner => tuner.Level == 2 && tuner.HasType(CardType.Tuner)
            && ((hasNeko && levelOne >= 3)
                || monsters.Any(c => c != tuner && c.HasType(CardType.Synchro) && !DefaultCheckWhetherCardIsNegated(c))));
    }

    private IList<ClientCard> SelectLinkSummonTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.ToField)
            return Util.CheckSelectCount(cards.Where(c => c.IsCode(CardId.Neko_Field)).ToList(), cards, min, max);
        if (cards.Any(c => c.IsCode(CardId.Herald_of_the_Arc_Light)) && CanPrepareHerald())
            return Util.CheckSelectCount(cards.Where(c => c.IsCode(CardId.Herald_of_the_Arc_Light)).ToList(), cards, min, max);

        bool preferCookie = Enemy.GetMonsters().Count(c => c.IsFaceup() && !c.HasType(CardType.Link)) >= 2
            && Count.CheckActivate(CardId.Neko_Sycro_Cookie + 1);
        if (preferCookie || (cards.Any(c => c.IsCode(CardId.Neko_Sycro_Cookie)) && SPNekoSycroCookie()
            && Count.CheckActivate(CardId.Neko_Sycro_Cookie) && Count.CheckActivate(CardId.Neko_Sycro_Cookie + 1)))
            return Util.CheckSelectCount(cards.Where(c => c.IsCode(CardId.Neko_Sycro_Cookie)).ToList(), cards, min, max);

        var available = cards.Where(c => Count.CheckActivate(c.Id + 1)).ToList();
        var fresh = available.Where(c => Count.CheckActivate(c.Id) && c.Level == 2).ToList();
        var ranked = fresh.Where(c => c.IsCode(CardId.Neko_Sycro_Cake))
            .Concat(fresh.Where(c => c.IsCode(CardId.Neko_Sycro_Lollipop) && SPNekoSycroLollipop()))
            .Concat(fresh)
            .Concat(available.Where(c => c.Level == 2))
            .Concat(available.Where(c => c.IsCode(CardId.Neko_Sycro_Lollipop)))
            .Concat(available.Where(c => c.IsCode(CardId.Neko_Sycro_Cake)));
        return Util.CheckSelectCount(ranked.ToList(), cards, min, max);
    }
}
