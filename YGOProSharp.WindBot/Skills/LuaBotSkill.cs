using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot;

/// <summary>一个脚本一个独立上下文。只传基础值，不绑定网络、执行器或可写对局对象。</summary>
public sealed class LuaBotSkill : IDisposable
{
    private readonly ILuaScriptContext _context;
    private readonly ILuaTable _module;
    private readonly ILuaFunction _score;
    private bool _disposed;

    public LuaBotSkill(ILuaRuntime runtime, string source, string fileName = "skill.lua")
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _context = runtime.CreateContext(fileName);
        try
        {
            string lua = DeckScriptSource.ToLua(runtime, _context, source, fileName);
            _module = _context.DoString(lua, fileName) as ILuaTable;
            if (_module?.TryGetFunction("score", out _score) != true && !_context.TryGetFunction("score", out _score))
                throw new InvalidDataException($"{fileName} 未定义 score 函数。");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int? Score(BotObservation board, BotAction action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var value = _score.Call(action.Kind.ToString(), action.CardCode, action.Attack,
            action.CanDirectAttack, action.Description, board.LifePoints, board.OpponentLifePoints,
            board.Turn, board.Phase.ToString(), board.OpponentMonsters.Length);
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
        _score?.Dispose();
        _module?.Dispose();
        _context.Dispose();
    }
}
