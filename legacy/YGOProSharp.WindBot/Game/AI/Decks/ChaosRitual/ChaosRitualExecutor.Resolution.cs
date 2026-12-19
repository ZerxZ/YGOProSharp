namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private IList<ClientCard> SelectSearch(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (chain.IsActivateCode(CardId.RaggedRecordsOfRites))
        {
            var selected = SelectRaggedRecordsSearchCard(cards, min, max);
            // 仅记录检索效果，墓地回收效果有独立的使用次数。
            if (selected != null) _activatedFirstEffectCardIdsThisTurn.Add(CardId.RaggedRecordsOfRites);
            return selected;
        }
        if (chain.IsActivateCode(CardId.CrimsonCall))
            return SelectPreferredIds(cards, min, max, CardId.Griffoh);
        if (chain.IsActivateCode(CardId.LightAndDarknessRitual))
            return SelectLightAndDarknessGraveCard(cards, min, max);
        if (chain.IsActivateCode(CardId.TitanikladTheAshDragon))
            return SelectPreferredIds(cards, min, max, CardId.FallenOfTheWhiteDragon);
        if (chain.IsActivateCode(CardId.AlbionTheBrandedDragon))
            return SelectBrandedSupport(prompt);
        if (chain.IsActivateCode(CardId.RedNovaDragonBurningSoul))
            return SelectPreferredIds(cards, min, max, CardId.LightAndDarknessRitual,
                CardId.RaggedRecordsOfRites, CardId.MindShuffle, CardId.CrimsonCall);
        if (chain.IsActivateCode(CardId.TheCrimsonKing))
            return SelectPreferredIds(cards, min, max, CardId.CrimsonCall,
                CardId.RedDragonArchfiend, CardId.TheCrimsonKing);
        if (chain.IsActivateCode(CardId.HeraldOfTheArcLight))
            return SelectRitualMonster(cards, min, max) ?? SelectPreferredIds(cards, min, max, CardId.LightAndDarknessRitual);
        if (chain.IsActivateCode(CardId.SkullArchfiendOfChaos))
            return SelectRitualMonster(cards, min, max);
        if (chain.IsActivateCode(CardId.MagicianOfDarkChaosBlackChaos))
            return SelectPreferredIds(cards, min, max, CardId.TheFallenTheVirtuous, CardId.SpatialTrunade,
                CardId.CrimsonCall, CardId.RaggedRecordsOfRites, CardId.SpellShatteringSword, CardId.LightAndDarknessRitual);
        return null;
    }

    private IList<ClientCard> SelectSummon(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (chain.IsActivateCode(CardId.LightAndDarknessRitual))
            return SelectRitualMonster(cards, min, max);
        if (chain.IsActivateCode(CardId.TitanikladTheAshDragon))
            return SelectPreferredIds(cards, min, max, CardId.FallenOfTheWhiteDragon);
        if (chain.IsActivateCode(CardId.FallenOfTheWhiteDragon))
            return SelectPreferredIds(cards, min, max, CardId.IncredibleEcclesiaTheVirtuous);
        return null;
    }

    private IList<ClientCard> SelectBackRow(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (chain.IsActivateCode(CardId.AlbionTheBrandedDragon))
            return SelectBrandedSupport(prompt);
        if (chain.IsActivateCode(CardId.Griffoh))
            return SelectGriffohSetCard(cards, min, max);
        if (chain.IsActivateCode(CardId.BlackSkullDragonTheArchfiendDragonOfUnity))
            return SelectBlackSkullDragonSupportCard(cards, min, max);
        return null;
    }

    private IList<ClientCard> SelectGraveCost(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (chain.IsActivateCode(CardId.FallenOfTheWhiteDragon, CardId.TheFallenTheVirtuous))
            return SelectFallenExtraDeckCost(cards, min, max);
        if (chain.IsActivateCode(CardId.SkullArchfiendOfChaos))
            return SelectPreferredIds(cards, min, max, CardId.LightAndDarknessRitual);
        return null;
    }

    private IList<ClientCard> SelectRemoval(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (chain.IsActivateCode(CardId.ChaosAngel) &&
            (hint == HintMsg.Target || hint == HintMsg.Remove))
            return SelectEffectTarget(cards, min, max, false);

        if (chain.IsActivateCode(CardId.PsychicEndPunisher) &&
            (hint == HintMsg.Target || hint == HintMsg.Remove))
        {
            List<ClientCard> ownMonsters = cards.Where(c => c != null &&
                c.Controller == 0 && c.IsMonster()).OrderBy(c => c.Attack).ToList();
            if (ownMonsters.Count > 0)
                return SelectCount(ownMonsters, cards, min, max, 1);
            return SelectEffectTarget(cards, min, max, false);
        }

        if (chain.IsActivateCode(CardId.EnigmasterPackbit) &&
            hint == HintMsg.Target)
        {
            return SelectEffectTarget(cards.Where(c => c != null &&
                c.Controller == 1 && c.IsMonster() && c.IsFaceup()).ToList(),
                min, max, false);
        }

        if (chain.IsActivateCode(CardId.EcclesiaAndTheDarkDragon) &&
            (hint == HintMsg.Target || hint == HintMsg.ToDeck))
            return SelectEcclesiaAndTheDarkDragonTarget(cards, min, max);

        if ((chain.IsActivateCode(CardId.WindPegasusIgnister) ||
            chain.IsActivateCode(CardId.GoldenCloudBeastMalong)) &&
            hint == HintMsg.Target)
            return SelectEffectTarget(cards, min, max, false);

        if (chain.IsActivateCode(CardId.MagicianOfDarkChaosBlackChaos) &&
            (hint == HintMsg.Remove || hint == HintMsg.Target))
            return SelectEffectTarget(cards, min, max, false);

        if (chain.IsActivateCode(CardId.BlackLusterSoldierSoldierOfLightAndDarkness) &&
            (hint == HintMsg.Remove || hint == HintMsg.Target))
        {
            ClientCard problematic = Util.GetProblematicEnemyCard(0, true);
            if (problematic != null && cards.Contains(problematic))
                return SelectNonOverlappingTarget(cards, min, max,
                    new List<ClientCard> { problematic });
            return SelectNonOverlappingTarget(cards, min, max,
                cards.Where(c => c.Controller == 1)
                    .OrderByDescending(c => c.IsFaceup())
                    .ThenByDescending(c => c.GetDefensePower()));
        }

        if (chain.IsActivateCode(CardId.TheFallenTheVirtuous) && hint is HintMsg.Destroy or HintMsg.Target)
            return SelectFallenTarget(prompt);
        return null;
    }

    private IList<ClientCard> SelectResolutionCard(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        // 使用发动时的卡号快照，卡片移动或异画别名不影响后续询问。
        if (chain.IsActivateCode(CardId.MindShuffle))
            return SelectMindShuffleCard(prompt);
        if (chain.IsActivateCode(CardId.FydraulisHarmonia))
            return SelectFydraulisCard(prompt);
        if (chain.IsActivateCode(CardId.SpellShatteringSword))
            return SelectSpellShatteringSwordCard(prompt);
        if (chain.IsActivateCode(CardId.BlackChaos) && hint is HintMsg.Set or HintMsg.ToField or HintMsg.AddToHand)
            return SelectBlackChaosSupport(prompt);

        return hint switch
        {
            HintMsg.AddToHand => SelectSearch(chain, prompt),
            HintMsg.Confirm when chain.IsActivateCode(CardId.RaggedRecordsOfRites)
                => SelectPreferredIds(cards, min, max, CardId.LightAndDarknessRitual),
            HintMsg.SpSummon => SelectSummon(chain, prompt),
            HintMsg.Set => SelectBackRow(chain, prompt),
            HintMsg.ToGrave => SelectGraveCost(chain, prompt),
            HintMsg.Discard when chain.IsActivateCode(CardId.CelticMystic)
                => SelectCelticMysticDiscardCards(cards, min, max),
            HintMsg.Discard when chain.IsActivateCode(CardId.BlackSkullDragonTheArchfiendDragonOfUnity)
                => SelectBlackSkullDragonDiscardCard(cards, min, max),
            HintMsg.ToDeck when chain.IsActivateCode(CardId.SkullArchfiendOfChaos)
                => SelectSkullArchfiendRecycleCards(cards, min, max),
            HintMsg.ReturnToHand when chain.IsActivateCode(CardId.SpatialTrunade)
                => SelectSpatialTrunadeTargets(prompt),
            HintMsg.ToDeck or HintMsg.Target or HintMsg.Destroy or HintMsg.Remove => SelectRemoval(chain, prompt),
            _ => null
        };
    }
}
