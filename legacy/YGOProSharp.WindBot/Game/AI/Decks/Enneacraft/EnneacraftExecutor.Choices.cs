namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    public override int OnSelectOption(IList<int> options)
    {
        if (options == null || options.Count == 0)
            return base.OnSelectOption(options);

        if (optionMode == OptionMode.ReverthGrave)
        {
            int setDesc = Util.GetStringId(CardId.Reverth, 2);
            int flipDesc = Util.GetStringId(CardId.Reverth, 3);
            int setIndex = IndexOfOption(options, setDesc);
            int flipIndex = IndexOfOption(options, flipDesc);
            bool preferSet = OpenMonsterZones() > 0
                && Bot.Hand.Any(c => c != null && IsCore(c.Id) && !HasCoreOnMonsterZone(c.Id));
            int index;
            bool chooseSet;

            if (preferSet && setIndex >= 0)
            {
                index = setIndex;
                chooseSet = true;
            }
            else if (flipIndex >= 0)
            {
                index = flipIndex;
                chooseSet = false;
            }
            else
            {
                index = setIndex >= 0 ? setIndex : 0;
                chooseSet = setIndex >= 0;
            }

            optionMode = OptionMode.None;
            reverthGravePending = false;
            selectionMode = chooseSet ? SelectionMode.SpecialSet : SelectionMode.ReverthFlip;
            return index;
        }

        if (optionMode == OptionMode.EnneapolisDestination)
        {
            int wanted = Util.GetStringId(CardId.Enneapolis,
                enneapolisDestination == EnneapolisDestination.PendulumZone ? 3 : 4);
            int index = IndexOfOption(options, wanted);
            optionMode = OptionMode.None;
            if (index >= 0)
                return index;
        }

        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (pendingAstaOptionalBanish)
        {
            pendingAstaOptionalBanish = false;
            return true;
        }
        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (IsEnneacraftMonsterId(cardId) && positions != null
            && positions.Contains(CardPosition.FaceDownDefence))
            return CardPosition.FaceDownDefence;
        return base.OnSelectPosition(cardId, positions);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            int preferred = PreferredMonsterZone(cardId);
            int bit = 1 << preferred;
            if ((available & bit) != 0)
                return bit;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    private int IndexOfOption(IList<int> options, int value)
    {
        for (int i = 0; i < options.Count; ++i)
        {
            if (options[i] == value)
                return i;
        }
        return -1;
    }
}
