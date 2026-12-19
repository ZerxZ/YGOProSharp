namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private IList<ClientCard> SelectActivation(ClientCard current, CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (current.IsCode(XYZs.DarkRebellionXyzDragon)
            && cards.Any(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone))
            return SelectDarkRebellionTarget(prompt);
        if (hint == HintMsg.RemoveXyz && current.IsCode(Monsters.TimeThiefWinder, Monsters.TimeThiefBezelShip,
            XYZs.TimeThiefPerpetua, XYZs.DarkRebellionXyzDragon))
            return SelectXyzDetachMaterial(cards, min, max);
        if (hint == HintMsg.Target)
        {
            if (current.IsCode(Spells.TimeThiefStartup, Traps.TimeThiefFlyBack, Monsters.TimeThiefBezelShip))
                return SelectXyzToReceiveMaterial(cards, min, max);
            if (current.IsCode(XYZs.TimeThiefPerpetua))
                return cards.Any(c => c.Location == CardLocation.Grave)
                    ? SelectPerpetuaRevival(prompt)
                    : SelectXyzToReceiveMaterial(cards, min, max);
        }
        if (hint == HintMsg.Faceup && current.IsCode(Spells.TimeThiefHack))
        {
            ClientCard target = cards
                .Where(card => card.Controller == 0 && card.HasType(CardType.Xyz))
                .OrderByDescending(card => card.Attack + card.Overlays.Count * 300)
                .FirstOrDefault();
            return SelectOneCard(target, cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectResolution(ChainInfo chain, CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (chain.IsActivateCode(Monsters.TimeThiefRegulator) && hint == HintMsg.SpSummon && min == 2)
            return SelectRegulatorPair(prompt);
        if (chain.IsActivateCode(Monsters.TimeThiefWinder) && hint == HintMsg.AddToHand)
            return SelectWinderSearch(prompt);
        if (chain.IsActivateCode(Spells.TimeThiefStartup))
        {
            if (hint == HintMsg.SpSummon) return SelectStartupSummon(prompt);
            if (hint == HintMsg.XyzMaterial && min == 3) return SelectStartupMaterials(prompt);
        }
        if (chain.IsActivateCode(XYZs.TimeThiefRedoer))
        {
            if (hint == HintMsg.RemoveXyz) return SelectRedoerMaterials(chain.RelatedCard, prompt);
            if (hint == HintMsg.ToDeck) return SelectRedoerReturn(prompt);
        }
        if (hint == HintMsg.XyzMaterial && chain.IsActivateCode(XYZs.TimeThiefPerpetua,
            Traps.TimeThiefFlyBack, Monsters.TimeThiefBezelShip))
            return SelectAttachTarget(prompt);
        if (chain.IsActivateCode(Traps.TimeThiefRetrograte) && hint == HintMsg.Faceup)
            return SelectXyzToReceiveMaterial(cards, min, max);
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectDarkRebellionTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard target = Util.GetProblematicEnemyMonster(0, true);
        if (target == null || !cards.Contains(target))
        {
            target = cards
                .Where(card => card.Controller == 1 && card.IsMonster())
                .OrderByDescending(card => card.Attack)
                .FirstOrDefault();
        }
        return SelectOneCard(target, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        if (Duel.GetCurrentChainCard() is { Controller: 0 } current)
            return SelectActivation(current, prompt);
        if (Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain)
            return SelectResolution(chain, prompt);
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectOneCard(ClientCard target, IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = new List<ClientCard>();
        if (target != null)
            selected.Add(target);
        return Util.CheckSelectCount(selected, cards, min, max);
    }
}
