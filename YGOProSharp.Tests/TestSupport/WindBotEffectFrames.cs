using WindBot.Game.AI;

namespace YGOProSharp.Tests.TestSupport;

internal static class WindBotEffectFrames
{
    internal const int Source = 1001;
    internal const int Target = 1002;
    internal const int Other = 1003;

    internal static byte[] Code(int code)
    {
        byte[] bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, code);
        return bytes;
    }

    internal static int Open(WindBotTestMatch match, int source = Source, params int[] hand)
    {
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, (byte)(hand.Length + 1), .. Code(source), .. hand.SelectMany(Code)]);
        return Idle(match, source, CardLocation.Hand);
    }

    internal static int Idle(WindBotTestMatch match, int source, CardLocation location)
    {
        byte[] action = match.Ask([(byte)GameMessage.SelectIdleCmd, 0,
            0, 0, 0, 0, 0, 1, .. Code(source), 0, (byte)location, 0, .. Code(123), 0, 1, 0]);
        return BinaryPrimitives.ReadInt32LittleEndian(action);
    }

    internal static void MoveFromHand(WindBotTestMatch match, int code, byte index, CardLocation zone, byte slot)
    {
        match.Feed([(byte)GameMessage.Move, .. Code(code), 0, (byte)CardLocation.Hand, index, 0,
            0, (byte)zone, slot, (byte)CardPosition.FaceUpAttack, .. Code(0)]);
    }

    internal static void Activate(WindBotTestMatch match, int code = Source, byte side = 0, byte link = 1,
        int desc = 123, CardLocation trigger = CardLocation.Hand, byte slot = 0, CardLocation location = CardLocation.SpellZone)
    {
        match.Feed([(byte)GameMessage.Chaining, .. Code(code), side, (byte)location, 0,
            (byte)CardPosition.FaceUpAttack, side, (byte)trigger, slot, .. Code(desc), link]);
    }

    internal static byte Search(WindBotTestMatch match, int first = Other, int second = Target, int hint = HintMsg.AddToHand) =>
        Select(match, CardLocation.Deck, hint, first, second);

    internal static byte Select(WindBotTestMatch match, CardLocation zone, int hint, int first, int second)
    {
        match.Feed([(byte)GameMessage.Hint, 3, 0, .. Code(hint)]);
        var choice = match.Ask([(byte)GameMessage.SelectCard, 0, 0, 1, 1, 2,
            .. Code(first), 0, (byte)zone, 0, 0,
            .. Code(second), 0, (byte)zone, 1, 0]);
        Assert.Equal(2, choice.Length);
        Assert.Equal(1, choice[0]);
        return choice[1];
    }
}
