using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Protocol;

// 以下全部固定布局 YGOPro / EDOPro 线协议消息均由 Roslyn 源生成器自动生成 WriteBody / TryReadBody。

[EgoWireMessage(GameMessage.Win)]
public readonly partial record struct EgoWinWireMessage(byte WinnerPlayer, EgoWinReason Reason);

[EgoWireMessage(GameMessage.NewTurn)]
public readonly partial record struct EgoNewTurnWireMessage(byte Player);

[EgoWireMessage(GameMessage.NewPhase)]
public readonly partial record struct EgoNewPhaseWireMessage(ushort Phase);

[EgoWireMessage(GameMessage.ShuffleDeck)]
public readonly partial record struct EgoShuffleDeckWireMessage(byte Player);

[EgoWireMessage(GameMessage.Hint)]
public readonly partial record struct EgoHintWireMessage(byte HintType, byte Player, uint Data);

[EgoWireMessage(GameMessage.Equip)]
public readonly partial record struct EgoEquipWireMessage(uint EquipInfoLocation, uint TargetInfoLocation);

[EgoWireMessage(GameMessage.Move)]
public readonly partial record struct EgoMoveWireMessage(
    uint Code,
    uint PreviousInfoLocation,
    uint CurrentInfoLocation,
    EgoReason Reason);

[EgoWireMessage(GameMessage.PosChange)]
public readonly partial record struct EgoPosChangeWireMessage(
    uint Code,
    byte Controller,
    byte Location,
    byte Sequence,
    byte PreviousPosition,
    byte CurrentPosition);

[EgoWireMessage(GameMessage.Set)]
public readonly partial record struct EgoSetWireMessage(uint Code, uint InfoLocation);

[EgoWireMessage(GameMessage.Summoning)]
public readonly partial record struct EgoSummoningWireMessage(uint Code, uint InfoLocation);

[EgoWireMessage(GameMessage.SpSummoning)]
public readonly partial record struct EgoSpSummoningWireMessage(uint Code, uint InfoLocation);

[EgoWireMessage(GameMessage.FlipSummoning)]
public readonly partial record struct EgoFlipSummoningWireMessage(uint Code, uint InfoLocation);

[EgoWireMessage(GameMessage.Damage)]
public readonly partial record struct EgoDamageWireMessage(byte Player, int Amount);

[EgoWireMessage(GameMessage.Recover)]
public readonly partial record struct EgoRecoverWireMessage(byte Player, int Amount);

[EgoWireMessage(GameMessage.LpUpdate)]
public readonly partial record struct EgoLpUpdateWireMessage(byte Player, int LifePoints);

[EgoWireMessage(GameMessage.PayLpCost)]
public readonly partial record struct EgoPayLpCostWireMessage(byte Player, int Cost);

[EgoWireMessage(GameMessage.Attack)]
public readonly partial record struct EgoAttackWireMessage(uint AttackerInfoLocation, uint TargetInfoLocation);

[EgoWireMessage(GameMessage.Battle)]
public readonly partial record struct EgoBattleWireMessage(
    uint AttackerInfoLocation,
    int AttackerAttack,
    int AttackerDefense,
    bool AttackerDestroyed,
    uint DefenderInfoLocation,
    int DefenderAttack,
    int DefenderDefense,
    bool DefenderDestroyed);

[EgoWireMessage(GameMessage.Chaining)]
public readonly partial record struct EgoChainingWireMessage(
    uint Code,
    uint InfoLocation,
    byte TriggerPlayer,
    byte Location,
    byte Sequence,
    uint Description,
    byte ChainNumber);

[EgoWireMessage(GameMessage.Chained)]
public readonly partial record struct EgoChainedWireMessage(byte ChainNumber);

[EgoWireMessage(GameMessage.ChainSolving)]
public readonly partial record struct EgoChainSolvingWireMessage(byte ChainNumber);

[EgoWireMessage(GameMessage.ChainSolved)]
public readonly partial record struct EgoChainSolvedWireMessage(byte ChainNumber);

[EgoWireMessage(GameMessage.ChainNegated)]
public readonly partial record struct EgoChainNegatedWireMessage(byte ChainNumber);

[EgoWireMessage(GameMessage.ChainDisabled)]
public readonly partial record struct EgoChainDisabledWireMessage(byte ChainNumber);

[EgoWireMessage(GameMessage.SelectYesNo)]
public readonly partial record struct EgoSelectYesNoWireMessage(byte Player, uint Description);

[EgoWireMessage(GameMessage.SelectPosition)]
public readonly partial record struct EgoSelectPositionWireMessage(byte Player, uint Code, byte AllowedPositions);
