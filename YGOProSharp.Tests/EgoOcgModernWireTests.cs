using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;

namespace YGOProSharp.Tests;

public sealed class EgoOcgModernWireTests
{
    private const uint Code = 0x01020304;
    private const ulong Description = 0x1122334455667788;
    private const string CodeBytes = "04030201";
    private const string DescBytes = "8877665544332211";
    private const string Monster = "01 04 02000000 01000000";
    private const string Empty = "00 00 00000000 00000000";

    private static EgoDuel Create(EgoApiProfile profile) =>
        new(new EgoDuelOptions { Profile = profile, AllowDebugApi = true });

    private static EgoCard CreateMonster(EgoDuel duel) =>
        duel.AddCard(Code, 1, 1, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);

    private static byte[] Hex(string bytes) => Convert.FromHexString(bytes.Replace(" ", ""));

    private static void Frame(EgoMessageFrame frame, GameMessage type, string body)
    {
        Assert.Equal(type, frame.MessageType);
        Assert.Equal((byte)type, frame.RawMessage[0]);
        Assert.Equal(Hex(body), frame.RawMessage[1..]);
    }

    [Fact]
    public void ClassicUsesPrintedCodeForRenamedCardsFromSelectionThroughResolution()
    {
        using var duel = Create(EgoApiProfile.Classic);
        var card = CreateMonster(duel);
        var rename = duel.CreateEffect(card);
        rename.Type = EgoEffectType.Single;
        rename.Code = EgoEffectCode.ChangeCode;
        rename.IntValue = 12345;
        card.RegisterEffect(rename);
        Assert.Equal(12345u, card.GetCode());

        var buffer = duel.Messages;
        buffer.WriteSelectCard(1, false, 1, 1, [card]);
        buffer.WriteMove(card, 0, card.GetInfoLocation(), EgoReason.Effect);
        buffer.WriteSummoning(GameMessage.SpSummoning, card);
        buffer.WriteChaining(new EgoChainLink
        {
            Effect = rename, Handler = card, TriggerPlayer = 1, TriggerCode = card.GetCode(),
            Context = new EgoEffectContext { Duel = duel, Effect = rename, Handler = card, TriggerPlayer = 1 }
        });

        var frames = buffer.DrainFrames();
        Assert.Equal(4, frames.Count);
        Assert.Equal(Code, BinaryPrimitives.ReadUInt32LittleEndian(frames[0].RawMessage.AsSpan(6)));
        foreach (var frame in frames.Skip(1))
            Assert.Equal(Code, BinaryPrimitives.ReadUInt32LittleEndian(frame.RawMessage.AsSpan(1)));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void DrawShuffleConfirmAndTagUseWideCountsAndSeparatePosition(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        var buffer = duel.Messages;
        buffer.WriteDraw(1, [card]);
        buffer.WriteShuffleHand(1, [card]);
        buffer.WriteShuffleExtra(1, [card]);
        buffer.WriteConfirmCards(0, [card], skipPanel: true);
        buffer.WriteTagSwap(1, 300, [card], 1, [card], 0);
        var frames = buffer.DrainFrames();
        Assert.Equal(5, frames.Count);
        Frame(frames[0], GameMessage.Draw, $"01 01000000 {CodeBytes} 01000000");
        Frame(frames[1], GameMessage.ShuffleHand, $"01 01000000 {CodeBytes}");
        Frame(frames[2], GameMessage.ShuffleExtra, $"01 01000000 {CodeBytes}");
        Frame(frames[3], GameMessage.ConfirmCards, $"00 01000000 {CodeBytes} 01 04 02000000");
        Frame(frames[4], GameMessage.TagSwap,
            $"01 2c010000 01000000 01000000 01000000 00000000 {CodeBytes} 01000000 {CodeBytes} 01000000");

        // 帧头只在合并时写入。经典流仍以卡号最高位表示公开抽卡。
        byte[] framed = EgoMessageBuffer.EncodeFramedBytes([frames[0], frames[1]]);
        Assert.Equal(Hex($"0e000000 5a 01 01000000 {CodeBytes} 01000000 0a000000 21 01 01000000 {CodeBytes}"), framed);
        Assert.Equal(Hex("5a 01 01 04030281"), buffer.DrainRawBytes()[..7]);
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void SelectionPreservesLargeBoundsCardIndicesAndMaterialLocations(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        EgoCard material = duel.CreateDetachedCard(5, 0);
        material.OverlayTarget = card;
        material.Sequence = 258;
        EgoCard[] candidates = Enumerable.Repeat(material, 257).ToArray();
        var projector = new EgoWireEventProjector(duel.Messages);
        projector.Project(new EgoPromptIssuedEvent(new EgoCardSelectPrompt(0, candidates, 256, 257, false)));
        projector.Project(new EgoPromptIssuedEvent(new EgoCardSelectPrompt(0, [card, material], 0, 1, true,
            UnselectCandidates: [material], Finishable: true, DisplayMin: 1, DisplayMax: 300)));
        duel.Messages.WriteSelectTribute(1, true, 1, 2, [card]);
        duel.Messages.WriteSelectCard(0, false, 0, 1, [card]);
        var frames = duel.Messages.DrainFrames();
        Assert.Equal(4, frames.Count);
        byte[] selection = frames[0].RawMessage;
        Assert.Equal(15 + 257 * 14, selection.Length);
        Assert.Equal(Hex("0f 00 00 00010000 01010000 01010000"), selection[..15]);
        const string materialRef = "05000000 01 84 02000000 02010000";
        Assert.Equal(Hex(materialRef), selection[^14..]);
        Frame(frames[1], GameMessage.SelectUnselect,
            $"00 01 01 01000000 2c010000 01000000 {CodeBytes} {Monster} 01000000 {materialRef}");
        Frame(frames[2], GameMessage.SelectTribute, $"01 01 01000000 02000000 01000000 {CodeBytes} 01 04 02000000 01");
        Frame(frames[3], GameMessage.SelectCard, $"00 01 00000000 01000000 01000000 {CodeBytes} {Monster}");
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void MenusAndChainsDistinguishCardRefsFromFullLocations(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        card.IsInPendulumZone = true;
        EgoEffect effect = duel.CreateEffect(card);
        effect.SetOfficialType(EgoEffectType.QuickOptional);
        effect.ExtendedDescription = Description;
        EgoEffect other = duel.CreateEffect(card);
        other.Property = EgoEffectFlag.FieldOnly;
        other.Description = 77;
        var projector = new EgoWireEventProjector(duel.Messages);
        projector.Project(new EgoPromptIssuedEvent(new EgoIdlePrompt(1, [card], [], [card], [], [], [effect], true, false)));
        projector.Project(new EgoPromptIssuedEvent(new EgoBattlePrompt(1, [effect],
            [new EgoAttackCandidate(card, true)], true, false)));
        projector.Project(new EgoPromptIssuedEvent(new EgoChainPrompt(0, [effect, other],
            EgoChainContinuation.IdleMainPhase, IsSegocPrompt: true, IsForcedSegoc: true)));
        projector.Project(new EgoChainLinkAddedEvent(new EgoChainLink
        {
            Effect = effect, Handler = card, TriggerPlayer = 1, TriggerController = 1,
            TriggerLocation = CardLocation.Hand, TriggerSequence = 513, ChainNumber = 3,
            Context = new EgoEffectContext { Duel = duel, Effect = effect, Handler = card, TriggerPlayer = 1 }
        }));
        projector.Project(new EgoChainStepEvent(GameMessage.Chained, 3));
        var frames = duel.Messages.DrainFrames();
        Assert.Equal(5, frames.Count);
        const string cardRef = CodeBytes + " 01 04 02000000";
        Frame(frames[0], GameMessage.SelectIdleCmd,
            $"01 01000000 {cardRef} 00000000 01000000 {CodeBytes} 01 04 02 00000000 00000000 01000000 {cardRef} {DescBytes} 00 01 00 00");
        Frame(frames[1], GameMessage.SelectBattleCmd,
            $"01 01000000 {cardRef} {DescBytes} 00 01000000 {CodeBytes} 01 04 02 01 01 00");
        Frame(frames[2], GameMessage.SelectChain,
            $"00 7f 01 00000000 00000000 02000000 {CodeBytes} {Monster} {DescBytes} 00 {CodeBytes} {Monster} 4d00000000000000 01");
        Frame(frames[3], GameMessage.Chaining, $"{CodeBytes} {Monster} 01 02 01020000 {DescBytes} 03000000" +
            (profile == EgoApiProfile.Kcg ? " 01" : ""));
        Frame(frames[4], GameMessage.Chained, "03");
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void HintsOptionsEffectConfirmationAndPositionKeepExtendedData(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        var projector = new EgoWireEventProjector(duel.Messages);
        projector.Project(new EgoHintEvent(5, 1, Description));
        projector.Project(new EgoPromptIssuedEvent(new EgoYesNoPrompt(0, "", Description)));
        projector.Project(new EgoPromptIssuedEvent(new EgoYesNoPrompt(0, "", Description, card)));
        projector.Project(new EgoPromptIssuedEvent(new EgoOptionPrompt(1, ["1234605616436508552", "7"])));
        projector.Project(new EgoPromptIssuedEvent(new EgoPositionPrompt(1, card, CardPosition.FaceUp)));
        duel.Messages.WriteCardHint(card, 2, Description);
        var frames = duel.Messages.DrainFrames();
        Assert.Equal(6, frames.Count);
        Frame(frames[0], GameMessage.Hint, "05 01 " + DescBytes);
        Frame(frames[1], GameMessage.SelectYesNo, "00 " + DescBytes);
        Frame(frames[2], GameMessage.SelectEffectYn, $"00 {CodeBytes} {Monster} {DescBytes}");
        Frame(frames[3], GameMessage.SelectOption, $"01 02 {DescBytes} 0700000000000000");
        Frame(frames[4], GameMessage.SelectPosition, $"01 {CodeBytes} 05" + (profile == EgoApiProfile.Kcg ? Monster : ""));
        Frame(frames[5], GameMessage.CardHint, $"{Monster} 02 {DescBytes}");
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void MovementSummonsAndDamageHaveOnlyTheApplicableProfileExtensions(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        card.PreviousLocation = CardLocation.Hand;
        card.PreviousController = 1;
        card.PreviousSequence = 257;
        card.ReasonPlayer = 1;
        card.SummonType = EgoSummonType.Xyz;
        card.SummonPlayer = 1;
        var buffer = duel.Messages;
        buffer.WriteMove(card, 0x08010201, card.GetInfoLocation(), EgoReason.Effect);
        buffer.WriteSet(card);
        buffer.WriteSummoning(GameMessage.Summoning, card);
        buffer.WriteSummoning(GameMessage.FlipSummoning, card);
        buffer.WriteSummoning(GameMessage.SpSummoning, card);
        card.Position = CardPosition.FaceDownDefence;
        buffer.WriteSummoning(GameMessage.SpSummoning, card);
        buffer.WritePosChange(card, CardPosition.FaceUpAttack, CardPosition.FaceDownDefence);
        duel.Damage(1, 256, EgoReason.Battle);
        var frames = buffer.DrainFrames();
        string Kcg(string data) => profile == EgoApiProfile.Kcg ? data : "";
        Frame(frames[0], GameMessage.Move, $"{CodeBytes} 01 02 01010000 08000000 {Monster} 40000000" + Kcg("01 00 01 00"));
        Frame(frames[1], GameMessage.Set, CodeBytes + Monster + Kcg("01 01"));
        Frame(frames[2], GameMessage.Summoning, CodeBytes + Monster + Kcg("01"));
        Frame(frames[3], GameMessage.FlipSummoning, CodeBytes + Monster + Kcg("01"));
        Frame(frames[4], GameMessage.SpSummoning, CodeBytes + Monster + Kcg("00000049 01 00"));
        Frame(frames[5], GameMessage.SpSummoning, "00000000 01 04 02000000 08000000" + Kcg("00000049 01 00"));
        Frame(frames[6], GameMessage.PosChange, CodeBytes + "01 04 02 01 08");
        Frame(frames[7], GameMessage.Damage, "01 00010000" + Kcg("20000000"));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void DirectAttacksZeroTheFullAbsentDefenderAndReloadUsesQueryField(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        var buffer = duel.Messages;
        buffer.WriteAttack(card, null);
        buffer.WriteBattle(card, 256, 512, true, null, 123, 123, true);
        buffer.WriteEquip(card, card);
        buffer.WriteBecomeTarget([card]);
        duel.ReloadFieldEnd();
        var frames = buffer.DrainFrames();
        Frame(frames[0], GameMessage.Attack, Monster + Empty);
        Frame(frames[1], GameMessage.Battle, $"{Monster} 00010000 00020000 01 {Empty} 00000000 00000000 00");
        Frame(frames[2], GameMessage.Equip, Monster + Monster);
        Frame(frames[3], GameMessage.BecomeTarget, "01000000" + Monster);
        Assert.Equal((byte)GameMessage.ReloadField, frames[4].RawMessage[0]);
        Assert.Equal(duel.QueryField(), frames[4].RawMessage[1..]);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void CountersNeverInjectKcgBytesIntoClassicRawStream(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        var buffer = duel.Messages;
        buffer.WriteNewTurn(1);
        buffer.WriteNewPhase(DuelPhase.Main2);
        buffer.WriteMoveTurnCount(1);
        buffer.WriteHint(5, 1, Description);
        buffer.WriteSelectYesNo(0, Description);
        var frames = buffer.DrainFrames();
        Assert.Equal(Hex("28 01 29 0001 02 05 01 88776655 0d 00 88776655"), buffer.DrainRawBytes());
        Assert.Equal(profile == EgoApiProfile.Kcg ? 5 : 4, frames.Count);
        Frame(frames[0], GameMessage.NewTurn, "01");
        Frame(frames[1], GameMessage.NewPhase, profile == EgoApiProfile.Kcg ? "0001 01" : "0001");
        if (profile == EgoApiProfile.Kcg)
            Frame(frames[2], GameMessage.NewTurn, "03000000");
        Frame(frames[^2], GameMessage.Hint, "05 01 " + (profile == EgoApiProfile.Classic ? "88776655" : DescBytes));
        Assert.False(buffer.HasMessages);
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void EntityReplacementAndPictureAreExclusiveToKcgFrames(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoCard card = CreateMonster(duel);
        EgoCardData data = card.Data;
        data.SetCodes = [8, 2, 2, 9, 3, 5];
        data.Type = 1;
        data.SignedLevel = -1;
        data.Attribute = 4;
        data.Race = (EgoRace)0x100000002UL;
        data.Attack = -2;
        data.Defense = 512;
        data.LScale = 1;
        data.RScale = 2;
        data.LinkMarker = 4;
        data.PicCode = 7;
        data.RealCode = 11;
        data.EffCode = 12;
        data.NameCode = 13;
        var buffer = duel.Messages;
        buffer.WriteEntityChange(card);
        buffer.WriteEntityChange(card, dataOnly: false);
        buffer.WriteEntityChange(card, dataOnly: false, realCard: card);
        buffer.WritePictureChange(card);
        Assert.Empty(buffer.DrainRawBytes());
        var frames = buffer.DrainFrames();
        if (profile != EgoApiProfile.Kcg)
        {
            Assert.Empty(frames);
            return;
        }
        Assert.Equal(4, frames.Count);
        const string prefix = CodeBytes + Monster + "0200030005000800 01000000 ffffffff 04000000 0200000001000000 " +
            "feffffff 00020000 01000000 02000000 04000000";
        const string realCodes = "00 0b000000 0c000000 0d000000";
        Frame(frames[0], (GameMessage)200, prefix + "01");
        Frame(frames[1], (GameMessage)200, prefix + realCodes);
        Frame(frames[2], (GameMessage)200, prefix + realCodes + Monster);
        Frame(frames[3], (GameMessage)201, "07000000" + Monster);
    }

    [Fact]
    public void KcgMarksTheFirstActualMoveOfEachGroupAndResetsBetweenOperations()
    {
        using EgoDuel duel = Create(EgoApiProfile.Kcg);
        EgoCard first = CreateMonster(duel);
        EgoCard second = duel.AddCard(2, 1, 1, CardLocation.Hand);
        EgoCard third = duel.AddCard(3, 1, 1, CardLocation.Hand);
        Assert.Equal(2, duel.LuaBridge.DuelSendToGrave(new EgoGroup([first, second])));
        Assert.Equal(1, duel.SendToGrave(third, EgoReason.Effect));
        Assert.Equal(2, duel.Release(new EgoGroup([
            duel.AddCard(4, 1, 1, CardLocation.Hand),
            duel.AddCard(5, 1, 1, CardLocation.Hand)
        ]), EgoReason.Cost));
        var moves = duel.Messages.DrainFrames().Where(f => f.MessageType == GameMessage.Move).ToArray();
        Assert.All(moves, static frame => Assert.Equal(33, frame.RawMessage.Length));
        Assert.Equal(new byte[] { 1, 0, 1, 1, 0 }, moves.Select(f => f.RawMessage[^2]));
    }

    [Theory]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void EmptyChainResponseStillCarriesBothPlayersTimings(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        EgoChainPrompt prompt = new(1, [], EgoChainContinuation.IdleMainPhase,
            HintTimingSelf: 0, HintTimingOpponent: 4);
        duel.Messages.WriteSelectChain(prompt);
        duel.Messages.WriteSelectChain(prompt with { HintTimingSelf = 0x4000000, SpecialCount = 0x7f });
        var frames = duel.Messages.DrainFrames();
        Frame(frames[0], GameMessage.SelectChain, "01 00 00 00000000 04000000 00000000");
        Frame(frames[1], GameMessage.SelectChain, "01 7f 00 00000004 04000000 00000000");
        Assert.Equal(Hex("10 01 00 00 00000000 04000000 10 01 00 7f 00000004 04000000"), duel.Messages.DrainRawBytes());
    }

    [Theory]
    [InlineData(EgoApiProfile.Classic)]
    [InlineData(EgoApiProfile.Edo)]
    [InlineData(EgoApiProfile.Kcg)]
    public void CommonLayoutsStayCompactAndCustomWriterRunsOnlyOnce(EgoApiProfile profile)
    {
        using EgoDuel duel = Create(profile);
        var buffer = duel.Messages;
        buffer.WriteSelectPlace(0, 1, 0x12345678);
        buffer.WriteSelectPlace(1, 2, 0x12345678, isDisableField: true);
        buffer.WriteShuffleDeck(1);
        buffer.WriteRecover(0, 512);
        buffer.WriteLpUpdate(1, 4096);
        buffer.WritePayLpCost(0, 256);
        buffer.WriteTossCoin(0, [0, 1]);
        buffer.WriteTossCoin(1, [1, 6], isDice: true);
        buffer.WriteChainByte(GameMessage.ChainSolved, 42);
        buffer.WriteEmpty(GameMessage.ChainEnd);
        buffer.WriteRetry();
        int calls = 0;
        buffer.WriteMessage(GameMessage.ShowHint, writer =>
        {
            calls++;
            writer.WriteUInt16(1);
            writer.WriteByte(65);
            writer.WriteByte(0);
        });
        buffer.WriteWin(0, EgoWinReason.DeckOut);
        Assert.Equal(1, calls);
        byte[] expected = Hex("12 00 01 78563412 18 01 02 78563412 20 01 5c 00 00020000 5e 01 00100000 " +
            "64 00 00010000 82 00 02 0001 83 01 02 0106 49 2a 4a 01 a4 0100 41 00 05 00 02");
        Assert.Equal(expected, buffer.DrainRawBytes());
        Assert.Equal(expected, buffer.DrainFrames().SelectMany(f => f.RawMessage));
    }
}
