namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private bool _aleisterSearchedInvocation;
    private readonly HashSet<int> _horusSpecialSummonedThisTurn = new HashSet<int>();
    private bool _purpleNightfallSummoned;
    private bool _indigoEclipseSummoned;
    private bool _kingsSarcophagusBattleEffectUsed;
    private bool _zombieVampireEffectUsed;

    public override bool OnSelectHand()
    {
        return true; // 始终先手
    }

    public override void OnNewTurn()
    {
        _aleisterSearchedInvocation = false;
        _horusSpecialSummonedThisTurn.Clear();
        _purpleNightfallSummoned = false;
        _indigoEclipseSummoned = false;
        _kingsSarcophagusBattleEffectUsed = false; // 实际上不是卡名一回合一次，不过Bot一般不会同时场上多张
        _zombieVampireEffectUsed = false;
        base.OnNewTurn();
    }

    // 战斗力预估：王之棺可以处理战斗对象，手牌阿莱斯特可以让梅尔卡巴上升 1000
    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!_kingsSarcophagusBattleEffectUsed
            && attacker.IsCode(HorusMonsterIds)
            && Bot.HasInSpellZone(CardId.KingsSarcophagus, true, true)
            && !defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            attacker.RealPower = 9999;
            if (defender.IsMonsterInvincible())
                return true;
        }

        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.IsCode(CardId.InvokedMechaba)
                && Bot.HasInHand(CardId.AleisterTheInvoker))
            {
                attacker.RealPower = attacker.Attack + 1000;
            }
        }
        return base.OnPreBattleBetween(attacker, defender);
    }
}
