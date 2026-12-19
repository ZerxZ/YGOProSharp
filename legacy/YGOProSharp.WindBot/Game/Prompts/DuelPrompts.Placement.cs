using WindBot.Game.AI;
using YGOProSharp.Core;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private void OnSelectPlace(BinaryReader packet, bool disable)
    {
        int hint = TakeHint();
        if (!ClassicPlacePrompt.TryRead(packet, out var prompt))
        {
            Reject("选格询问不完整或可用区域不足");
            return;
        }

        uint reserved = PlacementPolicy.Reserved(_ai) & prompt.Available;
        bool hostile = disable && hint == HintMsg.DisableZone;
        int[] order = reserved != 0 || hostile
            ? PlacementPolicy.Prioritize(Enumerable.Range(0, 32), reserved, hostile)
            : null;
        uint fallback = prompt.Pick(order);
        var response = prompt.EncodeResponse(fallback);
        _responses.Add(response);
        if (order != null && prompt.Required == 1)
        {
            foreach (int i in order.Where(i => (prompt.Available & 1u << i) != 0).Skip(1).Take(PromptResponses.MaxRetries))
                _responses.Add(prompt.EncodeResponse(1u << i));
        }

        uint selected = disable
            ? _ai.OnSelectDisfield(hint, prompt.Count, prompt.Available)
            : _ai.OnSelectPlace(hint, prompt.Count, prompt.Available);
        SendResponseBytes(selected == fallback || !prompt.Allows(selected)
            ? response : prompt.EncodeResponse(selected));
    }

    private void OnSelectPosition(BinaryReader packet)
    {
        if (!ClassicPositionPrompt.TryRead(packet, out var prompt))
        {
            Reject("表示形式询问不完整或没有合法选项");
            return;
        }

        var choices = prompt.Choices();
        foreach (var choice in choices)
            _responses.Add((int)choice);
        var first = choices[0];
        var selected = choices.Count == 1 ? first : _ai.OnSelectPosition(prompt.Code, choices);
        SendResponseInt((int)(prompt.Allows(selected) ? selected : first));
    }
}
