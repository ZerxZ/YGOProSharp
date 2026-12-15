namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public override int OnSelectOption(IList<int> options)
    {
        ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        if (currentSolvingChain != null)
        {
            // 1190=Add to Hand, 1152=Special Summon
            if (options.Count == 2 && options.Contains(1190) && options.Contains(1152))
            {
                if (currentSolvingChain.IsActivateCode(CardId.BrandedOpening))
                {
                    return (CheckShouldNoMoreSpSummon(CardLocation.Deck) && !summoned && Duel.Player == 0) ? options.IndexOf(1190) : options.IndexOf(1152);
                }

                if (fusionTarget != null && (
                    currentSolvingChain.IsActivateCode(CardId.DespianQuaeritis)
                    || currentSolvingChain.IsActivateCode(CardId.TitanikladTheAshDragon)
                    || currentSolvingChain.IsActivateCode(CardId.SprindTheIrondashDragon)
                    ))
                {
                    if (fusionTarget.IsCode(CardId.FallenOfAlbaz))
                    {
                        return CheckAlbazFusion() ? options.IndexOf(1152) : options.IndexOf(1190);
                    }
                    if (fusionTarget.IsCode(CardId.GuidingQuemTheVirtuous, CardId.SpringansKitt))
                    {
                        return CheckShouldNoMoreSpSummon(CardLocation.Grave) ? options.IndexOf(1190) : options.IndexOf(1152);
                    }
                    if (fusionTarget.IsCode(CardId.AluberTheJesterOfDespia))
                    {
                        return activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) ? options.IndexOf(1190) : options.IndexOf(1152);
                    }
                    return (CheckShouldNoMoreSpSummon(CardLocation.Grave) && !summoned) ? options.IndexOf(1190) : options.IndexOf(1152);
                }
            }

            // 1190=Add to Hand, 1153=Set
            if (currentSolvingChain.IsActivateCode(CardId.AlbionTheBrandedDragon) && fusionTarget != null)
            {
                if (fusionTarget.IsOriginalCode(CardId.BrandedInHighSpirits) && Duel.Player == 0)
                {
                    return BrandedInHighSpiritsActivateCheck() ? options.IndexOf(1190) : options.IndexOf(1153);
                }
                if (fusionTarget.IsOriginalCode(CardId.BrandedInRed) && Duel.Player == 0)
                {
                    if (nadirActivated) return options.IndexOf(1153);
                    return BrandedInRedActivateCheck() != null ? options.IndexOf(1190) : options.IndexOf(1153);
                }
                if (fusionTarget.Data != null)
                {
                    bool setFlag = fusionTarget.Data.HasType(CardType.Trap);
                    setFlag |= fusionTarget.Data.HasType(CardType.QuickPlay) && Duel.Player == 0;
                    setFlag |= Bot.Hand.Count >= 6 && Duel.Player == 0;
                    return setFlag ? options.IndexOf(1153) : options.IndexOf(1190);
                }
            }
        }

        return base.OnSelectOption(options);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            List<int> zoneIdList = Util.ShuffleList(new List<int> { 5, 6 });
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 0, 2, 4 }));
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 1, 3 }));
            foreach (int zoneId in zoneIdList)
            {
                int zone = (int)System.Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                {
                    return zone;
                }
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override uint OnSelectDisfield(int hint, int count, uint available)
    {
        ChainInfo currentSovingChain = Duel.GetCurrentSolvingChainInfo();
        if (currentSovingChain != null && currentSovingChain.ActivatePlayer == 0 && currentSovingChain.IsActivateCode(CardId.SprindTheIrondashDragon))
        {
            int selected = SprindTheIrondashDragonMoveZone((int)(available & (uint)Zones.MainMonsterZones), null);
            if (selected > 0 && ((uint)selected & available) != 0)
                return (uint)selected;
        }
        return base.OnSelectDisfield(hint, count, available);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.BrandedInHighSpirits, 2))
        {
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)) return false;
            if (fusionTarget != null && fusionTarget.IsOriginalCode(CardId.TriBrigadeMercourier))
            {
                return !Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(albazFusionMonster));
            }
        }

        if (desc == Util.GetStringId(CardId.RindbrummTheStrikingDragon, 2))
        {
            bool checkFlag = Enemy.MonsterZone.Any(c => c != null);
            checkFlag |= Bot.MonsterZone.Any(c => c != null && (c.IsOriginalCode(CardId.AluberTheJesterOfDespia) || c.IsOriginalCode(CardId.SpringansKitt)));
            return checkFlag;
        }

        if (desc == Util.GetStringId(CardId.DespianLuluwalilith, 2))
        {
            bool checkFlag = Enemy.MonsterZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled());
            checkFlag |= Enemy.SpellZone.Any(c => c != null && c.IsFaceup() && !c.IsDisabled());
            return checkFlag;
        }

        if (desc == Util.GetStringId(CardId.BrandedInRed, 0))
        {
            // fix material list
            brandedInRedMaterialList = brandedInRedMaterialList.Where(c => c != null && (c.Location == CardLocation.MonsterZone || c.Location == CardLocation.Hand)).ToList();

            List<ClientCard> materialList = Bot.MonsterZone.Where(c => c != null && c.Attack <= 2500 && !c.IsCode(cannotBeFusionMaterialIdList)).ToList();
            materialList.AddRange(Bot.Hand.Where(c => c.IsMonster()
                && !(CheckWhetherCanSummon() &&
                    ((!activatedCardIdList.Contains(CardId.AluberTheJesterOfDespia) && c.IsCode(CardId.AluberTheJesterOfDespia))
                    || (!activatedCardIdList.Contains(CardId.SpringansKitt) && c.IsCode(CardId.SpringansKitt)))
                    )
                )
            );

            BrandedInRedFusionCheck(Bot.ExtraDeck, 0,
                materialList, brandedInRedMaterialList,
                out ClientCard _fusionTarget, out _);

            return _fusionTarget != null;
        }

        if (desc == Util.GetStringId(CardId.SprindTheIrondashDragon, 2))
        {
            ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
            if (currentSolvingChain != null)
            {
                int value = SprindTheIrondashDragonDestroyValue(currentSolvingChain.RelatedCard.Sequence);
                return value > 0;
            }
        }

        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        if (currentSolvingChain != null && currentSolvingChain.IsActivateCode(CardId.AlbionTheSanctifireDragon))
        {
            sanctifireSelectPositionCount++;
            if (sanctifireSelectPositionCount >= 2)
            {
                if (Duel.Phase <= DuelPhase.Main2)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
        }

        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)
            {
                bool turnDefense = false;
                if (cardData.Attack <= cardData.Defense)
                {
                    turnDefense = true;
                }
                if (turnDefense)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            if (Duel.Player == 1)
            {
                if (cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            int cardAttack = cardData.Attack;
            int bestBotAttack = Math.Max(Util.GetBestAttack(Bot), cardAttack);
            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }
}
