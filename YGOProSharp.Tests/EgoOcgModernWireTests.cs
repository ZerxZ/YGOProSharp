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
    public void SelectionPreservesLargeBoundsCardIndicesAndMaterialLocations()
    {
        using EgoDuel duel = Create(EgoApiProfile.Kcg);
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
}
