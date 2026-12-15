namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    private IList<ClientCard> SelectZaborgTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> targets = new List<ClientCard>();

        ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
        if (problematic != null && cards.Contains(problematic) &&
            !problematic.IsShouldNotBeTarget() &&
            !problematic.IsShouldNotBeMonsterTarget())
            targets.Add(problematic);

        if (targets.Count < max)
            targets.AddRange(cards
                .Where(c => c.Controller == 1 && c != problematic &&
                    !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .OrderByDescending(c => c.IsFaceup())
                .ThenByDescending(c => c.GetDefensePower()));

        if (targets.Count < max)
            targets.AddRange(cards
                .Where(c => c.Controller == 1 && !targets.Contains(c))
                .OrderByDescending(c => c.IsFaceup())
                .ThenByDescending(c => c.GetDefensePower()));

        if (targets.Count < max)
            targets.AddRange(cards
                .Where(c => c.Controller == 0 &&
                    !c.IsCode(CardId.ZaborgTheThunderMonarch) &&
                    !c.IsShouldNotBeMonsterTarget())
                .OrderBy(c => c.IsCode(CardId.Sangan) ? 0 : 1)
                .ThenBy(c => c.GetDefensePower()));

        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private IList<ClientCard> SelectMagicianSpell(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> priority = new List<int>();
        if (Enemy.GetMonsters().Any(c => c.IsFaceup()))
            priority.Add(CardId.SnatchSteal);
        if (Bot.LifePoints > 800 && Bot.GetGraveyardMonsters()
            .Any(c => c.IsCanRevive() && !c.IsCode(CardId.Tsukuyomi)))
            priority.Add(CardId.PrematureBurial);
        if (Bot.GetGraveyardMonsters().Count >= 5)
            priority.Add(CardId.PotOfAvarice);

        int enemySpellCount = Enemy.GetSpellCount();
        int botSpellCount = Bot.GetSpellCount();
        if (enemySpellCount >= botSpellCount + 2 ||
            Enemy.SpellZone.GetFloodgate() != null && botSpellCount == 0)
            priority.Add(CardId.HeavyStorm);
        if (Enemy.GetMonsterCount() > 0)
            priority.Add(CardId.SmashingGround);
        if (Enemy.GetMonsters().Any(c => c.IsFacedown()))
            priority.Add(CardId.NoblemanOfCrossout);
        if (enemySpellCount > 0)
            priority.Add(CardId.MysticalSpaceTyphoon);
        if (Enemy.Hand.Count > 0 && Bot.LifePoints > 1000)
            priority.Add(CardId.Confiscation);

        priority.AddRange(new[]
        {
            CardId.SnatchSteal,
            CardId.PrematureBurial,
            CardId.PotOfAvarice,
            CardId.HeavyStorm,
            CardId.CreatureSwap,
            CardId.Confiscation,
            CardId.SmashingGround,
            CardId.NoblemanOfCrossout,
            CardId.MysticalSpaceTyphoon,
            CardId.EnemyController,
            CardId.BookOfMoon
        });
        IList<ClientCard> targets = Util.SelectPreferredCards(
            priority.Distinct().ToList(), cards, min, max);
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private IList<ClientCard> SelectSanganSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> priority = Duel.Player == 0
            ? new List<int>
            {
                CardId.Marshmallon,
                CardId.SpiritReaper,
                CardId.DDWarriorLady,
                CardId.MysticTomato,
                CardId.MagicianOfFaith,
                CardId.Tsukuyomi,
                CardId.ExiledForce,
                CardId.Sangan
            }
            : new List<int>
            {
                CardId.DDWarriorLady,
                CardId.Tsukuyomi,
                CardId.ExiledForce,
                CardId.MagicianOfFaith,
                CardId.SpiritReaper,
                CardId.Marshmallon,
                CardId.MysticTomato,
                CardId.Sangan
            };
        IList<ClientCard> targets = Util.SelectPreferredCards(
            priority, cards, min, max);
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var chain = Duel.GetCurrentSolvingChainInfo();
        var current = Duel.GetCurrentChainCard();

        // 弃牌在效果结算时询问，发动时选择的对象则依赖当前连锁卡。
        if (chain?.ActivatePlayer == 0 && hint == HintMsg.Discard)
        {
            if (chain.IsActivateCode(CardId.GracefulCharity)) return SelectCharityDiscards(prompt);
            if (chain.IsActivateCode(CardId.Confiscation)) return SelectConfiscationDiscard(prompt);
        }
        if (current?.Controller == 0)
        {
            if (hint == HintMsg.Destroy && current.IsCode(CardId.ZaborgTheThunderMonarch))
                return SelectZaborgTarget(prompt);
            if (hint == HintMsg.Faceup && current.IsCode(CardId.Tsukuyomi))
            {
                var target = GetTsukuyomiTarget(cards) ?? cards.FirstOrDefault(c => c == current);
                if (target != null) return Util.CheckSelectCount([target], cards, min, max);
            }
            if (hint == HintMsg.AddToHand && current.IsCode(CardId.MagicianOfFaith))
                return SelectMagicianSpell(prompt);
        }
        if (hint == HintMsg.AddToHand && chain?.ActivatePlayer == 0 && chain.IsActivateCode(CardId.Sangan))
            return SelectSanganSearch(prompt);

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
