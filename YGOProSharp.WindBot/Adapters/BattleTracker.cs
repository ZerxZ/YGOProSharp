using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>只跟踪一次攻击宣言。引擎发来实际目标或要求卷回时，按当时的公开局面重新检查。</summary>
internal sealed class BattleTracker(Duel duel)
{
    private ClientCard _attacker;
    private ClientCard _target;
    private BotAttackIntent _intent;
    private bool _announced;
    private bool _choosingTarget;

    internal void Propose(ClientCard attacker, BotAttackIntent intent)
    {
        _attacker = attacker;
        _intent = intent;
        _target = intent.TargetSlot is int slot ? duel.GetCard(1, CardLocation.MonsterZone, slot) : null;
        _announced = false;
        _choosingTarget = true;
    }

    private bool Active => _attacker is { Controller: 0, Location: CardLocation.MonsterZone, HasAttack: true }
        && _attacker.IsFaceup() && ReferenceEquals(_attacker, duel.GetCard(0, CardLocation.MonsterZone, _attacker.Sequence));

    internal ImmutableArray<int>? PickTarget(ClassicCardPrompt prompt, ISet<ClientCard> rejected)
    {
        if (!_choosingTarget || !Active)
            return null;
        _choosingTarget = false;
        if (prompt.Min != 1 || prompt.Max != 1)
            return null;
        var candidates = new BotMonster[prompt.Cards.Length];
        for (int i = 0; i < candidates.Length; i++)
        {
            var entry = prompt.Cards[i];
            if (duel.GetLocalPlayer(entry.Controller) != 1 || entry.Location != CardLocation.MonsterZone)
                return null;
            // 检查本次询问的表示形式和卡号，不能把旧快照里的对手暗牌当作公开目标。
            var card = duel.GetCard(1, entry.Location, entry.Sequence);
            if (card != null && entry.Code > 0 && card.Id == entry.Code && entry.Parameter == card.Position)
                candidates[i] = BotPerspective.Monster(card);
        }
        var intent = SameTarget() ? _intent : _intent with { TargetSlot = null };
        if (intent.PickTarget(_attacker.Attack, duel.Fields[1].LifePoints, candidates) is int index)
            return [index];
        if (!prompt.Cancelable)
            return null;
        Cancel(rejected);
        return ImmutableArray<int>.Empty;
    }

    // 无论首次决策还是重试时取消，都不在相同战斗菜单反复尝试该攻击者。
    internal void Cancel(ISet<ClientCard> rejected)
    {
        if (Active)
            rejected.Add(_attacker);
        Reset();
    }

    internal bool? Direct()
    {
        if (!_choosingTarget || !Active)
            return null;
        bool direct = _intent.Direct || _attacker.Attack >= duel.Fields[1].LifePoints
            || !SameTarget() || BotBattlePlan.Damage(_attacker.Attack, BotPerspective.Monster(_target)) == null;
        _choosingTarget = !direct;
        return direct;
    }

    private bool SameTarget() => _intent.TargetSlot is int slot && _target != null
        && ReferenceEquals(_target, duel.GetCard(1, CardLocation.MonsterZone, slot));

    internal void Announced(ClientCard card)
    {
        if (!ReferenceEquals(card, _attacker) || !Active)
            Reset();
        else
        {
            _announced = true;
            _choosingTarget = false;
        }
    }

    internal bool? Replay()
    {
        if (!_announced || !Active || !ReferenceEquals(duel.Fields[0].BattlingMonster, _attacker))
            return null;
        var targets = duel.Fields[1].GetMonsters();
        var visible = targets.Select(BotPerspective.Monster).ToArray();
        int? index = new BotAttackIntent().PickTarget(_attacker.Attack, duel.Fields[1].LifePoints, visible);
        if (_attacker.Attack <= 0 || targets.Count > 0 && !index.HasValue)
        {
            Reset();
            return false;
        }
        // 卷回不一定再次发送 MSG_ATTACK。允许下一次卷回，但目标询问只能用一次。
        _choosingTarget = index.HasValue;
        _target = index is int i ? targets[i] : null;
        _intent = new BotAttackIntent(index, _target?.Sequence, 0, 0, 0);
        return true;
    }

    internal void Moved(ClientCard card)
    {
        if (ReferenceEquals(card, _attacker))
            Reset();
        else if (ReferenceEquals(card, _target))
            _target = null;
    }

    internal void Reset()
    {
        _attacker = _target = null;
        _announced = _choosingTarget = false;
        _intent = default;
    }
}
