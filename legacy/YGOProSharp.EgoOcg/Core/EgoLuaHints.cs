using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.EgoOcg.Core;

// Duel.Hint 的消息类型与选择用途分开注册，避免把 HINT_SELECTMSG 和 HINTMSG_SELECT 混用。
[EgoLuaConstantGroup("Hint", "HINT_", UseUpperSnakeCase = false)]
internal enum EgoScriptHint
{
    Event = 1, Message = 2, SelectMsg = 3, OpSelected = 4, Effect = 5,
    Race = 6, Attrib = 7, Code = 8, Number = 9, Card = 10, Zone = 11
}

[EgoLuaConstantGroup("CardHint", "CHINT_")]
internal enum EgoScriptCardHint
{
    Turn = 1, Card = 2, Race = 3, Attribute = 4, Number = 5, Desc = 6, DescAdd = 6, DescRemove = 7
}

// 与客户端系统字符串及 WindBot 的提示编号对应，决斗内核不引用 Bot 程序集。
[EgoLuaConstantGroup("HintMessage", "HINTMSG_", UseUpperSnakeCase = false)]
internal enum EgoSelectHint
{
    Release = 500, Discard = 501, Destroy = 502, Remove = 503,
    ToGrave = 504, RToHand = 505, AToHand = 506, ToDeck = 507,
    Summon = 508, SpSummon = 509, Set = 510,
    FMaterial = 511, SMaterial = 512, XMaterial = 513,
    FaceUp = 514, FaceDown = 515, Attack = 516, Defense = 517,
    Equip = 518, RemoveXyz = 519, Control = 520, DesReplace = 521,
    FaceUpAttack = 522, FaceUpDefense = 523, FaceDownAttack = 524, FaceDownDefense = 525,
    Confirm = 526, ToField = 527, PosChange = 528, Self = 529, Oppo = 530,
    Tribute = 531, DeattachFrom = 532, LMaterial = 533,
    AttackTarget = 549, Effect = 550, Target = 551, Coin = 552, Dice = 553,
    CardType = 554, Option = 555, ResolveEffect = 556,
    Select = 560, Position = 561, Attribute = 562, Race = 563, Code = 564,
    Number = 565, LvRank = 567, ResolveCard = 568, Zone = 569, DisableZone = 570,
    ToZone = 571, Counter = 572, Disable = 573, OperateCard = 574,
    [EgoLuaConstant("HINTMSG_FIELD_FIRST")] FieldFirst = 575
}

[EgoLuaConstantGroup("Player", "PLAYER_")]
internal enum EgoScriptPlayer { None = 2, All = 3 }

[EgoLuaConstantGroup("DeckSequence", "SEQ_", UseUpperSnakeCase = false)]
internal enum EgoScriptDeckSequence { DeckTop = 0, DeckBottom = 1, DeckShuffle = 2 }
