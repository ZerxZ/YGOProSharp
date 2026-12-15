namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private IList<ClientCard> SelectRocketMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (resolvingGustavRocketSummon
            && min <= 1 && max == 1)
        {
            // discard cost จากมือ
            ClientCard discard = null;

            if (!gustavRocketDiscardSelected
                && hint == HintMsg.Discard)
            {
                if (gustavRocketDiscardPlan != null && cards.Contains(gustavRocketDiscardPlan))
                    discard = gustavRocketDiscardPlan;

                if (discard == null)
                {
                    discard = cards
                        .Where(c => c != null && c.Location == CardLocation.Hand)
                        .OrderBy(c => DiscardScore(c, new HashSet<int>
                        {
                CardId.UriaSacredBeastOfCataclysmicFire,
                CardId.RavielSacredBeastOfEndlessEternity,
                CardId.HamonSacredBeastOfSinfulCatastrophe,
                CardId.MartyrOfTheSacredBeasts,
                CardId.DestructionChantOfTheSacredBeast,
                CardId.UnleashingTheSacredBeasts
                        }))
                        .FirstOrDefault();
                }

                if (discard != null && discard.Location == CardLocation.Hand)
                {
                    Logger.DebugWriteLine("Gustav Rocket discard cost pick: " + discard.Id);
                    gustavRocketDiscardSelected = true;

                    if (gustavRocketMaxSelected)
                    {
                        resolvingGustavRocketSummon = false;
                        gustavRocketDiscardPlan = null;
                    }

                    return new List<ClientCard> { discard };
                }
            }

            // เลือก Gustav Max เป็นตัวให้ Rocket ทับ
            if (hint == HintMsg.XyzMaterial)
            {
                ClientCard gmax = cards.FirstOrDefault(c =>
                    c != null
                    && c.Controller == 0
                    && c.Location == CardLocation.MonsterZone
                    && c.IsFaceup()
                    && c.IsCode(CardId.SuperdreadnoughtRailCannonGustavMax));

                if (gmax != null)
                {
                    Logger.DebugWriteLine("Gustav Rocket overlay pick: Gustav Max");
                    gustavRocketMaxSelected = true;

                    if (gustavRocketDiscardSelected)
                    {
                        resolvingGustavRocketSummon = false;
                        gustavRocketDiscardPlan = null;
                    }

                    return new List<ClientCard> { gmax };
                }
            }
        }
        return null;
    }

    private IList<ClientCard> SelectRankTenMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (resolvingRank10Summon && hint == HintMsg.XyzMaterial)
        {
            List<ClientCard> picked = rank10MaterialPlan
                .Where(c => c != null && cards.Contains(c))
                .Take(max)
                .ToList();

            if (picked.Count < min)
            {
                picked = cards
                    .Where(c => c != null
                        && c.Controller == 0
                        && c.Location == CardLocation.MonsterZone
                        && c.IsFaceup()
                        && c.Level == 10)
                    .OrderBy(c => Rank10MaterialScore(c))
                    .Where(c => Rank10MaterialScore(c) < 9999)
                    .Take(max)
                    .ToList();
            }

            if (picked.Count >= min)
            {
                Logger.DebugWriteLine("Rank10 material pick: "
                    + string.Join(", ", picked.Select(c => c.Id)));

                foreach (ClientCard c in picked)
                    rank10MaterialPlan.Remove(c);

                if (rank10MaterialPlan.Count == 0 || picked.Count >= 2)
                {
                    resolvingRank10Summon = false;
                    rank10MaterialPlan.Clear();
                }

                return picked;
            }

            Logger.DebugWriteLine("Rank10 material no safe pick.");
            resolvingRank10Summon = false;
            rank10MaterialPlan.Clear();
        }
        return null;
    }
}
