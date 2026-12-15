namespace WindBot.Game.AI.Decks;

public partial class BlueEyesMaxDragonExecutor
{
    private void QueueMelodySearch() =>
        AI.SelectNextCard(CardId.BlueEyesChaosMaxDragon, CardId.BlueEyesChaosMaxDragon, CardId.BlueEyesAlternativeWhiteDragon);

    private int SelectManjuSearch()
    {
        int talismandra = InHand(CardId.DeviritualTalismandra);
        int candoll = InHand(CardId.DevirrtualCandoll);
        int dragons = InHand(CardId.BlueEyesChaosMaxDragon);
        int chaos = InHand(CardId.ChaosForm);
        int rituals = chaos + InHand(CardId.AdvancedRitualArt);
        int spell = PreferredRitualSpell();
        bool hasDragon = Bot.HasInDeck(CardId.BlueEyesChaosMaxDragon);

        if (talismandra >= 2 && hasDragon) return CardId.BlueEyesChaosMaxDragon;
        if ((candoll >= 2 || dragons >= 2) && spell != 0) return spell;
        if (rituals >= 2 && hasDragon) return CardId.BlueEyesChaosMaxDragon;
        if (candoll + talismandra > 1)
        {
            if (dragons > 0 && spell != 0) return spell;
            if (rituals > 0 && hasDragon) return CardId.BlueEyesChaosMaxDragon;
        }
        if (chaos > 0 && spell != 0) return spell;
        if (talismandra > 0 && hasDragon) return CardId.BlueEyesChaosMaxDragon;
        if (spell != 0) return spell;
        return hasDragon ? CardId.BlueEyesChaosMaxDragon : 0;
    }

    private bool TheMelodyOfAwakeningDragoneff()
    {
        if (!Bot.HasInDeck(CardId.BlueEyesChaosMaxDragon)) return false;
        if (InHand(CardId.TheMelodyOfAwakeningDragon) >= 2) AI.SelectCard(CardId.TheMelodyOfAwakeningDragon);
        else if (Bot.HasInHand(CardId.BlueEyesWhiteDragon)) AI.SelectCard(CardId.BlueEyesWhiteDragon);
        else return false;
        QueueMelodySearch();
        return true;
    }

    private bool TheMelodyOfAwakeningDragoneffsecond()
    {
        if (!RitualArtCanUse() || !Bot.HasInDeck(CardId.BlueEyesChaosMaxDragon)
            || Bot.HasInHand(CardId.BlueEyesChaosMaxDragon) || Bot.Hand.Count < 3) return false;

        // 只排入一张弃牌，保留唯一的高等仪式术以及正在发动的旋律。
        var cost = InHand(CardId.AdvancedRitualArt) >= 2
            ? Bot.Hand.First(c => c.IsCode(CardId.AdvancedRitualArt))
            : Bot.Hand.FirstOrDefault(c => c != Card && !c.IsCode(CardId.AdvancedRitualArt));
        if (cost == null) return false;
        AI.SelectCard(cost);
        QueueMelodySearch();
        return true;
    }

    private bool TenTousandHandseff()
    {
        // 一次检索只提交一个目标，避免提前占用下一次询问。
        int target = SelectManjuSearch();
        if (target == 0) return false;
        AI.SelectCard(target);
        return true;
    }
}
