using System.Collections.Immutable;
using YGOProSharp.Core;
using static WindBot.Game.BattlePhaseAction;

namespace WindBot.Game;

public class BattlePhase
{
    public IList<ClientCard> AttackableCards { get; private set; } = [];
    public IList<ClientCard> ActivableCards { get; private set; } = [];
    public IList<int> ActivableDescs { get; private set; } = [];
    public IList<int> ActivableIndexes { get; private set; } = [];
    public bool CanMainPhaseTwo { get; set; }
    public bool CanEndPhase { get; set; }

    // 战斗询问不丢弃候选。攻击序号与原包一一对应，直攻许可按项读取。
    private ImmutableArray<ClassicBattleCard> _attackers = [];

    internal BattlePhaseAction Activation(int choice)
    {
        if (choice < ActivableIndexes.Count)
            return new(BattleAction.Activate, ActivableIndexes[choice]);
        // 本地构造的旧菜单可直接在卡片上提供非零下标。
        int legacy = ActivableCards[choice].ActionIndex[(int)BattleAction.Activate];
        return new(BattleAction.Activate, legacy != 0 ? legacy : choice);
    }

    internal bool CanAttackDirectly(int choice) =>
        choice < _attackers.Length ? _attackers[choice].CanDirectAttack : AttackableCards[choice].CanDirectAttack;

    internal BattlePhaseAction Attack(int choice) => new(BattleAction.Attack, choice);

    internal BattlePhaseAction Attack(ClientCard attacker, bool direct)
    {
        // 旧执行器只返回卡片。按引用找回本轮候选，直攻时优先选择有直攻许可的一项。
        int first = -1;
        for (int i = 0; i < _attackers.Length && i < AttackableCards.Count; i++)
        {
            if (AttackableCards[i] != attacker)
                continue;
            if (!direct || CanAttackDirectly(i))
                return Attack(i);
            if (first < 0)
                first = i;
        }
        return first >= 0 ? Attack(first) : new(BattleAction.Attack, attacker.ActionIndex);
    }

    internal static BattlePhase FromPrompt(ActionCards resolver, ClassicBattlePrompt prompt)
    {
        resolver.BeginBattle();
        var battle = new BattlePhase
        {
            _attackers = prompt.Attackers,
            CanMainPhaseTwo = prompt.CanMainPhaseTwo,
            CanEndPhase = prompt.CanEnd
        };

        for (int i = 0; i < prompt.Effects.Length; i++)
        {
            var effect = prompt.Effects[i];
            var card = Resolve(effect);
            card.ActionIndex[(int)BattleAction.Activate] = i;
            battle.ActivableCards.Add(card);
            battle.ActivableDescs.Add(effect.Description);
            battle.ActivableIndexes.Add(i);
        }

        for (int i = 0; i < prompt.Attackers.Length; i++)
        {
            var entry = prompt.Attackers[i];
            var card = Resolve(entry);
            card.ActionIndex[(int)BattleAction.Attack] = i;
            card.CanDirectAttack |= entry.CanDirectAttack;
            card.Attacked = false;
            battle.AttackableCards.Add(card);
        }
        return battle;

        ClientCard Resolve(ClassicBattleCard entry) =>
            resolver.Command(entry.Code, entry.Controller, entry.Location, entry.Sequence, allowMissing: true);
    }
}
