namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectParadise(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, hint, _) = prompt;
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.FallenParadiseOfTheSacredBeasts)
            && min <= 1 && max == 1)
        {
            if (hint == HintMsg.ToGrave
                && fallenParadiseCostCode != 0)
            {
                ClientCard cost = cards.FirstOrDefault(c =>
                    c != null
                    && c.IsFaceup()
                    && c.IsCode(fallenParadiseCostCode)
                    && (
                        c.Location == CardLocation.SpellZone
                        || c.Location == CardLocation.MonsterZone
                    ));

                if (cost != null)
                {
                    Logger.DebugWriteLine("Fallen Paradise cost pick: " + cost.Id);
                    return new List<ClientCard> { cost };
                }
            }

            if (hint == HintMsg.SpSummon
                && fallenParadiseTarget != 0)
            {
                ClientCard target = cards.FirstOrDefault(c =>
                    c != null && c.IsCode(fallenParadiseTarget));

                if (target != null)
                {
                    Logger.DebugWriteLine("Fallen Paradise summon pick: " + target.Id);

                    fallenParadiseTarget = 0;
                    fallenParadiseCostCode = 0;

                    return new List<ClientCard> { target };
                }
            }
        }
        return null;
    }

    private IList<ClientCard> SelectChant(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, hint, _) = prompt;
        if (currentSolvingChain != null
            && currentSolvingChain.ActivatePlayer == 0
            && currentSolvingChain.IsActivateCode(CardId.DestructionChantOfTheSacredBeast)
            && min <= 1 && max == 1)
        {
            if (!currentSolvingChain.HasLocation(CardLocation.Grave)
                && hint == HintMsg.SpSummon)
            {
                int preferredTarget = PickDestructionChantSummonTarget();
                List<int> priorities = new List<int>();
                if (preferredTarget != 0)
                    priorities.Add(preferredTarget);
                priorities.AddRange(new[]
                {
                    CardId.RavielSacredBeastOfEndlessEternity,
                    CardId.HamonSacredBeastOfSinfulCatastrophe,
                    CardId.UriaSacredBeastOfCataclysmicFire,
                    CardId.MartyrOfTheSacredBeasts
                });

                ClientCard summonTarget = PickCardsByIdPriority(cards, priorities, 1).FirstOrDefault();
                if (summonTarget != null)
                {
                    Logger.DebugWriteLine("Chant summon target: " + summonTarget.Id);
                    return new List<ClientCard> { summonTarget };
                }
            }

            List<ClientCard> enemyTargets = cards
                .Where(c => c != null && c.Controller == 1 && c.IsOnField())
                .ToList();

            if (enemyTargets.Count > 0)
            {
                ClientCard target = enemyTargets
                    .OrderByDescending(c => c.IsMonsterDangerous() ? 100 : 0)
                    .ThenByDescending(c => c.IsFloodgate() ? 80 : 0)
                    .ThenByDescending(c => c.Attack)
                    .FirstOrDefault();

                if (target != null)
                    return new List<ClientCard> { target };
            }
        }
        return null;
    }

    private IList<ClientCard> SelectAbyss(CardSelectionPrompt prompt, ChainInfo currentSolvingChain, ClientCard currentChainCard)
    {
        var (cards, min, max, _, _) = prompt;
        if ((currentChainCard != null
                && currentChainCard.Controller == 0
                && currentChainCard.IsCode(CardId.DivineAbyssOfTheSacredBeast))
            || (currentSolvingChain != null
                && currentSolvingChain.ActivatePlayer == 0
                && currentSolvingChain.IsActivateCode(CardId.DivineAbyssOfTheSacredBeast)))
        {
            List<ClientCard> enemyMonsterTargets = cards
                .Where(c => c != null
                    && c.Controller == 1
                    && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup())
                .ToList();

            if (enemyMonsterTargets.Count > 0)
            {
                ClientCard target = enemyMonsterTargets
                    .OrderByDescending(c => c.IsMonsterDangerous() ? 100 : 0)
                    .ThenByDescending(c => c.Attack)
                    .FirstOrDefault();

                if (target != null && min <= 1 && max == 1)
                    return new List<ClientCard> { target };
            }

            List<ClientCard> abyssCopies = cards
                .Where(c => c != null && c.IsCode(CardId.DivineAbyssOfTheSacredBeast))
                .Take(max)
                .ToList();

            if (abyssCopies.Count >= min)
                return abyssCopies;
        }
        return null;
    }
}
