namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false) =>
        DangerousGraveCards(onlyMonster);

    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0) =>
        EffectWillBeNegated(disablecheck, toFieldCheck, type);

    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null) =>
        ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);

    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(lastcard.Id)) return false;
        if (DefaultCheckWhetherCardIsNegated(lastcard)) return false;
        if (Duel.Turn == 1 && lastcard.IsCode(_CardId.MaxxC)) return false;

        return true;
    }

    public ClientCard GetProblematicEnemyMonster(int attack = 0, bool canBeTarget = false, bool ignoreCurrentDestroy = false, CardType selfType = 0) =>
        ChooseThreateningMonster(attack,
            c => (ignoreCurrentDestroy || !currentDestroyCardList.Contains(c)) && CanTargetByEffect(c, canBeTarget, selfType),
            CheckShouldNotIgnore);

    public bool CheckCanBeTargeted(ClientCard card, bool canBeTarget, CardType selfType) =>
        CanTargetByEffect(card, canBeTarget, selfType);

    public bool CheckShouldNotIgnore(ClientCard cards)
    {
        return !currentDestroyCardList.Contains(cards) && !currentNegateCardList.Contains(cards);
    }

    public List<ClientCard> GetProblematicEnemyCardList(bool canBeTarget = false, bool ignoreSpells = false, CardType selfType = 0)
    {
        bool Eligible(ClientCard c) => !currentDestroyCardList.Contains(c) && CanTargetByEffect(c, canBeTarget, selfType);
        return RankEnemyThreats(ignoreSpells, Eligible, Eligible, c => Eligible(c) && !notToDestroySpellTrap.Contains(c.Id));
    }

    public List<ClientCard> GetNormalEnemyTargetList(bool canBeTarget = true, bool ignoreCurrentDestroy = false, CardType selfType = 0) =>
        AppendNormalTargets(GetProblematicEnemyCardList(canBeTarget, selfType: selfType), enemyPlaceThisTurn,
            c => (!ignoreCurrentDestroy || !currentDestroyCardList.Contains(c)) && CanTargetByEffect(c, canBeTarget, selfType));

    public List<ClientCard> GetMonsterListForTargetNegate(bool canBeTarget = false, CardType selfType = 0) =>
        CheckWhetherNegated() ? [] : FindNegateTargets(currentNegateCardList, c => CanTargetByEffect(c, canBeTarget, selfType));

    public ClientCard GetBestEnemyMonster(bool onlyFaceup = false, bool canBeTarget = false) =>
        GetProblematicEnemyMonster(0, canBeTarget) ?? FallbackEnemyMonster(onlyFaceup, canBeTarget);

    public ClientCard GetBestEnemySpell(bool onlyFaceup = false, bool canBeTarget = false) =>
        ChooseEnemySpell(onlyFaceup, canBeTarget, includeEquip: false);

    public ClientCard GetBestEnemyCard(bool onlyFaceup = false, bool canBeTarget = false, bool checkGrave = false) =>
        GetBestEnemyMonster(onlyFaceup, canBeTarget)
            ?? GetBestEnemySpell(onlyFaceup, canBeTarget)
            ?? (checkGrave ? ChooseEnemyGraveCard() : null);
}
