namespace WindBot.Game.AI.Decks;

public partial class ST1732Executor
{
    private bool MindControlEffect() => SelectTarget(Util.GetBestEnemyMonster());

    private static readonly int[] RevivalPriority =
    [
        CardId.DecodeTalker,
        CardId.EncodeTalker,
        CardId.TriGateWizard,
        CardId.BinarySorceress,
        CardId.Honeybot,
        CardId.DualAssembloom,
        CardId.BootStagguard,
        CardId.BalancerLord,
        CardId.ROMCloudia,
        CardId.Linkslayer,
        CardId.RAMClouder
    ];

    private bool MonsterRebornEffect()
    {
        int[] targets = [.. RevivalPriority, CardId.Backlinker, CardId.Kleinant];
        if (!Bot.HasInGraveyard(targets))
            return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool MoonMirrorShieldEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return Bot.LifePoints > 500;
        return SelectTarget(Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup()));
    }

    private bool SelectTarget(ClientCard target)
    {
        if (target == null)
            return false;
        AI.SelectCard(target);
        return true;
    }

    private bool CynetUniverseEffect()
    {
        if (Card.Location == CardLocation.Hand)
            return DefaultField();
        return SelectTarget(Enemy.Graveyard.FirstOrDefault(c => c.IsMonster()));
    }

    private bool CynetBackdoorEffect()
    {
        bool validPhase = Duel.Player == 0
            ? Duel.Phase == DuelPhase.Main2
            : Duel.Phase is DuelPhase.BattleStart or DuelPhase.End;
        if (!validPhase || !UniqueFaceupSpell() || !SelectTarget(FindBackdoorTarget()))
            return false;

        AI.SelectNextCard(CardId.ROMCloudia, CardId.BalancerLord, CardId.Kleinant, CardId.Draconnet, CardId.Backlinker);
        return true;
    }

    private ClientCard FindBackdoorTarget()
    {
        var monsters = Bot.GetMonsters().Where(c => c.IsFaceup()).ToList();
        return Bot.GetMonstersInExtraZone().FirstOrDefault(c => c.IsFaceup() && c.Attack > 1000)
            ?? monsters.FirstOrDefault(c => c.IsCode(CardId.BalancerLord))
            ?? monsters.FirstOrDefault(c => c.Attack >= 1700);
    }
}
