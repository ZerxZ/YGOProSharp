namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    private int SelectSpellZone(int cardId, int available)
    {
        string enemySet = EnemyFacedownSpellSeqStr();
        if (cardId == CardId.WhitePendulum || cardId == CardId.MixedHellGod)
        {
            bool z0Avail = (available & Zones.z0) != 0;
            bool z4Avail = (available & Zones.z4) != 0;
            bool z0Safe = z0Avail && !SpellZoneFacesEnemySet(0)
                && !infiniteImpermanenceNegatedColumns.Contains(0);
            bool z4Safe = z4Avail && !SpellZoneFacesEnemySet(4)
                && !infiniteImpermanenceNegatedColumns.Contains(4);
            int picked = 0;
            int pickedId = -1;
            if (z0Safe)
            {
                picked = Zones.z0;
                pickedId = 0;
            }
            else if (z4Safe)
            {
                picked = Zones.z4;
                pickedId = 4;
            }
            else if (z0Avail)
            {
                picked = Zones.z0;
                pickedId = 0;
            }
            else if (z4Avail)
            {
                picked = Zones.z4;
                pickedId = 4;
            }
            if (picked != 0)
            {
                ElfnoteLog("OnSelectPlace S/T " + cardId + " zone=" + pickedId
                    + " available=" + available + " enemySet=" + enemySet);
                return picked;
            }
        }
        else
        {
            // Prefer 1/2/3, then pendulum, skipping resolved Imperm columns and columns
            // facing an enemy set S/T (Imperm column lock). Still place if none are safe.
            List<int> spellZones = Util.ShuffleList(new List<int> { 1, 2, 3 });
            spellZones.AddRange(Util.ShuffleList(new List<int> { 0, 4 }));
            int fallbackSet = 0;
            int fallbackSetId = -1;
            int fallbackImperm = 0;
            int fallbackImpermId = -1;
            foreach (int zoneId in spellZones)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) == 0 || Bot.SpellZone[zoneId] != null)
                    continue;
                if (infiniteImpermanenceNegatedColumns.Contains(zoneId))
                {
                    if (fallbackImperm == 0)
                    {
                        fallbackImperm = zone;
                        fallbackImpermId = zoneId;
                    }
                    continue;
                }
                if (SpellZoneFacesEnemySet(zoneId))
                {
                    if (fallbackSet == 0)
                    {
                        fallbackSet = zone;
                        fallbackSetId = zoneId;
                    }
                    continue;
                }
                ElfnoteLog("OnSelectPlace S/T " + cardId + " zone=" + zoneId
                    + " available=" + available + " enemySet=" + enemySet);
                return zone;
            }
            if (fallbackSet != 0)
            {
                ElfnoteLog("OnSelectPlace S/T " + cardId + " zone=" + fallbackSetId
                    + " available=" + available + " enemySet=" + enemySet
                    + " no safe column, use set column");
                return fallbackSet;
            }
            if (fallbackImperm != 0)
            {
                ElfnoteLog("OnSelectPlace S/T " + cardId + " zone=" + fallbackImpermId
                    + " available=" + available + " enemySet=" + enemySet
                    + " no safe column, use Imperm column");
                return fallbackImperm;
            }
        }
        return 0;
    }

    private int SelectMonsterZone(int cardId, int available)
    {
        if (cardId == CardId.ElvenotesWind)
        {
            bool canCenter = (available & Zones.z2) != 0 && Bot.MonsterZone[2] == null;
            ElfnoteLog("OnSelectPlace Wind canCenter=" + canCenter + " available=" + available);
        }
        // Rule 1 NS chicken: never take z2; Red/Blue/Yellow can only SS into center.
        if (cardId == CardId.JailChicken && nsChickenOffCenterForWhite10)
        {
            ElfnoteLog("OnSelectPlace Chicken: keep off z2 for White10 dodge NS");
            int extraDodge = SelectExtraMonsterZone(available);
            if (extraDodge != 0) return extraDodge;
            List<int> sideDodge = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in sideDodge)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }
        // Opening combo: Medius ① / Mixed P SS chicken into z2 so a late Fuwalos
        // still has a +3 target. NS Medius stays off-center. Accel ① chicken
        // stays off z2 for Yellow.
        if (IsOpeningComboTurn() && cardId == CardId.JailChicken)
        {
            ChainInfo chickenSolving = Duel.GetCurrentSolvingChainInfo();
            bool ownSolving = chickenSolving != null && chickenSolving.ActivatePlayer == 0;
            bool accelReviveChicken = ownSolving && chickenSolving.IsActivateCode(CardId.AccelSynchroStardust);
            bool mediusOrMixedChicken = ownSolving
                && chickenSolving.IsActivateCode(CardId.MediusTheInnocent, CardId.MixedHellGod);
            if (accelReviveChicken)
            {
                ElfnoteLog("OnSelectPlace Accel ① chicken off z2");
                int extraAccel = SelectExtraMonsterZone(available);
                if (extraAccel != 0) return extraAccel;
                List<int> sideAccel = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
                foreach (int zoneId in sideAccel)
                {
                    int zone = (int)Math.Pow(2, zoneId);
                    if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                        return zone;
                }
            }
            else if (mediusOrMixedChicken && (available & Zones.z2) != 0 && Bot.MonsterZone[2] == null)
            {
                ElfnoteLog("OnSelectPlace opening Medius/Mixed chicken to z2");
                return Zones.z2;
            }
        }
        bool mustCenter = NeedCenterCard(cardId) || cardId == CardId.ElvenotesWind;
        ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
        bool white10Solving = solving != null && solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.White10);
        bool white7Solving = solving != null && solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.White7);
        if (white10Solving && Duel.Player == 1)
        {
            // Unused Wind ② needs z2. Else chicken occupies z2 so Red/Blue/Yellow
            // sit in a side main zone and can ③ immediately. Else Yellow-Red-Blue.
            if ((available & Zones.z2) != 0 && Bot.MonsterZone[2] == null
                && White10EnemyTurnWantsThisCardInCenter(cardId))
            {
                ElfnoteLog("OnSelectPlace White10 enemy z2 card=" + cardId
                    + " want=" + White10EnemyTurnCenterCardId());
                return Zones.z2;
            }
            // Red/Blue/Yellow must enter a main-zone side slot for ③ swap (sequence<5)
            if (cardId == CardId.ElvenotesRed || cardId == CardId.ElvenotesBlue || cardId == CardId.ElvenotesYellow)
            {
                List<int> sideRby = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
                foreach (int zoneId in sideRby)
                {
                    int zone = (int)Math.Pow(2, zoneId);
                    if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                        return zone;
                }
            }
            int extraPlace = SelectExtraMonsterZone(available);
            if (extraPlace != 0) return extraPlace;
            List<int> side = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in side)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        // After our White 10 bounces: chicken into z2 only when +3 can still make White 10.
        // Unused Wind ② takes z2 next. Otherwise leave z2 empty for unused Yellow/Red/Blue hand-SS.
        if (white10Solving && Duel.Player == 0)
        {
            bool chickenWantsCenter = cardId == CardId.JailChicken
                && !activatedCardIdList.Contains(CardId.JailChicken + 1)
                && Bot.HasInExtra(CardId.White10)
                && (available & Zones.z2) != 0
                && Bot.MonsterZone[2] == null;
            if (chickenWantsCenter)
                return Zones.z2;
            if (cardId == CardId.JailChicken && activatedCardIdList.Contains(CardId.JailChicken + 1))
                ElfnoteLog("OnSelectPlace White10: keep chicken off z2, +3 already used");
            // Unused Wind ② only works in z2. After +3, chicken stays off-center so Wind can take it.
            bool windWantsCenter = cardId == CardId.ElvenotesWind
                && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
                && (available & Zones.z2) != 0
                && Bot.MonsterZone[2] == null;
            if (windWantsCenter)
            {
                ElfnoteLog("OnSelectPlace White10: Wind to z2 for unused ②");
                return Zones.z2;
            }
            int extraOur = SelectExtraMonsterZone(available);
            if (extraOur != 0) return extraOur;
            List<int> sideOur = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in sideOur)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        // Own-turn White 7: leave z2 for unused hand Red/Blue/Yellow, including a 6-star
        // chicken GY ③ is about to search (place happens before that trigger).
        if (cardId == CardId.White7 && Duel.Player == 0
            && (HandHasSixStarWaitingToSs() || ChickenGySearchWillAddHandSixStar()))
        {
            ElfnoteLog("OnSelectPlace White7: leave z2 for hand 6-star gySearch="
                + ChickenGySearchWillAddHandSixStar());
            int extraWhite7 = SelectExtraMonsterZone(available);
            if (extraWhite7 != 0) return extraWhite7;
            List<int> sideWhite7 = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in sideWhite7)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        // Own-turn White 7 ② SS is effect SS (no inherent z2 lock). If a hand 6-star
        // still needs center, put this Red/Blue/Yellow in a main side slot (sequence<5).
        if (white7Solving && Duel.Player == 0
            && (cardId == CardId.ElvenotesRed || cardId == CardId.ElvenotesBlue || cardId == CardId.ElvenotesYellow)
            && (HandHasSixStarWaitingToSs() || ChickenGySearchWillAddHandSixStar()))
        {
            ElfnoteLog("OnSelectPlace White7 ② RBY off z2 for hand 6-star card=" + cardId);
            List<int> sideWhite7Rby = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in sideWhite7Rby)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        // Opponent turn White 7: ② SS works off-center; ATK boost needs z2 but we usually want disruption SS, not a 3000 beater.
        // Prefer Extra/side so z2 stays free for Yellow / Wind / other center-locked bodies.
        // If center empty and no Wind/RBY swap intent, White 7 may take center.
        if (cardId == CardId.White7 && Duel.Player == 1)
        {
            bool keepCenterForWindOrRby = WantWindEnemyTurnSsChicken()
                || DeckHasRbySwapTarget()
                || (Bot.HasInGraveyard(CardId.ElvenotesWind) && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
                || Bot.Graveyard.Any(c => c != null && CanRbySwapNow(c.Id, true));
            if (keepCenterForWindOrRby || Bot.MonsterZone[2] != null)
            {
                ElfnoteLog("OnSelectPlace White7: enemy turn off-center");
                int extraEnemy = SelectExtraMonsterZone(available);
                if (extraEnemy != 0) return extraEnemy;
                List<int> sideEnemy = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
                foreach (int zoneId in sideEnemy)
                {
                    int zone = (int)Math.Pow(2, zoneId);
                    if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                        return zone;
                }
            }
        }

        // Opponent turn: RBY for ③ must sit in main side (sequence<5), never EMZ.
        if (Duel.Player == 1 && Bot.MonsterZone[2] != null
            && (cardId == CardId.ElvenotesRed || cardId == CardId.ElvenotesBlue || cardId == CardId.ElvenotesYellow))
        {
            List<int> sideRby = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in sideRby)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        if (mustCenter)
        {
            if ((available & Zones.z2) != 0 && Bot.MonsterZone[2] == null)
                return Zones.z2;
        }
        else
        {
            int extraPlace = SelectExtraMonsterZone(available);
            if (extraPlace != 0) return extraPlace;
            List<int> preferSide = Util.ShuffleList(new List<int> { 0, 4, 1, 3 });
            foreach (int zoneId in preferSide)
            {
                int zone = (int)Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        if ((available & Zones.z2) != 0 && Bot.MonsterZone[2] == null && mustCenter)
            return Zones.z2;
        return 0;
    }

    /// <summary>
    /// Our S/T sequence faces the opponent's 4-seq column. A facedown there may be Imperm.
    /// </summary>
    public bool SpellZoneFacesEnemySet(int zoneId)
    {
        if (zoneId < 0 || zoneId > 4) return false;
        ClientCard enemySpell = Enemy.SpellZone[4 - zoneId];
        return enemySpell != null && enemySpell.IsFacedown();
    }

    public string EnemyFacedownSpellSeqStr()
    {
        List<string> seqs = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            ClientCard spell = Enemy.SpellZone[i];
            if (spell != null && spell.IsFacedown())
                seqs.Add(i.ToString());
        }
        return string.Join(",", seqs.ToArray());
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0)
        {
            int selected = location switch
            {
                CardLocation.SpellZone or CardLocation.PendulumZone => SelectSpellZone(cardId, available),
                CardLocation.MonsterZone => SelectMonsterZone(cardId, available),
                _ => 0
            };
            if (selected != 0) return selected;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public int SelectExtraMonsterZone(int available)
    {
        List<int> extra = Util.ShuffleList(new List<int> { 5, 6 });
        foreach (int zoneId in extra)
        {
            int zone = (int)Math.Pow(2, zoneId);
            if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                return zone;
        }
        return 0;
    }
}
