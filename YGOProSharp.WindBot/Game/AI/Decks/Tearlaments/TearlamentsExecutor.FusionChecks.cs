namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    [Flags]
    private enum FusionOptions
    {
        TearlamentsKitkallos = 0x1,
        TearlamentsRulkallos = 0x2,
        TearlamentsKaleidoHeart = 0x4,
        PredaplantDragostapelia = 0x8,
        ElShaddollWinda = 0x10
    }

    private bool CanSpecialSummon()
    {
        if ((Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true)
            || Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true)) && specialSummonedUnderWinda) return false;
        return true;
    }

    private void SetSpSummon()
    {
        if (Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true) ||
            Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true)) specialSummonedUnderWinda = true;
    }

    private bool HasFusionInDecks() => HasFusionTriggerInDeck()
        && Bot.ExtraDeck.Any(c => c != null && c.HasType(CardType.Fusion) && c.Id != CardId.ElderEntityNtss);

    private bool HasFusionTriggerInDeck()
    {
        return (Bot.HasInDeck(CardId.TearlamentsHavnis) && !activate_TearlamentsHavnis_2)
                || (Bot.HasInDeck(CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_2)
                || (Bot.HasInDeck(CardId.TearlamentsScheiren) && !activate_TearlamentsScheiren_2);
    }

    private bool CanPlanFusion(int setcode = -1, int race = -1, bool all = false, FusionOptions flag = (FusionOptions)0x1f)
    {
        var cards = GetZoneCards(CardLocation.MonsterZone, Bot).Where(c => c.IsFaceup()).ToList();
        cards.AddRange(GetZoneCards(CardLocation.Grave | CardLocation.Hand, Bot));
        bool extraTear = setcode == TearlamentsSetcode;
        bool extraAqua = race == (int)CardRace.Aqua;
        bool Available(FusionOptions option, int id) => (flag & option) != 0 && Bot.ExtraDeck.Any(c => c?.Id == id);

        if (Available(FusionOptions.TearlamentsKitkallos, CardId.TearlamentsKitkallos)
            && HasKitkallosMaterials(cards, extraTear, extraAqua)) return true;

        if (Available(FusionOptions.TearlamentsRulkallos, CardId.TearlamentsRulkallos)
            && HasPartner(cards, CardId.TearlamentsKitkallos, extraTear, c => c.HasSetcode(TearlamentsSetcode) && c.HasType(CardType.Monster)))
            return true;

        if (Available(FusionOptions.TearlamentsKaleidoHeart, CardId.TearlamentsKaleidoHeart)
            && HasPartner(cards.Where(CanSpendFusionMaterial), CardId.TearlamentsReinoheart, extraAqua, c => c.HasRace(CardRace.Aqua)))
            return true;

        if (Available(FusionOptions.PredaplantDragostapelia, CardId.PredaplantDragostapelia))
        {
            bool full = Bot.GetMonstersInMainZone().Count > 4;
            if (cards.Any(c => CanSpendFusionMaterial(c) && (!full || c.Location == CardLocation.MonsterZone)
                && c.HasType(CardType.Fusion))) return true;
        }

        return all && Available(FusionOptions.ElShaddollWinda, CardId.ElShaddollWinda) && cards.Any(c => c.HasSetcode(0x9d))
            && ((extraTear && extraAqua) || cards.Any(c => !c.HasSetcode(0x9d) && IsFusionTrigger(c.Id) && c.HasAttribute(CardAttribute.Dark)));
    }

    private static bool CanSpendFusionMaterial(ClientCard card) => card.Id != CardId.TearlamentsRulkallos
        || card.Location != CardLocation.MonsterZone || card.IsDisabled();

    private static bool HasPartner(IEnumerable<ClientCard> cards, int requiredId, bool hasPartner, Func<ClientCard, bool> matches)
    {
        bool hasRequired = false;
        foreach (var card in cards)
        {
            if (!hasRequired && card.Id == requiredId) hasRequired = true;
            else if (matches(card)) hasPartner = true;
        }
        return hasRequired && hasPartner;
    }

    private bool HasKitkallosMaterials(IEnumerable<ClientCard> cards, bool hasTear, bool hasAqua)
    {
        // 双重身份的同一张卡不能同时占用两个素材位。
        foreach (var card in cards.Where(CanSpendFusionMaterial))
        {
            bool tear = card.HasSetcode(TearlamentsSetcode) && card.HasType(CardType.Monster);
            bool aqua = card.HasRace(CardRace.Aqua);
            if ((hasTear && aqua) || (hasAqua && tear)) return true;
            hasTear |= tear;
            hasAqua |= aqua;
        }
        return false;
    }

    private bool AllActivated() => !HasFusionTriggerInDeck();

    private bool HasUnusedTrigger(CardLocation loc)
    {
        if (loc == CardLocation.Hand)
        {
            if (!activate_TearlamentsScheiren_2 && Bot.HasInHand(CardId.TearlamentsScheiren)) return true;
            if (!activate_TearlamentsHavnis_2 && Bot.HasInHand(CardId.TearlamentsHavnis)) return true;
            if (!activate_TearlamentsMerrli_2 && Bot.HasInHand(CardId.TearlamentsMerrli)) return true;
        }
        if (loc == CardLocation.Deck)
        {
            if (!activate_TearlamentsScheiren_2 && Bot.HasInDeck(CardId.TearlamentsScheiren)) return true;
            if (!activate_TearlamentsHavnis_2 && Bot.HasInDeck(CardId.TearlamentsHavnis)) return true;
            if (!activate_TearlamentsMerrli_2 && Bot.HasInDeck(CardId.TearlamentsMerrli)) return true;
        }
        return false;
    }
}
