namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool CrusadiaArboriaSummon()
    {
        return !Bot.GetMonsters().Any(card => card.IsFaceup() && card.IsTuner());
    }

    private bool CrystronNeedlefiberSummon()
    {
        if (JetSynchronUsed && !Bot.HasInMonstersZone(CardId.MechaPhantomBeastOLion))
            return false;
        List<int> materials = new List<int>{
            CardId.Sangan,
            _CardId.GamecieltheSeaTurtleKaiju,
            CardId.PredaplantVerteAnaconda,
            CardId.SalamangreatAlmiraj,
            CardId.LinkSpider,
            CardId.MaxxC,
            CardId.MechaPhantomBeastToken,
            CardId.AquamancerOfTheSanctuary,

            CardId.CrusadiaArboria,
            CardId.MechaPhantomBeastOLion,
            CardId.JetSynchron,
            CardId.AshBlossomJoyousSpring,
            CardId.EffectVeiler
        };
        if (!Bot.HasInMonstersZone(CardId.BraveToken) || !Bot.HasInMonstersZone(CardId.WanderingGryphonRider))
        {
            materials.Add(CardId.BraveToken);
            materials.Add(CardId.WanderingGryphonRider);
        }
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials)) >= 2)
        {
            AI.SelectMaterials(materials);
            return true;
        }
        return false;
    }

    private bool CrystronNeedlefiberEffect()
    {
        if (Duel.Player == 0)
            AI.SelectCard(CardId.JetSynchron, CardId.MechaPhantomBeastOLion, CardId.EffectVeiler);
        else
            AI.SelectCard(Enemy.GetSpells().Any(IsWonderMagicianTarget) ? CardId.TGWonderMagician : CardId.CoralDragon);
        return true;
    }

    private static bool IsWonderMagicianTarget(ClientCard card) =>
        card.IsFacedown() || card.HasType(CardType.Continuous | CardType.Field | CardType.Equip);
    private bool TGWonderMagicianEffect() =>
        Util.GetProblematicEnemySpell() != null || Enemy.GetSpells().Any(IsWonderMagicianTarget);
}
