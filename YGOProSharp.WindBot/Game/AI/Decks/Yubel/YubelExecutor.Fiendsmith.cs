namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    // 刻魔使的墓地效果按回合重置，其余记录跟随本局的展开进度。
    private bool _engraverGraveUsed;
    private bool _moonSummoned;
    private bool _requiemSummoned;
    private bool _necroquipSummoned;

    private bool ActTract()
    {
        if (Card.Location != CardLocation.Hand || _requiemSummoned) return false;
        AI.SelectCard(CardId.FABLED_LURRIE);
        AI.SelectNextCard(CardId.FABLED_LURRIE);
        return true;
    }

    private bool ActParadise()
    {
        if (Card.Location != CardLocation.Grave || !CanRespondToLastChain()) return false;
        if (Bot.HasInMonstersZoneOrInGraveyard(CardId.FIENDSMITHS_DESIRAE) || Bot.HasInBanished(CardId.FIENDSMITHS_DESIRAE)) return false;
        if (!Enemy.MonsterZone.Any(c => c != null && c.IsMonster())) return false;
        AI.SelectCard(CardId.FIENDSMITHS_DESIRAE);
        return true;
    }

    private bool ActDesirae()
    {
        if (Card.Location != CardLocation.Grave) return false;
        var fallback = Bot.Graveyard.FirstOrDefault(c => !c.IsCode(CardId.FIENDSMITHS_DESIRAE)
            && c.HasAttribute(CardAttribute.Light) && c.HasRace(CardRace.Fiend));
        if (fallback == null) return false;
        var target = GetBestEnemyCard(onlyFaceup: true, canBeTarget: true);
        if (target == null) return false;

        // 尽量保留下一步融合需要的镇魂棺。
        bool keepRequiem = !_necroquipSummoned && Bot.HasInMonstersZone(CardId.LACRIMA_CT);
        int[] priority = [CardId.FIENDSMITHS_REQUIEM, CardId.MOON_OF_THE_CLOSED_HEAVEN, CardId.FABLED_LURRIE, CardId.LACRIMA_CT];
        int preferred = priority.FirstOrDefault(id => (!keepRequiem || id != CardId.FIENDSMITHS_REQUIEM) && Bot.HasInGraveyard(id));
        AI.SelectCard(preferred == 0 ? fallback.Id : preferred);
        AI.SelectNextCard(target);
        return true;
    }

    private bool ActivateRequiem()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (Bot.HasInHand(CardId.LACRIMA_CT) || Bot.HasInDeck(CardId.LACRIMA_CT))
            AI.SelectCard(CardId.LACRIMA_CT);
        else if (Bot.HasInHand(CardId.FIENDSMITH_ENGRAVER) || Bot.HasInDeck(CardId.FIENDSMITH_ENGRAVER))
            AI.SelectCard(CardId.FIENDSMITH_ENGRAVER);
        else
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool EquipRequiem()
    {
        if (Card.Location != CardLocation.Grave) return false;
        bool canFuse = Bot.HasInExtra(CardId.NECROQUIP);
        if (canFuse && Bot.HasInMonstersZone(CardId.LACRIMA_CT))
            AI.SelectCard(CardId.LACRIMA_CT);
        else if (Bot.HasInMonstersZone(CardId.FIENDSMITH_ENGRAVER))
            AI.SelectCard(CardId.FIENDSMITH_ENGRAVER);
        else if (canFuse && Bot.HasInMonstersZone(CardId.FABLED_LURRIE))
            AI.SelectCard(CardId.FABLED_LURRIE);
        else
            return false;
        return true;
    }

    private bool SummonNecroquip()
    {
        if (!Bot.HasInSpellZone(CardId.FIENDSMITHS_REQUIEM)) return false;

        int material;
        bool engraverOnField = Bot.HasInMonstersZone(CardId.FIENDSMITH_ENGRAVER);
        if (Bot.HasInMonstersZone(CardId.LACRIMA_CT))
        {
            material = CardId.LACRIMA_CT;
        }
        else if (engraverOnField && (!_engraverGraveUsed || DefaultCheckWhetherCardIdIsNegated(CardId.FIENDSMITH_ENGRAVER)))
        {
            material = CardId.FIENDSMITH_ENGRAVER;
        }
        else if (Bot.HasInMonstersZone(CardId.FABLED_LURRIE))
        {
            material = CardId.FABLED_LURRIE;
        }
        else if (engraverOnField)
        {
            material = CardId.FIENDSMITH_ENGRAVER;
        }
        else return false;

        _necroquipSummoned = true;
        AI.SelectCard(CardId.FIENDSMITHS_REQUIEM);
        AI.SelectNextCard(material);
        return true;
    }

    private bool ActivateLacrima()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.FIENDSMITH_ENGRAVER) && !Bot.HasInBanished(CardId.FIENDSMITH_ENGRAVER))
            AI.SelectCard(CardId.FIENDSMITH_ENGRAVER);
        else if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.FIENDSMITHS_PARADISE) && !Bot.HasInBanished(CardId.FIENDSMITHS_PARADISE))
            AI.SelectCard(CardId.FIENDSMITHS_PARADISE);
        else
            return false;
        return true;
    }

    private bool ActivateLacrimaInGrave() => Card.Location == CardLocation.Grave
        && !Bot.HasInBanished(CardId.FIENDSMITHS_PARADISE)
        && !Bot.HasInHandOrInGraveyard(CardId.FIENDSMITHS_PARADISE)
        && CanRespondToLastChain();

    private bool ActEngraverHand()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (!Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.FIENDSMITH_TRACT) && !Bot.HasInBanished(CardId.FIENDSMITH_TRACT))
        {
            AI.SelectCard(CardId.FIENDSMITH_TRACT);
            return true;
        }
        return false;
    }

    private bool ActEngraverField()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (!Bot.HasInSpellZone(CardId.FIENDSMITHS_REQUIEM)) return false;

        ClientCard target = GetBestEnemyMonster(onlyFaceup: false, canBeTarget: true);
        if (target != null)
        {
            AI.SelectCard(CardId.FIENDSMITHS_REQUIEM);
            AI.SelectNextCard(target);
            return true;
        }

        return false;
    }

    private bool ActEngraverGY()
    {
        if (Card.Location != CardLocation.Grave) return false;
        int target;
        bool requiemInGrave = Bot.HasInGraveyard(CardId.FIENDSMITHS_REQUIEM);
        if (requiemInGrave && !_requiemSummoned)
        {
            target = CardId.FIENDSMITHS_REQUIEM;
        }
        else if (Bot.HasInGraveyard(CardId.FABLED_LURRIE))
        {
            target = CardId.FABLED_LURRIE;
        }
        else if (Bot.HasInGraveyard(CardId.MOON_OF_THE_CLOSED_HEAVEN))
        {
            target = CardId.MOON_OF_THE_CLOSED_HEAVEN;
        }
        else if (requiemInGrave && !Bot.HasInGraveyard(CardId.LACRIMA_CT))
        {
            target = CardId.FIENDSMITHS_REQUIEM;
        }
        else if (Bot.HasInGraveyard(CardId.FIENDSMITHS_DESIRAE))
        {
            target = CardId.FIENDSMITHS_DESIRAE;
        }
        else return false;

        _engraverGraveUsed = true;
        AI.SelectCard(target);
        return true;
    }

    private bool SummonRequiem()
    {
        if (!Bot.HasInDeck(CardId.LACRIMA_CT) && !Bot.HasInHand(CardId.LACRIMA_CT)) return false;
        _requiemSummoned = true;
        return true;
    }

    private bool SummonMoon()
    {
        if (_moonSummoned || _requiemSummoned || !Bot.HasInExtra(CardId.FIENDSMITHS_REQUIEM)) return false;
        if (!SelectLinkPair()) return false;
        _moonSummoned = true;
        return true;
    }
}
