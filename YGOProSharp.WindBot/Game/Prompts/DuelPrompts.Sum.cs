using YGOProSharp.Core;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private void OnSelectSum(BinaryReader packet)
    {
        int hint = TakeHint();
        if (!ClassicSumPrompt.TryRead(packet, out var prompt) || prompt.Mandatory.Length > 63)
        {
            Reject("选和询问不完整或超出响应容量");
            return;
        }

        if (prompt.Target <= 0)
        {
            Reject("选和目标必须为正数");
            return;
        }

        int capacity = 63 - prompt.Mandatory.Length;
        int max = prompt.Max == 0 ? capacity : Math.Min(capacity, prompt.Max);
        SelectSumCandidate[] required = [.. prompt.Mandatory.Select(c => c.Values)];
        SelectSumCandidate[] optional = [.. prompt.Cards.Select(c => c.Values)];
        if (_ai.IsTag && SafeIndices(prompt.Cards.Select(c => (c.Controller, c.Location, c.Sequence))) is { } safe)
        {
            int[] preferred = Solve([.. safe.Select(index => optional[index])]);
            if (preferred != null)
                Register([.. preferred.Select(index => safe[index])], safe);
        }
        if (Solve(optional) is { } backup)
            Register(backup, null);

        if (_ai.SelectSumWithSkills(prompt, hint) is { } planned && TrySubmit(planned.AsSpan()))
            return;

        using var candidates = new SelectionCandidates(_duel);
        var mandatory = candidates.Resolve(prompt.Mandatory.AsSpan());
        var cards = candidates.Resolve(prompt.Cards.AsSpan());
        var selected = _ai.OnSelectSum(cards, mandatory, prompt.Target, prompt.Min, max, hint, prompt.Exact);
        if (SelectionCandidates.Indices(cards, selected) is { } indices && TrySubmit(indices))
            return;
        if (!TrySendNextFallbackResponse())
            Reject("找不到合法的选和组合");

        int[] Solve(SelectSumCandidate[] pool) => prompt.Exact
            ? MaterialSumSolver.Find(required, pool, prompt.Target, prompt.Min, max, prompt.Min)
            : MaterialSumSolver.FindMinimalOvershoot(required, pool, prompt.Target);

        void Register(int[] group, int[] safe) =>
            _responses.AddMaterialGroups(prompt.EncodeResponse(group), required.Length, optional.Length,
                (old, next) => prompt.Cards[old].Parameter == prompt.Cards[next].Parameter
                    && (safe == null || safe.Contains(next)));

        bool TrySubmit(ReadOnlySpan<int> indices)
        {
            if (indices.Length > capacity || prompt.Exact && (indices.Length < prompt.Min || indices.Length > max))
                return false;
            var values = new List<SelectSumCandidate>(required.Length + indices.Length);
            values.AddRange(required);
            for (int i = 0; i < indices.Length; ++i)
            {
                int index = indices[i];
                if ((uint)index >= optional.Length || indices[..i].Contains(index))
                    return false;
                values.Add(optional[index]);
            }
            var mode = prompt.Exact ? SelectSumMode.Exact : SelectSumMode.MinimalOvershoot;
            if (!SelectSumSolver.MatchesTarget(values, prompt.Target, mode))
                return false;
            SendResponseBytes(prompt.EncodeResponse(indices));
            return true;
        }
    }
}
