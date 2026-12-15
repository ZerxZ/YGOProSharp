namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private IList<ClientCard> SelectEvenlyMatched(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        Logger.DebugWriteLine("=== Evenly Matched activated.");
        List<ClientCard> banishList = new List<ClientCard>();
        List<ClientCard> botMonsters = Bot.GetMonsters().Where(card => !card.HasType(CardType.Token)).ToList();

        // monster
        List<ClientCard> faceDownMonsters = botMonsters.Where(card => card.IsFacedown()).ToList();
        banishList.AddRange(faceDownMonsters);
        List<ClientCard> notImportantMonster = botMonsters.Where(card => !banishList.Contains(card)
            && ((card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && Bot.HasInExtra(card.Id))
            || Bot.HasInDeck(card.GetNonAltartCode()))).ToList();
        notImportantMonster.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(notImportantMonster);

        // spells
        List<ClientCard> faceUpSpells = Bot.GetSpells().Where(c => c.IsFaceup()).ToList();
        banishList.AddRange(Util.ShuffleList(faceUpSpells));
        List<ClientCard> faceDownSpells = Bot.GetSpells().Where(c => c.IsFacedown()).ToList();
        banishList.AddRange(Util.ShuffleList(faceDownSpells));

        List<ClientCard> importantMonster = botMonsters.Where(card => !banishList.Contains(card) && !card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)
            && ((card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && !Bot.HasInExtra(card.Id))
            || !Bot.HasInDeck(card.GetNonAltartCode()))).ToList();
        importantMonster.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(importantMonster);

        // lovely
        List<ClientCard> lovelyList = botMonsters.Where(card => !banishList.Contains(card) && card.IsCode(CardId.LovelyLabrynthOfTheSilverCastle)).ToList();
        lovelyList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(lovelyList);

        return Util.CheckSelectCount(banishList, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link != null)
        {
            var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
            if (link.ActivatePlayer == 1 && link.IsActivateCode(_CardId.EvenlyMatched))
                return SelectEvenlyMatched(prompt);
            if (SelectLabrynthEffect(link, prompt) is { } choice)
                return choice;
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectLabrynthEffect(ChainInfo link, CardSelectionPrompt prompt)
    {
        if (link.IsActivateCode(CardId.LadyLabrynthOfTheSilverCastle)
            && prompt is { Min: 1, Max: 1, Hint: HintMsg.Set })
            return SelectLadyTrap(prompt);

        // 回滚复制「欢迎」时沿用选卡优先级，原卡发动后的种族限制单独处理。
        bool rollback = link.IsActivateCode(CardId.TransactionRollback);
        bool welcome = link.IsActivateCode(CardId.WelcomeLabrynth);
        if (welcome) banSpSummonExceptFiendCount = 2;
        if (welcome || (rollback && rollbackCopyCardId == CardId.WelcomeLabrynth))
            return SelectWelcomeSummon(prompt);

        if (link.IsActivateCode(CardId.AriannaTheLabrynthServant) && prompt.Hint == HintMsg.AddToHand)
            return SelectAriannaSearch(prompt);

        bool bigWelcome = link.IsActivateCode(CardId.BigWelcomeLabrynth)
            || (rollback && rollbackCopyCardId == CardId.BigWelcomeLabrynth);
        if (!bigWelcome) return null;
        if (prompt.Hint == HintMsg.ReturnToHand) return SelectBigWelcomeReturn(prompt);
        if (prompt.Hint != HintMsg.SpSummon) return null;

        // 空场时先找能启动后续展开的卡，未命中再按通常的特召优先级选择。
        if (Bot.GetMonsterCount() == 0 && SelectAriannaSearch(prompt) is { } starter) return starter;
        return SelectBigWelcomeSummon(prompt);
    }
}
