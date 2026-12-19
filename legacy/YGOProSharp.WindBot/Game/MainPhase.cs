using YGOProSharp.Core;
using static WindBot.Game.MainPhaseAction;

namespace WindBot.Game;

public class MainPhase
{
    public IList<ClientCard> SummonableCards { get; private set; } = [];
    public IList<ClientCard> SpecialSummonableCards { get; private set; } = [];
    public IList<ClientCard> ReposableCards { get; private set; } = [];
    public IList<ClientCard> MonsterSetableCards { get; private set; } = [];
    public IList<ClientCard> SpellSetableCards { get; private set; } = [];
    public IList<ClientCard> ActivableCards { get; private set; } = [];
    public IList<int> ActivableDescs { get; private set; } = [];
    public IList<int> ActivableIndexes => IndexesFor(MainAction.Activate);
    public bool CanBattlePhase { get; set; }
    public bool CanEndPhase { get; set; }
    internal bool CanShuffle { get; private set; }
    internal MainPhaseAction FirstOffered { get; private set; }

    // 每组独立编号。同一实例可有多个手续，跳过缺失卡片后仍需保留每一项的原始下标。
    private readonly List<int>[] _indexes = new List<int>[(int)MainAction.Activate + 1];

    private List<int> IndexesFor(MainAction action) => _indexes[(int)action] ??= [];

    internal IList<ClientCard> Candidates(MainAction action) => action switch
    {
        MainAction.Summon => SummonableCards,
        MainAction.SpSummon => SpecialSummonableCards,
        MainAction.Repos => ReposableCards,
        MainAction.SetMonster => MonsterSetableCards,
        MainAction.SetSpell => SpellSetableCards,
        MainAction.Activate => ActivableCards,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public int ActivationIndex(int choice) => choice < ActivableIndexes.Count ? ActivableIndexes[choice] : choice;

    // 取消和重试都按实际回包查卡，未能解析的候选会让原包下标与列表下标不同。
    internal ClientCard CardAt(MainAction action, int wireIndex)
    {
        var cards = Candidates(action);
        if (_indexes[(int)action] is not { } indexes)
            return cards.FirstOrDefault(c => c.ActionIndex[(int)action] == wireIndex);
        int index = indexes.IndexOf(wireIndex);
        return index < 0 ? null : cards[index];
    }

    internal MainPhaseAction Command(MainAction action, int choice)
    {
        if (action == MainAction.Activate)
            return new(action, ActivationIndex(choice));
        var indexes = _indexes[(int)action];
        if (indexes != null && choice < indexes.Count)
            return new(action, indexes[choice]);

        // 兼容直接构造 MainPhase 并在卡片上提供索引的 C# 执行器。
        return new(action, Candidates(action)[choice].ActionIndex);
    }

    internal static MainPhase FromPrompt(ActionCards resolver, ClassicIdleOptions options, ReadOnlySpan<ClassicIdleCard> cards)
    {
        resolver.Reset();
        var main = new MainPhase
        {
            CanBattlePhase = options.CanBattle,
            CanEndPhase = options.CanEnd,
            CanShuffle = options.CanShuffle
        };
        foreach (var choice in cards)
        {
            var action = (MainAction)choice.Command;
            main.FirstOffered ??= new(action, choice.Index);
            var card = resolver.Command(choice.Code, choice.Controller, choice.Location, choice.Sequence, choice.FieldOnly);
            if (card == null)
                continue;

            main.Candidates(action).Add(card);
            main.IndexesFor(action).Add(choice.Index);
            card.ActionIndex[(int)action] = choice.Index;
            if (action == MainAction.Activate)
            {
                card.ActionActivateIndex[choice.Description] = choice.Index;
                main.ActivableDescs.Add(choice.Description);
            }
        }
        return main;
    }
}
