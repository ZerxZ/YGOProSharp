namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    private readonly List<int> notToBeTrapTargetList = new List<int>{
            72144675, 86188410, 41589166, 11443677, 72566043, 1688285, 59071624, 6511113, 48183890, 952523, 22423493, 73639099
        };
    private readonly List<int> notToDestroySpellTrap = new List<int> { 50005218, 6767771 };

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        var targets = GetProblematicEnemyCardList(canBeTarget, selfType: selfType);
        return AppendNormalTargets(targets, enemySetThisTurn, c =>
            IsAvailableEnemyTarget(c, canBeTarget, ignoreCurrentDestroy, selfType));
    }

    private bool IsAvailableEnemyTarget(ClientCard card, bool canBeTarget, bool ignoreCurrentDestroy, CardType selfType) =>
        (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(card)) && CheckCanBeTargeted(card, canBeTarget, selfType);

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        return ChooseThreateningMonster(attack, c =>
            IsAvailableEnemyTarget(c, canBeTarget, ignoreCurrentDestroy, selfType), _ => true);
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        bool Eligible(ClientCard c) => IsAvailableEnemyTarget(c, canBeTarget, true, selfType);
        return RankEnemyThreats(ignoreSpells, Eligible, Eligible, c => Eligible(c) && !notToDestroySpellTrap.Contains(c.Id));
    }

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType)
    {
        if (!canBeTarget)
            return true;
        if (card == null || card.IsShouldNotBeTarget())
            return false;
        if ((selfType & CardType.Monster) != 0 && card.IsShouldNotBeMonsterTarget())
            return false;
        if ((selfType & (CardType.Spell | CardType.Trap)) != 0 && card.IsShouldNotBeSpellTrapTarget())
            return false;
        return (selfType & CardType.Trap) == 0 || card.IsDisabled() || !notToBeTrapTargetList.Contains(card.Id);
    }

    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false) =>
        DangerousGraveCards(onlyMonster);

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0)
    {
        var threat = GetProblematicEnemyMonster(0, canBeTarget, ignoreCurrentDestroy, selfType);
        if (threat != null && (!onlyFaceup || threat.IsFaceup()))
            return threat;
        var monsters = Enemy.GetMonsters().Where(c => IsAvailableEnemyTarget(c, canBeTarget, ignoreCurrentDestroy, selfType)).ToList();
        var faceup = monsters.Where(c => c.IsFaceup()).MaxBy(c => c.Attack);
        if (faceup != null || onlyFaceup || monsters.Count == 0)
            return faceup;
        return Util.ShuffleList(monsters)[0];
    }
}
