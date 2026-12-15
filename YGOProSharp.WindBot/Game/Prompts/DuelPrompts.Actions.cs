using WindBot.Game.AI;
using YGOProSharp.Core;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private void OnSelectIdleCmd(BinaryReader packet)
    {
        if (!ClassicIdlePrompt.TryRead(packet, out var options, out var cards))
        {
            Reject("主要阶段询问不完整或没有可用命令");
            return;
        }

        if (!_ai.IsTag)
            _responses.AddIdle(options, cards.AsSpan());
        var main = MainPhase.FromPrompt(_actionCards, options, cards.AsSpan());
        if (_ai.IsTag)
            _responses.AddIdle(options, cards.AsSpan(), _ai.AlternativeCommands(main, protect: true));
        int value = _ai.OnSelectIdleCmd(main)?.ToValue() ?? -1;
        if (options.Allows(value))
        {
            SendResponseInt(value);
            return;
        }

        Logger.WriteErrorLine($"Invalid MainPhaseAction (value=0x{value:X8}, bp={options.CanBattle}, ep={options.CanEnd}); using legal fallback.");
        TrySendNextFallbackResponse();
    }

    private void OnSelectBattleCmd(BinaryReader packet)
    {
        if (!ClassicBattlePrompt.TryRead(packet, out var prompt))
        {
            Reject("战斗询问不完整或没有可用命令");
            return;
        }
        var battle = BattlePhase.FromPrompt(_actionCards, prompt);

        _responses.AddBattle(prompt, _ai.IsTag ? _ai.SafeEffects(battle.ActivableCards, battle.ActivableDescs) : null);
        BattlePhaseAction chosen = _ai.OnSelectBattleCmd(battle);
        int value = chosen?.ToValue() ?? -1;
        if (chosen == null || !prompt.Allows(value))
        {
            Logger.WriteErrorLine($"Invalid BattlePhaseAction (value=0x{value:X8}, act={prompt.Effects.Length}, atk={prompt.Attackers.Length}, m2={battle.CanMainPhaseTwo}, ep={battle.CanEndPhase}); using legal fallback.");
            TrySendNextFallbackResponse();
            return;
        }

        SendResponseInt(value);
    }

    private void OnSelectChain(BinaryReader packet)
    {
        _ai.EffectPlans?.FinishActivation();
        if (!ClassicChainPrompt.TryRead(packet, out var prompt))
        {
            Reject("连锁询问不完整");
            return;
        }

        int count = prompt.Effects.Length;
        var cards = new List<ClientCard>(count);
        var descs = new List<int>(count);
        var forces = new List<bool>(count);
        foreach (var effect in prompt.Effects)
        {
            _responses.RegisterActivation(cards.Count, effect.Code);
            cards.Add(_actionCards.Resolve(effect.Code, effect.Controller, effect.Location,
                effect.Sequence, effect.SubSequence));
            descs.Add(effect.Description == 221 ? 0 : effect.Description);
            forces.Add(effect.Forced);
        }

        int firstForced = forces.IndexOf(true);
        _responses.Add(firstForced);
        // 强制项永远可选。战术和重试先尝试有意义的响应，保留原包下标。
        var choices = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            if (!forces[i] && _ai.AvoidAction(ExecutorType.Activate, cards[i], descs[i]))
                continue;
            choices.Add(i);
            _responses.Add(i);
        }
        _responses.AddIndices(count);
        if (count == 0 || count == 1 && firstForced == 0)
        {
            SendResponseInt(firstForced);
            return;
        }

        int selected = _ai.SelectChainWithSkills(prompt, choices)
            ?? _ai.OnSelectChain(cards, descs, forces, prompt.Hint1 | prompt.Hint2);
        SendResponseInt(selected >= 0 && selected < count ? selected : firstForced);
    }

    private void OnSelectEffectYn(BinaryReader packet)
    {
        packet.ReadByte(); // player

        int cardId = packet.ReadInt32();
        int controller = packet.ReadByte();
        var loc = (CardLocation)packet.ReadByte();
        int seq = packet.ReadByte();
        int subSequence = packet.ReadByte();
        int desc = packet.ReadInt32();

        _responses.RegisterActivation(1, cardId);
        _responses.Add(0);
        _responses.Add(1);

        // 原执行器用 -1 表示阶段诱发或通用诱发，战术匹配保留协议中的原始描述。
        int promptDescription = desc;
        if (desc is 0 or 221)
            desc = -1;

        var card = _actionCards.Resolve(cardId, controller, loc, seq, subSequence, allowMissing: false);
        if (card == null || _ai.AvoidAction(ExecutorType.Activate, card, desc))
        {
            SendResponseInt(0);
            return;
        }

        bool reply = _ai.SelectTriggerWithSkills(card, cardId, promptDescription) ?? _ai.OnSelectEffectYn(card, desc);
        SendResponseInt(reply ? 1 : 0);
    }

    private void OnSelectYesNo(BinaryReader packet)
    {
        packet.ReadByte(); // player
        int desc = packet.ReadInt32();
        _responses.Add(0);
        _responses.Add(1);
        bool reply = desc switch
        {
            30 => _ai.OnSelectBattleReplay(),
            31 => _ai.OnSelectBattleDirectAttack(),
            _ => _ai.OnSelectYesNo(desc)
        };
        SendResponseInt(reply ? 1 : 0);
    }

    private void OnRockPaperScissors(BinaryReader packet)
    {
        packet.ReadByte(); // player
        _responses.Add(1);
        _responses.Add(2);
        _responses.Add(3);
        int result = _hand > 0 ? _hand : _ai.OnRockPaperScissors();
        if (result < 1 || result > 3)
            result = 1;
        SendResponseInt(result);
    }
}
