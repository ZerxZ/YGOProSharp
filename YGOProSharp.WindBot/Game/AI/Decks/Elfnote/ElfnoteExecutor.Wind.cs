namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public bool WantGreenFieldSummonWind()
    {
        // Wind ② is once per name. A second Wind from Green Field cannot search if ② already fired.
        if (activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
            return false;
        return Bot.HasInDeck(CardId.ElvenotesWind)
            && !Bot.HasInHand(CardId.ElvenotesWind)
            && !Bot.HasInMonstersZone(CardId.ElvenotesWind);
    }

    /// <summary>
    /// Green Field ② must send the center body so Wind can enter z2.
    /// Used Blue / used Red are fodder. Do not send Yellow that just placed Red Field.
    /// </summary>
    public bool CanGreenFieldSendCenterForWind(ClientCard center)
    {
        if (center == null || center.Controller != 0) return false;
        if (!IsUsedElvenotesBody(center)) return false;
        if (center.IsCode(CardId.ElvenotesYellow)) return false;
        if (CheckWhetherBotWillBeBanished(center)) return false;
        return IsGreenFieldAcceptableCost(center, CardAttribute.Wind);
    }

    /// <summary>
    /// Opponent chained a targeting effect on our Red/Blue/Yellow deck-search (②).
    /// Return that monster so Wind can send it as cost and dodge the negate.
    /// </summary>
    public ClientCard GetWindDodgeTarget()
    {
        if (Duel.CurrentChainInfo == null || Duel.CurrentChainInfo.Count < 2) return null;

        ClientCard searchMonster = null;
        int searchIndex = -1;
        for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
        {
            ChainInfo info = Duel.CurrentChainInfo[i];
            if (info == null || info.ActivatePlayer != 0) continue;
            if (!info.IsActivateCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow))
                continue;
            if (!info.HasLocation(CardLocation.MonsterZone)) continue;
            int searchDesc = Util.GetStringId(info.ActivateId, 0);
            if (info.ActivateDescription != searchDesc && info.ActivateDescription != -1)
                continue;

            ClientCard monster = info.RelatedCard;
            if (monster == null || monster.Controller != 0 || monster.Location != CardLocation.MonsterZone)
            {
                if (info.ActivateSequence >= 0 && info.ActivateSequence <= 4)
                    monster = Bot.MonsterZone[info.ActivateSequence];
            }
            if (monster == null || monster.Controller != 0 || monster.Location != CardLocation.MonsterZone)
                continue;
            if (!monster.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow))
                continue;
            searchMonster = monster;
            searchIndex = i;
            break;
        }
        if (searchMonster == null) return null;

        // Wind is already on the chain when its cost is selected, so LastChainPlayer
        // is us and LastChainTargets is empty. Look at opponent links after the ②.
        bool targeted = false;
        if (Duel.LastChainTargets != null)
        {
            foreach (ClientCard t in Duel.LastChainTargets)
            {
                if (SameFieldCard(t, searchMonster))
                {
                    targeted = true;
                    break;
                }
            }
        }
        if (!targeted && Util.IsChainTarget(searchMonster))
            targeted = true;
        if (!targeted && Duel.ChainTargets != null)
        {
            foreach (ClientCard t in Duel.ChainTargets)
            {
                if (SameFieldCard(t, searchMonster))
                {
                    targeted = true;
                    break;
                }
            }
        }
        if (!targeted && searchIndex >= 0)
        {
            for (int i = searchIndex + 1; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo info = Duel.CurrentChainInfo[i];
                if (info == null || info.ActivatePlayer != 1 || info.Targets == null) continue;
                foreach (ClientCard t in info.Targets)
                {
                    if (SameFieldCard(t, searchMonster))
                    {
                        targeted = true;
                        break;
                    }
                }
                if (targeted) break;
            }
        }
        if (!targeted) return null;

        ClientCard center = GetCenterMonster();
        if (!IsCenterEmpty() && center != null && !SameFieldCard(center, searchMonster))
            return null;
        if (CheckWhetherBotWillBeBanished(searchMonster)) return null;
        return searchMonster;
    }

    public ClientCard GetWindCostCard(ClientCard exclude = null)
    {
        ClientCard dodge = GetWindDodgeTarget();
        if (dodge != null) return dodge;

        List<ClientCard> candidates = new List<ClientCard>();
        candidates.AddRange(Bot.GetMonsters());
        candidates.AddRange(Bot.Hand.Where(c => c != null && c.IsMonster()));
        candidates.AddRange(Bot.GetSpells().Where(c => c != null && c.HasSetcode(SetcodeElvenotes)));

        List<ClientCard> legal = new List<ClientCard>();
        foreach (ClientCard card in candidates)
        {
            if (card == null) continue;
            if (exclude != null && card == exclude) continue;
            if (card.IsCode(CardId.ElvenotesWind))
            {
                // Script excludes the copy being summoned. A second Wind is legal Elvenotes fodder.
                int windCopies = Bot.Hand.Count(c => c != null && c.IsCode(CardId.ElvenotesWind))
                    + Bot.GetMonsters().Count(c => c != null && c.IsCode(CardId.ElvenotesWind) && c.IsFaceup());
                if (windCopies < 2) continue;
            }
            if (!card.HasSetcode(SetcodeElvenotes)) continue;
            if (IsPendulumZoneCard(card)) continue;
            // Face-down on field is not FaceupEx; script cannot take it as Wind cost.
            if ((card.Location == CardLocation.SpellZone || card.Location == CardLocation.MonsterZone)
                && card.IsFacedown())
                continue;
            // Keep Red Field for the opponent turn; do not dump it as Wind cost on own turn.
            // Opponent turn: used Red Field is a late fallback (see below).
            if (card.IsCode(CardId.RedField) && Duel.Player == 0) continue;
            if (card.IsCode(CardId.RedField) && Duel.Player == 1
                && !activatedCardIdList.Contains(CardId.RedField))
                continue;
            if (!card.IsCode(CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.ElvenotesWind,
                CardId.WhitePendulum, CardId.GreenField, CardId.InnocentArt, CardId.White7, CardId.White10, CardId.JailChicken))
            {
                if (!card.HasSetcode(SetcodeElvenotes)) continue;
            }
            if (card.IsCode(CardId.JailChicken)) continue;
            // Keep White7 / White10 / Synchro unless already negated.
            if (card.HasType(CardType.Synchro) && !card.IsDisabled()) continue;
            if (card.IsCode(CardId.White7, CardId.White10) && !card.IsDisabled()) continue;
            if (Duel.CurrentChain.Contains(card)) continue;
            if (card.IsCode(CardId.WhitePendulum) && IsPendulumZoneCard(card)) continue;
            // Own turn: unused Green Field ② still SS from deck (chicken if Wind is already in hand).
            // Dump it as Wind cost only after ②, or when ② has no monster cost.
            // Opponent turn Green ② is ignition and cannot fire; Green stays a legal cost.
            if (card.IsCode(CardId.GreenField) && !activatedCardIdList.Contains(CardId.GreenField)
                && Duel.Player == 0 && GetGreenFieldCostMonster() != null)
                continue;
            if (card.IsCode(CardId.ElvenotesRed) && CanElvenotesRedSearch()) continue;
            if (card.IsCode(CardId.ElvenotesBlue) && !activatedCardIdList.Contains(CardId.ElvenotesBlue)) continue;
            if (card.IsCode(CardId.ElvenotesYellow) && !activatedCardIdList.Contains(CardId.ElvenotesYellow)) continue;
            if (card.IsCode(CardId.InnocentArt) && !artSearched) continue;
            if (CheckWhetherBotWillBeBanished(card)) continue;
            legal.Add(card);
        }

        // Opponent turn cost order (Q5): center Elvenotes → used Art → hand duplicate 6
        // → Green → hand other Elvenotes → field other Elvenotes → used Red Field.
        if (Duel.Player == 1)
        {
            ClientCard centerElvenotes = legal.FirstOrDefault(c => c.Location == CardLocation.MonsterZone
                && c.Sequence == 2 && c.HasSetcode(SetcodeElvenotes));
            if (centerElvenotes != null) return centerElvenotes;

            ClientCard usedArt = legal.FirstOrDefault(c => c.IsCode(CardId.InnocentArt) && artSearched);
            if (usedArt != null) return usedArt;

            List<int> handDupOrder = new List<int>
            {
                CardId.ElvenotesBlue, CardId.ElvenotesRed, CardId.ElvenotesYellow, CardId.WhitePendulum
            };
            foreach (int id in handDupOrder)
            {
                ClientCard dup = legal.FirstOrDefault(c => c.Location == CardLocation.Hand && c.IsCode(id)
                    && Bot.Hand.Count(h => h != null && h.IsCode(id)) > 1);
                if (dup != null) return dup;
            }

            ClientCard green = legal.FirstOrDefault(c => c.IsCode(CardId.GreenField));
            if (green != null) return green;

            ClientCard handOther = legal.FirstOrDefault(c => c.Location == CardLocation.Hand
                && c.HasSetcode(SetcodeElvenotes) && !c.IsCode(CardId.ElvenotesWind));
            if (handOther != null) return handOther;

            ClientCard fieldOther = legal.FirstOrDefault(c =>
                (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.SpellZone)
                && c.HasSetcode(SetcodeElvenotes) && !c.IsCode(CardId.RedField));
            if (fieldOther != null) return fieldOther;

            ClientCard usedRedField = legal.FirstOrDefault(c => c.IsCode(CardId.RedField)
                && activatedCardIdList.Contains(CardId.RedField)
                && !Duel.CurrentChain.Contains(c));
            if (usedRedField != null) return usedRedField;

            return legal.FirstOrDefault();
        }

        ClientCard usedBlue = legal.FirstOrDefault(c => c.Location == CardLocation.MonsterZone && c.IsCode(CardId.ElvenotesBlue));
        if (usedBlue != null) return usedBlue;

        List<ClientCard> extraSix = legal.Where(c => c.Location == CardLocation.Hand && IsElvenotesSixStar(c)
            && Bot.Hand.Count(h => h != null && h.IsCode(c.Id)) > 1).ToList();
        if (extraSix.Count > 0) return extraSix[0];

        ClientCard usedArtOwn = legal.FirstOrDefault(c => c.IsCode(CardId.InnocentArt) && artSearched);
        if (usedArtOwn != null) return usedArtOwn;

        ClientCard usedGreen = legal.FirstOrDefault(c => c.IsCode(CardId.GreenField) && activatedCardIdList.Contains(CardId.GreenField)
            && (Bot.HasInMonstersZone(CardId.ElvenotesWind) || Bot.HasInHand(CardId.ElvenotesWind)));
        if (usedGreen != null) return usedGreen;

        // Yellow ② places Red Field from hand or deck. Do not send Yellow while a copy is still only in hand.
        if (Bot.HasInSpellZone(CardId.RedField) || (!Bot.HasInDeck(CardId.RedField) && !Bot.HasInHand(CardId.RedField)))
        {
            ClientCard yellow = legal.FirstOrDefault(c => c.IsCode(CardId.ElvenotesYellow));
            if (yellow != null) return yellow;
        }

        ClientCard greenOwn = legal.FirstOrDefault(c => c.IsCode(CardId.GreenField));
        if (greenOwn != null) return greenOwn;

        return legal.FirstOrDefault();
    }
}
