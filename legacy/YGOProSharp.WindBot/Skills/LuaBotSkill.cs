using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot;

/// <summary>一个脚本一个独立上下文。只传基础值，不绑定网络、执行器或可写对局对象。</summary>
public sealed class LuaBotSkill : IDisposable
{
    private readonly LuaScriptHost _host;
    private readonly ILuaFunction _score;
    private readonly ILuaFunction _chain;
    private readonly ILuaFunction _selection;
    private readonly ILuaFunction _yesNo;

    /// <summary>包含脚本声明的计划和评分回调。使用期间需要保留脚本上下文。</summary>
    public WindBotPlayer Player { get; }

    public LuaBotSkill(ILuaRuntime runtime, string source, string fileName = "skill.lua")
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _host = new LuaScriptHost(runtime, "LuaSkill", fileName);
        try
        {
            string lua = DeckScriptSource.ToLua(runtime, _host.Context, source, fileName);
            var plans = new LuaStrategyDsl(_host.Context);
            plans.Bind();
            _host.Execute(lua);
            _score = _host.FindFunction("score");
            _chain = _host.FindFunction("score_chain");
            _selection = _host.FindFunction("score_card");
            _yesNo = _host.FindFunction("score_yesno");
            bool hasScorer = _score != null || _chain != null || _selection != null || _yesNo != null;
            Player = plans.Build(hasScorer ? Score : null)
                ?? throw new InvalidDataException($"{fileName} 未声明计划或定义 score、score_chain、score_card、score_yesno。");
        }
        catch
        {
            _host.Dispose();
            throw;
        }
    }

    public int? Score(BotObservation board, BotAction action)
    {
        ObjectDisposedException.ThrowIf(_host.IsDisposed, this);
        // 每个候选只调用一个函数。专用函数主动放弃时不再重复调用通用函数。
        string kind = action.Kind.ToString();
        object value;
        if (_yesNo != null && action.Kind is BotActionKind.AcceptEffect or BotActionKind.DeclineEffect)
            value = _host.Call(_yesNo, kind, action.CardCode, action.Description, board.LifePoints,
                board.OpponentLifePoints, board.Hand.Length, board.Graveyard.Length);
        else if (_chain != null && board.Chain is { } chain)
            value = _host.Call(_chain, kind, action.CardCode, action.Description, action.IsForced, chain.Timing,
                chain.CanPass, chain.ChainLength, chain.LastByOpponent, action.Location?.ToString(), action.IsOpponent);
        else if (_selection != null && board.Selection is { } selection)
            value = _host.Call(_selection, kind, action.CardCode, selection.Hint, selection.Min, selection.Max,
                selection.CanCancel, selection.Stepwise, selection.CanFinish, selection.SelectedCount,
                action.Location?.ToString(), action.IsOpponent, action.Attack);
        else
            value = _score == null ? null : _host.Call(_score, kind, action.CardCode, action.Attack, action.CanDirectAttack, action.Description,
                board.LifePoints, board.OpponentLifePoints, board.Turn, board.Phase.ToString(), board.OpponentMonsters.Length,
                board.OpponentHandCount, board.OpponentSetSpellCount);

        return value == null ? null : LuaValueConverter.RequireScriptInt32(value, "score 必须返回 32 位整数或 nil。");
    }

    public void Dispose() => _host.Release(throwOnError: true);
}
