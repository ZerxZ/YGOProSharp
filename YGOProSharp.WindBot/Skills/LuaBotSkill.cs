using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot;

/// <summary>一个脚本一个独立上下文。只传基础值，不绑定网络、执行器或可写对局对象。</summary>
public sealed class LuaBotSkill : IDisposable
{
    private readonly ILuaScriptContext _context;
    private readonly ILuaTable _module;
    private readonly ILuaFunction _score;
    private readonly ILuaFunction _chain;
    private readonly ILuaFunction _selection;
    private readonly ILuaFunction _yesNo;
    private bool _disposed;

    /// <summary>包含脚本声明的计划和评分回调。使用期间需要保留脚本上下文。</summary>
    public WindBotPlayer Player { get; }

    public LuaBotSkill(ILuaRuntime runtime, string source, string fileName = "skill.lua")
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _context = runtime.CreateContext(fileName);
        try
        {
            string lua = DeckScriptSource.ToLua(runtime, _context, source, fileName);
            var plans = new LuaStrategyDsl(_context);
            plans.Bind();
            _module = _context.DoString(lua, fileName) as ILuaTable;
            _score = FindFunction("score");
            _chain = FindFunction("score_chain");
            _selection = FindFunction("score_card");
            _yesNo = FindFunction("score_yesno");
            bool hasScorer = _score != null || _chain != null || _selection != null || _yesNo != null;
            Player = plans.Build(hasScorer ? Score : null)
                ?? throw new InvalidDataException($"{fileName} 未声明计划或定义 score、score_chain、score_card、score_yesno。");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private ILuaFunction FindFunction(string name)
    {
        if (_module != null && _module.TryGetFunction(name, out var method))
            return method;
        return _context.TryGetFunction(name, out var global) ? global : null;
    }

    public int? Score(BotObservation board, BotAction action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // 每个候选只调用一个函数。专用函数主动放弃时不再重复调用通用函数。
        string kind = action.Kind.ToString();
        object value;
        if (_yesNo != null && action.Kind is BotActionKind.AcceptEffect or BotActionKind.DeclineEffect)
            value = _yesNo.Call(kind, action.CardCode, action.Description, board.LifePoints,
                board.OpponentLifePoints, board.Hand.Length, board.Graveyard.Length);
        else if (_chain != null && board.Chain is { } chain)
            value = _chain.Call(kind, action.CardCode, action.Description, action.IsForced, chain.Timing,
                chain.CanPass, chain.ChainLength, chain.LastByOpponent, action.Location?.ToString(), action.IsOpponent);
        else if (_selection != null && board.Selection is { } selection)
            value = _selection.Call(kind, action.CardCode, selection.Hint, selection.Min, selection.Max,
                selection.CanCancel, selection.Stepwise, selection.CanFinish, selection.SelectedCount,
                action.Location?.ToString(), action.IsOpponent, action.Attack);
        else
            value = _score?.Call(kind, action.CardCode, action.Attack, action.CanDirectAttack, action.Description,
                board.LifePoints, board.OpponentLifePoints, board.Turn, board.Phase.ToString(), board.OpponentMonsters.Length,
                board.OpponentHandCount, board.OpponentSetSpellCount);

        return value switch
        {
            null => null,
            int score => score,
            long score when score is >= int.MinValue and <= int.MaxValue => (int)score,
            double score when score is >= int.MinValue and <= int.MaxValue && score == Math.Truncate(score) => (int)score,
            _ => throw new InvalidDataException("score 必须返回 32 位整数或 nil。")
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _yesNo?.Dispose();
        _selection?.Dispose();
        _chain?.Dispose();
        _score?.Dispose();
        _module?.Dispose();
        _context.Dispose();
    }
}
