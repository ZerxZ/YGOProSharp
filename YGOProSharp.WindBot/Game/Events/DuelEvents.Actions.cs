namespace WindBot.Game;

internal sealed partial class DuelEvents
{
    private void OnSummoning(BinaryReader packet, GameMessage msg)
    {
        bool special = msg == GameMessage.SpSummoning;
        if (msg == GameMessage.FlipSummoning)
            _ai.Summons?.Reset();
        _duel.LastSummonedCards.Clear();
        // 逐张选择可能经过多次询问，直到特召开始才清理素材预选。
        if (special)
            _ai.CleanSelectMaterials();

        int code = packet.ReadInt32();
        var address = ReadAddress(packet);
        var card = address.Resolve(_duel);
        if (card != null)
            _duel.SummoningCards.Add(card);
        _duel.LastSummonPlayer = address.Player;
        if (special && _ai.EffectPlans?.Materials != null)
            _ai.EffectPlans.SkipSelection();
        _ai.Summons?.Announced(special ? BotActionKind.SpecialSummon : BotActionKind.Summon, card, code);
        if (special)
            _ai.OnSpSummoning();
        else if (msg == GameMessage.Summoning)
            _ai.OnSummoning();
    }

    private void OnSummoned(bool special)
    {
        _ai.Summons?.Completed(special ? BotActionKind.SpecialSummon : BotActionKind.Summon);
        foreach (var card in _duel.SummoningCards)
        {
            if (card == null)
                continue;
            if (special)
                card.IsSpecialSummoned = true;
            _duel.LastSummonedCards.Add(card);
        }
        if (special)
            _ai.OnSpSummoned();
        _duel.SummoningCards.Clear();
    }

    private void OnAttack(BinaryReader packet)
    {
        var attacker = ReadAddress(packet);
        var target = ReadAddress(packet);
        var attacking = attacker.Resolve(_duel);
        var defending = target.Resolve(_duel);
        if (_debug)
            Logger.WriteLine($"({attacking?.Name ?? "UnknownCard"} attack {defending?.Name ?? "directly"})");

        int player = attacking?.Controller ?? attacker.Player;
        if ((uint)player <= 1u)
        {
            _duel.Fields[player].BattlingMonster = attacking;
            _duel.Fields[1 - player].BattlingMonster = defending;
            _duel.Fields[1 - player].UnderAttack = true;
        }
        _ai.OnAttack();
        if (target.Location == 0 && attacker.Player != 0 && attacking != null)
            _ai.OnDirectAttack(attacking);
    }

    private void OnBattleEnded()
    {
        _ai.Battles?.Reset();
        _duel.Fields[0].UnderAttack = false;
        _duel.Fields[1].UnderAttack = false;
    }
}
