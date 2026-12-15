namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public int SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false) =>
        PickOpenSpellZone(card ?? Card, avoid_Impermanence, preferSafeColumn: true);

    public int SelectSetPlace(List<int> avoid_list = null)
    {
        List<int> list = new List<int> { 0, 1, 2, 3, 4 };
        Util.ShuffleListInPlace(list);
        foreach (int seq in list)
        {
            int zone = (int)System.Math.Pow(2, seq);
            if (Bot.SpellZone[seq] == null)
            {
                if (avoid_list != null && avoid_list.Contains(seq)) continue;
                return zone;
            }
            ;
        }
        return 0;
    }

    public int get_Hexstia_linkzone(int zone)
    {
        if (zone >= 0 && zone < 4) return zone + 1;
        if (zone == 5) return 1;
        if (zone == 6) return 3;
        return -1;
    }

    public bool get_linked_by_Hexstia(int place)
    {
        if (place == 0) return false;
        if (place == 2 || place == 4)
        {
            int last_place = place - 1;
            return (Bot.MonsterZone[last_place] != null && Bot.MonsterZone[last_place].IsCode(CardId.Hexstia));
        }
        if (place == 1 || place == 3)
        {
            int last_place_1, last_place_2;
            if (place == 1)
            {
                last_place_1 = 0;
                last_place_2 = 5;
            }
            else
            {
                last_place_1 = 2;
                last_place_2 = 6;
            }
            if (Bot.MonsterZone[last_place_1] != null && Bot.MonsterZone[last_place_1].IsCode(CardId.Hexstia)) return true;
            if (Bot.MonsterZone[last_place_2] != null && Bot.MonsterZone[last_place_2].IsCode(CardId.Hexstia)) return true;
            return false;
        }
        return false;
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (Util.IsTurn1OrMain2()
            && (cardId == CardId.Meluseek || cardId == CardId.Silquitous))
        {
            return CardPosition.FaceUpDefence;
        }
        return 0;
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0)
        {
            if (location == CardLocation.SpellZone)
            {
                // unfinished
            }
            else if (location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Linkuriboh)
                {
                    if ((Zones.z5 & available) > 0) return Zones.z5;
                    if ((Zones.z6 & available) > 0) return Zones.z6;
                    for (int i = 4; i >= 0; --i)
                    {
                        if (Bot.MonsterZone[i] == null)
                        {
                            int place = (int)System.Math.Pow(2, i);
                            return place;
                        }
                    }
                }
                if (isAltergeist(cardId))
                {
                    if (Bot.HasInMonstersZone(CardId.Hexstia))
                    {
                        for (int i = 0; i < 7; ++i)
                        {
                            if (i == 4) continue;
                            if (Bot.MonsterZone[i] != null && Bot.MonsterZone[i].IsCode(CardId.Hexstia))
                            {
                                int next_index = get_Hexstia_linkzone(i);
                                if (next_index != -1 && (available & (int)(System.Math.Pow(2, next_index))) > 0)
                                {
                                    return (int)(System.Math.Pow(2, next_index));
                                }
                            }
                        }
                    }
                    if (cardId == CardId.Hexstia)
                    {
                        // ex zone
                        if ((Zones.z5 & available) > 0 && Bot.MonsterZone[1] != null && isAltergeist(Bot.MonsterZone[1])) return Zones.z5;
                        if ((Zones.z6 & available) > 0 && Bot.MonsterZone[3] != null && isAltergeist(Bot.MonsterZone[3])) return Zones.z6;
                        if (((Zones.z6 & available) > 0 && Bot.MonsterZone[3] != null && !isAltergeist(Bot.MonsterZone[3]))
                            || ((Zones.z5 & available) > 0 && Bot.MonsterZone[1] == null)) return Zones.z5;
                        if (((Zones.z5 & available) > 0 && Bot.MonsterZone[1] != null && !isAltergeist(Bot.MonsterZone[1]))
                            || ((Zones.z6 & available) > 0 && Bot.MonsterZone[3] == null)) return Zones.z6;
                        // main zone
                        for (int i = 1; i < 5; ++i)
                        {
                            if (Bot.MonsterZone[i] != null && isAltergeist(Bot.MonsterZone[i]))
                            {
                                if ((available & (int)System.Math.Pow(2, i - 1)) > 0) return (int)System.Math.Pow(2, i - 1);
                            }
                        }
                    }
                    // 1 or 3
                    if ((Zones.z1 & available) > 0) return Zones.z1;
                    if ((Zones.z3 & available) > 0) return Zones.z3;
                }
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }
}
