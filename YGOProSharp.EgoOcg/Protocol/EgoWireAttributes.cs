using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// 声明式二进制线协议消息标记：由 Roslyn 增量源生成器自动生成零分配的
/// <see cref="IEgoWireMessage.WriteBody"/> 与 <c>TryReadBody(ref SequenceReader&lt;byte&gt;, out T)</c>。
/// </summary>
[AttributeUsage(AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class EgoWireMessageAttribute(GameMessage messageType) : Attribute
{
    public GameMessage MessageType { get; } = messageType;
}

/// <summary>
/// 零分配二进制线协议消息契约（值类型泛型分发，无装箱、无委托分配）。
/// </summary>
public interface IEgoWireMessage
{
    GameMessage MessageType { get; }
    void WriteBody(EgoBinaryWriter writer);
}
