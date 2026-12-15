namespace WindBot.Game.AI.Decks;

public partial class VoicelessExecutor
{
    public void SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false, List<int> avoid_list = null) =>
        ChooseSpellTrapZone(card, avoid_Impermanence, avoid_list);

    public bool NegatedCheck(bool disablecheck = true)
    {
        if ((Card.IsSpell() || Card.IsTrap()) && SpellNegatable())
            return true;
        if (DefaultCheckWhetherCardIdIsNegated(Card.GetOriginCode()))
            return true;
        if (Card.IsMonster() && Card.Location == CardLocation.MonsterZone && Card.IsDefense() &&
            DefaultCheckWhetherNumber41IsActive())
            return true;
        return disablecheck && Card.IsDisabled();
    }

    public int CheckCalledbytheGrave(int id) => GetCalledbytheGraveIdCount(id);

    // activate of CalledbytheGrave

    public bool CalledByEffect()
    {
        if (NegatedCheck())
            return false;
        var target = Duel.LastChainPlayer == 1
            ? FindCalledByChainTarget()
            : CheckDangerousCardinEnemyGrave(true).FirstOrDefault();
        if (target == null)
            return false;
        if (Card.Location != CardLocation.SpellZone)
            SelectSTPlace(Card, true);
        // 已无效卡名及持续回合由基类在确认除外时登记，发动被无效时不留记录。
        AI.SelectCard(target);
        return true;
    }

    private ClientCard FindCalledByChainTarget()
    {
        var monsters = Enemy.Graveyard.Where(c => c.IsMonster()).ToList();
        if (Util.GetLastChainCard() is { } last && last.IsMonster())
        {
            int code = last.GetOriginCode();
            if (code == 0 || DefaultCheckWhetherCardIdIsNegated(code))
                return null;
            var matching = monsters.FirstOrDefault(c => c.GetOriginCode() == code);
            if (matching != null)
                return matching;
        }

        return monsters.FirstOrDefault(Duel.ChainTargets.Contains) ??
            (Duel.ChainTargets.Contains(Card) ? monsters.MaxBy(c => c.Attack) : null);
    }

    public virtual List<ClientCard> CheckDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        return new List<ClientCard>();
    }

    public bool SpellNegatable(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);
}
