namespace WindBot.Game.AI;

public partial class AIUtil
{
    public int GetTotalAttackingMonsterAttack(int player) =>
        Duel.Fields[player].MonsterZone
            .Where(m => m != null && (m.IsAttack() || m.IsMonsterAttackWhileInDefPos()))
            .Sum(m => m.GetAttackPower());

    // 战力比较仅使用已知的怪兽。实际选取对象允许按卡组要求回退到里侧卡。
    private static IEnumerable<ClientCard> Combatants(ClientField field, bool onlyATK) =>
        field.MonsterZone.KnownMonsters().Where(card => !onlyATK || card.IsAttack());

    public int GetBestPower(ClientField field, bool onlyATK = false) =>
        Combatants(field, onlyATK).Max(card => (int?)card.GetDefensePower()) ?? -1;

    public int GetBestAttack(ClientField field) => GetBestPower(field, true);

    public bool IsOneEnemyBetterThanValue(int value, bool onlyATK) =>
        Combatants(Enemy, onlyATK).Any(card => card.GetDefensePower() > value);

    public bool IsAllEnemyBetterThanValue(int value, bool onlyATK)
    {
        bool found = false;
        foreach (var card in Enemy.MonsterZone.KnownMonsters())
        {
            if (onlyATK && !card.IsAttack() || card.GetDefensePower() <= value)
                return false;
            found = true;
        }
        return found;
    }

    public bool IsEnemyBetter(bool onlyATK, bool all) =>
        all ? IsAllEnemyBetter(onlyATK) : IsOneEnemyBetter(onlyATK);

    public bool IsOneEnemyBetter(bool onlyATK = false) =>
        IsOneEnemyBetterThanValue(GetBestPower(Bot, onlyATK), onlyATK);

    public bool IsAllEnemyBetter(bool onlyATK = false) =>
        IsAllEnemyBetterThanValue(GetBestPower(Bot, onlyATK), onlyATK);

    public ClientCard GetBestBotMonster(bool onlyATK = false) =>
        Combatants(Bot, onlyATK).MaxBy(card => card.GetDefensePower());

    public ClientCard GetWorstBotMonster(bool onlyATK = false) =>
        Combatants(Bot, onlyATK).MinBy(card => card.GetDefensePower());

    public ClientCard GetWorstEnemyMonster(bool onlyATK = false) =>
        Combatants(Enemy, onlyATK).MinBy(card => card.GetDefensePower());

    public ClientCard GetOneEnemyBetterThanValue(int value, bool onlyATK = false, bool canBeTarget = false) =>
        Combatants(Enemy, onlyATK).FirstOrDefault(card => card.GetDefensePower() >= value
            && (!canBeTarget || !card.IsShouldNotBeTarget()));

    public ClientCard GetOneEnemyBetterThanMyBest(bool onlyATK = false, bool canBeTarget = false) =>
        GetOneEnemyBetterThanValue(GetBestPower(Bot, onlyATK), onlyATK, canBeTarget);

    public ClientCard GetProblematicEnemyCard(int attack = 0, bool canBeTarget = false) =>
        FindThreat(attack, canBeTarget, includeSpells: true);

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false) =>
        FindThreat(attack, canBeTarget, includeSpells: false);

    private ClientCard FindThreat(int attack, bool canBeTarget, bool includeSpells) =>
        Enemy.MonsterZone.GetFloodgate(canBeTarget)
        ?? (includeSpells ? Enemy.SpellZone.GetFloodgate(canBeTarget) : null)
        ?? Enemy.MonsterZone.GetDangerousMonster(canBeTarget)
        ?? Enemy.MonsterZone.GetInvincibleMonster(canBeTarget)
        ?? GetOneEnemyBetterThanValue(attack == 0 ? GetBestAttack(Bot) : attack, true, canBeTarget);

    public ClientCard GetProblematicEnemySpell() => Enemy.SpellZone.GetFloodgate();

    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false) =>
        GetBestEnemyMonster(onlyFaceup, canBeTarget) ?? BestSpell(onlyFaceup, canBeTarget);

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false)
    {
        var threat = GetProblematicEnemyMonster(0, canBeTarget);
        if (threat != null && (!onlyFaceup || threat.IsFaceup()))
            return threat;
        var best = Enemy.MonsterZone.GetHighestAttackMonster(canBeTarget);
        if (best != null || onlyFaceup)
            return best;
        return Enemy.MonsterZone.FirstOrDefault(c => c != null && (!canBeTarget || !c.IsShouldNotBeTarget()));
    }

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false) => BestSpell(onlyFaceup, canBeTarget: false);

    private ClientCard BestSpell(bool onlyFaceup, bool canBeTarget)
    {
        var floodgate = Enemy.SpellZone.GetFloodgate(canBeTarget);
        if (floodgate != null)
            return floodgate;

        ClientCard fallback = null;
        foreach (var spell in Enemy.SpellZone)
        {
            if (spell == null || canBeTarget && spell.IsShouldNotBeTarget())
                continue;
            if (spell.IsFaceup() && spell.HasType(CardType.Continuous | CardType.Field))
                return spell;
            fallback ??= spell;
        }
        return onlyFaceup ? null : fallback;
    }
}
