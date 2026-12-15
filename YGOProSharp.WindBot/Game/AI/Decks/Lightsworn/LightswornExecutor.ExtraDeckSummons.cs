namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool EvilswarmExcitonKnightSummon()
    {
        return DefaultEvilswarmExcitonKnightSummon() && SelectXyzMaterials(4);
    }

    private bool TrishulaSummon() => HasTrishulaTargets() && SelectSynchroMaterials(9, 2);
    private bool Number101SilentHonorARKSummon() => SpecialSummonedAttackers().Any() && SelectXyzMaterials(4);

    private bool CastelSummon()
    {
        return Util.GetProblematicEnemyCard() != null && SelectXyzMaterials(4);
    }

    private bool MichaelSummon()
    {
        if (Bot.LifePoints <= 1000 || Enemy.GetFieldCount() == 0)
            return false;

        return SelectSynchroMaterials(
            7,
            1,
            null,
            card => card.HasAttribute(CardAttribute.Light));
    }

    private bool ScarlightRedDragonArchfiendSummon()
    {
        return DefaultScarlightRedDragonArchfiendSummon() &&
            SelectSynchroMaterials(8, 1);
    }

    private bool Number39UtopiaSummon() => SelectXyzMaterials(4, defenseOnly: !DefaultNumberS39UtopiaTheLightningSummon());

    private bool NaturiaBeastSummon()
    {
        if (!ShouldMillCards())
            return false;

        return SelectSynchroMaterials(
            5,
            1,
            card => card.HasAttribute(CardAttribute.Earth),
            card => card.HasAttribute(CardAttribute.Earth));
    }

    private bool PSYFramelordZetaSummon() => SpecialSummonedAttackers().Any() && SelectSynchroMaterials(7, 1);

    private bool PSYFramelordOmegaSummon()
    {
        return (Util.IsTurn1OrMain2() || Enemy.GetHandCount() >= 3) &&
            SelectSynchroMaterials(8, 1);
    }

    private bool MinervaTheExaltedSummon()
    {
        return !_minervaTheExaltedUsed &&
            !Bot.HasInMonstersZone(CardId.MinervaTheExalted) &&
            ShouldMillCards() &&
            SelectXyzMaterials(4);
    }

    private bool DanteSummon()
    {
        return ShouldMillCards() &&
            SelectXyzMaterials(3);
    }
}
