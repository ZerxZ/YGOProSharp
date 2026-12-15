namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private struct ZoneData
    {
        public int Zone;
        public ClientCard[] CheckZone;
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.Maliss_White_Binder, 3))
            return true;
        if (desc == Util.GetStringId(CardId.Maliss_MTP_07, 3))
            return Enemy.GetMonsters().Count(i => !i.IsShouldNotBeTarget()) + Enemy.GetSpells().Count(i => !i.IsShouldNotBeTarget() && (i.HasType(CardType.Field | CardType.Continuous | CardType.Equip) || i.IsFacedown())) > 0;
        return base.OnSelectYesNo(desc);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            if (new List<int> { CardId.Maliss_Red_Ransom, CardId.Splash_Mage }.Contains(cardId))
                AI.SendCustomChat(0);

            if (cardId == CardId.Cyberse_Wicckid)
            {
                if ((Zones.z6 & available) > 0 && (Bot.MonsterZone[3] == null || Bot.MonsterZone[4] == null)) return Zones.z6;
                if ((Zones.z5 & available) > 0 && (Bot.MonsterZone[1] == null || Bot.MonsterZone[2] == null)) return Zones.z5;
                if ((Zones.ExtraMonsterZones & available) > 0) return Zones.ExtraMonsterZones & available;
            }
            if (cardId == CardId.Allied_Code_Talker_Ignister)
            {
                if ((Zones.z6 & available) > 0 && (Bot.MonsterZone[3] == null || Bot.MonsterZone[4] == null)) return Zones.z6;
                if ((Zones.z5 & available) > 0 && (Bot.MonsterZone[0] == null || Bot.MonsterZone[1] == null)) return Zones.z5;
            }
            if (Bot.HasInMonstersZone(CardId.Cyberse_Wicckid) && Count.CheckCard(CardId.Cyberse_Wicckid))
            {
                int seq = 0;
                for (int i = 0; i < 7; ++i)
                    if (Bot.MonsterZone[i] != null && Bot.MonsterZone[i].IsCode(CardId.Cyberse_Wicckid)) seq = i;
                if (seq == 5)
                {
                    if ((Zones.z1 & available) > 0) return Zones.z1;
                    if ((Zones.z2 & available) > 0) return Zones.z2;
                }
                else if (seq == 6)
                {
                    if ((Zones.z3 & available) > 0) return Zones.z3;
                    if ((Zones.z4 & available) > 0) return Zones.z4;
                }
            }
            if (cardId == CardId.Transcode_Talker)
            {
                if ((Zones.z6 & available) > 0 && Bot.MonsterZone[3] == null) return Zones.z6;
                if ((Zones.z5 & available) > 0 && Bot.MonsterZone[1] == null) return Zones.z5;
                if ((Zones.z0 & available) > 0 && Bot.MonsterZone[1] == null) return Zones.z0;
                if ((Zones.z1 & available) > 0 && Bot.MonsterZone[2] == null) return Zones.z1;
                if ((Zones.z2 & available) > 0 && Bot.MonsterZone[3] == null) return Zones.z2;
                if ((Zones.z3 & available) > 0 && Bot.MonsterZone[4] == null) return Zones.z3;
            }
            if (cardId == CardId.Allied_Code_Talker_Ignister)
            {
                ZoneData[] zoneData = new ZoneData[] {
                    new ZoneData { Zone = Zones.z0, CheckZone = new ClientCard[] { Bot.MonsterZone[1] } },
                    new ZoneData { Zone = Zones.z1, CheckZone = new ClientCard[] { Bot.MonsterZone[0], Bot.MonsterZone[2] } },
                    new ZoneData { Zone = Zones.z2, CheckZone = new ClientCard[] { Bot.MonsterZone[1], Bot.MonsterZone[3] } },
                    new ZoneData { Zone = Zones.z3, CheckZone = new ClientCard[] { Bot.MonsterZone[2], Bot.MonsterZone[4] } },
                    new ZoneData { Zone = Zones.z4, CheckZone = new ClientCard[] { Bot.MonsterZone[3] } },
                    new ZoneData { Zone = Zones.z5, CheckZone = new ClientCard[] { Bot.MonsterZone[0], Bot.MonsterZone[1], Bot.MonsterZone[2] } },
                    new ZoneData { Zone = Zones.z6, CheckZone = new ClientCard[] { Bot.MonsterZone[2], Bot.MonsterZone[3], Bot.MonsterZone[4] } }
                };

                int maxNullCount = -1;
                int selectedZone = 0;

                foreach (ZoneData data in zoneData)
                {
                    if ((data.Zone & available) == 0)
                        continue;

                    int nullCount = data.CheckZone.Count(card => card == null);
                    if (nullCount > maxNullCount)
                    {
                        maxNullCount = nullCount;
                        selectedZone = data.Zone;
                    }
                }

                if (maxNullCount >= 0)
                {
                    return selectedZone;
                }
            }
            if ((Zones.z6 & available) > 0) return Zones.z6;
            if ((Zones.z5 & available) > 0) return Zones.z5;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }
}
