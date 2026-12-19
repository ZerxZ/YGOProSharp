using WindBot.Game.AI;

namespace WindBot.Game;

public partial class GameAI
{
    // 公开重载供 C# 卡组与 Lua 绑定调用，队列顺序和生命周期由 ExecutorSelections 统一管理。
    internal ExecutorSelections Selections;

    public void SelectCard(ClientCard card) => Selections.Start(new(card));
    public void SelectCard(IList<ClientCard> cards) => Selections.Start(new(cards));
    public void SelectCard(int cardId) => Selections.Start(new(cardId));
    public void SelectCard(IList<int> ids) => Selections.Start(new(ids));
    public void SelectCard(params int[] ids) => Selections.Start(new(ids));
    public void SelectCard(CardLocation loc) => Selections.Start(new(loc));

    public void SelectNextCard(ClientCard card) => Selections.Append(new(card));
    public void SelectNextCard(IList<ClientCard> cards) => Selections.Append(new(cards));
    public void SelectNextCard(int cardId) => Selections.Append(new(cardId));
    public void SelectNextCard(IList<int> ids) => Selections.Append(new(ids));
    public void SelectNextCard(params int[] ids) => Selections.Append(new(ids));
    public void SelectNextCard(CardLocation loc) => Selections.Append(new(loc));

    public void SelectThirdCard(ClientCard card) => Selections.Append(new(card));
    public void SelectThirdCard(IList<ClientCard> cards) => Selections.Append(new(cards));
    public void SelectThirdCard(int cardId) => Selections.Append(new(cardId));
    public void SelectThirdCard(IList<int> ids) => Selections.Append(new(ids));
    public void SelectThirdCard(params int[] ids) => Selections.Append(new(ids));
    public void SelectThirdCard(CardLocation loc) => Selections.Append(new(loc));

    public void SelectMaterials(ClientCard card, int hint = 0) => Selections.SetMaterials(new(card), hint);
    public void SelectMaterials(IList<ClientCard> cards, int hint = 0) => Selections.SetMaterials(new(cards), hint);
    public void SelectMaterials(int cardId, int hint = 0) => Selections.SetMaterials(new(cardId), hint);
    public void SelectMaterials(IList<int> ids, int hint = 0) => Selections.SetMaterials(new(ids), hint);
    public void SelectMaterials(CardLocation loc, int hint = 0) => Selections.SetMaterials(new(loc), hint);

    public void CleanSelectMaterials() => Selections.SetMaterials(null, 0);
    public bool HaveSelectedCards() => Selections.HasCards;
    public CardSelector GetSelectedCards() => Selections.TakeCard();
    public bool HaveSelectedPosition() => Selections.HasPosition;
    public CardPosition GetSelectedPosition() => Selections.TakePosition();

    public void SelectPosition(CardPosition pos) => Selections.Enqueue(pos);
    public void SelectPlace(int zones) => Selections.Place = zones;
    public void SelectOption(int opt) => Selections.Option = opt;
    public void SelectNumber(int number) => Selections.Number = number;
    public void SelectAttribute(CardAttribute attribute) => Selections.SetAttributes([attribute]);
    public void SelectAttributes(CardAttribute[] attributes) => Selections.SetAttributes([.. attributes]);
    public void SelectRace(CardRace race) => Selections.SetRaces([race]);
    public void SelectRaces(CardRace[] races) => Selections.SetRaces([.. races]);
    public void SelectAnnounceID(int id) => Selections.Announcement = id;
    public void SelectYesNo(bool opt) => Selections.YesNo = opt;

    public int OnSelectOption(IList<int> options)
    {
        int preferred = Selections.Option ?? -1;
        Selections.Option = null;
        int result = Executor.OnSelectOption(options);
        if ((uint)result < options.Count)
            return result;
        return (uint)preferred < options.Count ? preferred : 0;
    }

    public uint OnSelectPlace(int cardId, int count, uint available)
    {
        int preferred = Selections.Place;
        Selections.Place = 0;
        return count > 1
            ? OnSelectDisfield(cardId, count, available)
            : PlacementPolicy.Place(Executor, cardId, available, preferred);
    }

    public uint OnSelectDisfield(int hint, int count, uint available)
    {
        uint selected = Executor.OnSelectDisfield(hint, count, available);
        return PlacementPolicy.Disable(count, available, selected, PlacementPolicy.Reserved(this), hint == HintMsg.DisableZone);
    }

    public CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (positions == null || positions.Count == 0)
            return CardPosition.FaceUpAttack;

        // 允许执行器在回调内检查已有预选。无论最终采纳哪一项，本次只消费一个表示形式。
        var result = Executor.OnSelectPosition(cardId, positions);
        var preferred = GetSelectedPosition();
        if (positions.Contains(result))
            return result;
        return positions.Contains(preferred) ? preferred : positions[0];
    }

    public bool OnSelectYesNo(int desc)
    {
        if (Selections.YesNo is bool preferred)
        {
            Selections.YesNo = null;
            EffectPlans?.Answer(null);
            return preferred;
        }
        if (!IsTag && _skills?.SelectYesNo(desc) is bool answer)
            return answer;
        return Executor.OnSelectYesNo(desc);
    }

    public int OnAnnounceCard(IList<int> avail)
    {
        int announced = Selections.Announcement;
        Selections.Announcement = 0;

        if (avail == null || avail.Count == 0)
            return announced > 0 ? announced : 0;

        int selected = Executor.OnAnnounceCard(avail);
        if (avail.Contains(selected))
            return selected;
        if (avail.Contains(announced))
            return announced;
        if (announced > 0)
            Logger.WriteErrorLine("Pre-announced card cant be used: " + announced);
        return avail[0];
    }

    public int OnAnnounceNumber(IList<int> numbers)
    {
        int? preferred = Selections.Number;
        Selections.Number = null;
        if (numbers == null || numbers.Count == 0)
            return 0;
        int index = preferred.HasValue ? numbers.IndexOf(preferred.Value) : -1;
        return index >= 0 ? index : WindBotRuntime.Random.Next(0, numbers.Count);
    }

    public virtual IList<CardAttribute> OnAnnounceAttrib(int count, IList<CardAttribute> attributes) =>
        Selections.TakeAttributes(count, attributes);

    public virtual IList<CardRace> OnAnnounceRace(int count, IList<CardRace> races) =>
        Selections.TakeRaces(count, races);

    public IList<int> OnSelectCounter(int type, int quantity, IList<ClientCard> cards, IList<int> counters)
    {
        var used = new int[counters.Count];
        for (int i = 0; i < counters.Count && quantity > 0; i++)
        {
            used[i] = Math.Min(counters[i], quantity);
            quantity -= used[i];
        }
        return used;
    }

    public IList<ClientCard> OnCardSorting(IList<ClientCard> cards) =>
        Executor.OnCardSorting(cards) ?? cards.ToList();
}
