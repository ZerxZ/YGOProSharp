namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool AreaZeroSetForJammingWaves()
    {
        bool shouldSet = Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && EmptyMainMonsterZone() &&
            GetSpellCountInGrave() <= 2 && Bot.HasInHand(CardId.JammingWaves) &&
            Bot.HasInDeck(CardId.Raye) && !Enemy.GetSpells().Any(card => card.IsFacedown());
        if (shouldSet)
            AreaZeroSetForJamming = true;
        return shouldSet;
    }

    private bool AreaZeroEffect()
    {
        if (Card.Location == CardLocation.Hand)
            return Bot.GetFieldSpellCard() == null;
        if (Card.IsFacedown())
            return !AreaZeroSetForJamming;
        if (Card.Location == CardLocation.Grave)
        {
            return Bot.GetMonsterCount() == 0 || !EmptyMainMonsterZone() || Duel.Player == 1;
        }

        if (Card.Location != CardLocation.SpellZone && Card.Location != CardLocation.FieldZone)
            return false;

        var target = FindAreaZeroTarget();
        if (target == null)
            return false;
        AI.SelectCard(target);
        return true;
    }

    private ClientCard FindAreaZeroTarget()
    {
        var mainMonsters = Bot.GetMonstersInMainZone();
        if (HasUsefulBlockedSkyStrikerSpell() || Duel.Phase == DuelPhase.Main2)
        {
            var material = mainMonsters.FirstOrDefault(ControlledEnemyCards.Contains) ??
                mainMonsters.Where(IsDisposableMonster).MinBy(GetLinkMaterialValue);
            if (material != null)
                return material;
        }
        if (mainMonsters.Count == 1 && mainMonsters[0].IsCode(CardId.Raye) &&
            Bot.GetMonstersExtraZoneCount() == 0 && HasAvailableRayeExtraDeckTarget())
            return mainMonsters[0];

        if (Duel.Phase != DuelPhase.Main2 && !SetWhenHandIsFull())
            return null;
        return Bot.GetSpells().FirstOrDefault(card => card != Card && card.IsSpell() &&
            !card.IsCode(CardId.Multirole, CardId.Engage, CardId.WidowAnchor, CardId.HornetDrones, CardId.SharkCannon));
    }
}
