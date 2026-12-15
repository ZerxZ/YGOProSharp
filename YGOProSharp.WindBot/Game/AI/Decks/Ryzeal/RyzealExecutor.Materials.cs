namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    private IList<ClientCard> SelectCrossMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        if (hint == HintMsg.DeattachFrom)
        {
            List<Func<ClientCard, bool>> funcList = new List<Func<ClientCard, bool>>
            {
                (c) => c.IsDisabled() && c.IsCode(CardId.RyzealDuodrive),
                (c) => c.IsCode(CardId.RyzealDuodrive),
                (c) => c.IsDisabled() && c.IsCode(CardId.RyzealDeadnader),
                (c) => c.IsCode(CardId.RyzealDeadnader)
            };
            foreach (Func<ClientCard, bool> func in funcList)
            {
                ClientCard target = cards.FirstOrDefault(c => c != null && func(c));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }

        if (hint == HintMsg.RemoveXyz)
        {
            List<ClientCard> targets = cards.OrderBy(c => c.Attack).ToList();
            botSolvingCross = false;
            return Util.CheckSelectCount(targets, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectXyzMaterial(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        // material that have effect
        ClientCard effectTarget = cards.FirstOrDefault(c => c.IsCode(CardId.TwinsOfTheEclipse, CardId.MereologicAggregator));
        if (effectTarget != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { effectTarget }, cards, min, max);
        }
        // cards in hand
        foreach (ClientCard card in cards)
        {
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 0)
            {
                return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
            }
        }
        // dump card
        foreach (ClientCard card in cards)
        {
            if (cards.Count(c => c.IsCode(card.Id)) > 1) {
                return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
            }
        }
        return null;
    }

    private IList<ClientCard> SelectDuodriveDetach(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> resultList = new List<ClientCard>();

        List<int> detachOwnerIdList = new List<int> { CardId.StarliegePhotonBlastDragon, CardId.RyzealDuodrive, CardId.TwinsOfTheEclipse,
            CardId.FullArmoredUtopicRayLancer, _CardId.EvilswarmExcitonKnight, CardId.Number60DugaresTheTimeless, CardId.RyzealDeadnader };
        foreach (int ownerId in  detachOwnerIdList)
        {
            // detach from DuoDrive first
            List<ClientCard> detachMaterialList = cards.Where(c => c.OwnTargets.Any(oc => oc.IsCode(ownerId))).ToList();
            if (detachMaterialList.Count() > 0)
            {
                // deadnader
                ClientCard deadnader = detachMaterialList.FirstOrDefault(c => c.IsCode(CardId.RyzealDeadnader));
                if (deadnader != null)
                {
                    resultList.Add(deadnader);
                }
                List<Func<ClientCard, bool>> filterList = new List<Func<ClientCard, bool>>
                {
                    (c) => !resultList.Contains(c)
                        && !c.IsCode(CardId.MereologicAggregator, CardId.TwinsOfTheEclipse)
                        && Bot.HasInSpellZone(CardId.RyzealCross) && c.HasSetcode(SetcodeRyzeal)
                        && (c.Data == null || ((c.Data.Attribute & attrbuteLightDark) != 0)),
                    (c) => !resultList.Contains(c)
                        && !c.IsCode(CardId.MereologicAggregator, CardId.TwinsOfTheEclipse)
                        && Bot.HasInSpellZone(CardId.RyzealCross) && c.HasSetcode(SetcodeRyzeal),
                    (c) => !resultList.Contains(c)
                        && !c.IsCode(CardId.MereologicAggregator, CardId.TwinsOfTheEclipse)
                        && (c.Data == null || ((c.Data.Attribute & attrbuteLightDark) != 0)),
                    (c) => !resultList.Contains(c)
                        && !c.IsCode(CardId.MereologicAggregator, CardId.TwinsOfTheEclipse),
                    (c) => !resultList.Contains(c)
                };
                foreach (Func<ClientCard, bool> filter in filterList)
                {
                    foreach (ClientCard material in detachMaterialList)
                    {
                        if (filter(material))
                        {
                            resultList.Add(material);
                        }
                    }
                }
            }
        }
        return Util.CheckSelectCount(resultList, cards, min, max);
    }

    private IList<ClientCard> SelectPlugInRecipient(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard abyssDweller = cards.FirstOrDefault(c => c != null && !c.IsDisabled() && c.IsCode(CardId.AbyssDweller) && c.Overlays.Count() < 2);
        if (abyssDweller != null && AbyssDwellerSummonCheck())
        {
            return Util.CheckSelectCount(new List<ClientCard> { abyssDweller }, cards, min, max);
        }

        ClientCard duoDriver = cards.FirstOrDefault(c => c != null && !c.IsDisabled() && c.IsCode(CardId.RyzealDuodrive) && c.Overlays.Count() == 1);
        if (duoDriver != null && Bot.HasInMonstersZone(CardId.StarliegePhotonBlastDragon, true, false, true))
        {
            return Util.CheckSelectCount(new List<ClientCard> { duoDriver }, cards, min, max);
        }

        ClientCard deadnader = cards.FirstOrDefault(c => c != null && !c.IsDisabled() && c.IsCode(CardId.RyzealDeadnader));
        if (deadnader != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { deadnader }, cards, min, max);
        }

        if (Bot.HasInSpellZone(CardId.RyzealCross, true, true))
        {
            ClientCard ryzealXyz = cards.FirstOrDefault(c => c != null && c.HasSetcode(SetcodeRyzeal));
            if (ryzealXyz != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { ryzealXyz }, cards, min, max);
            }
        }

        ClientCard tornadoDragon = cards.FirstOrDefault(c => c != null && !c.IsDisabled() && c.IsCode(CardId.TornadoDragon) && c.Overlays.Count() == 1);
        if (tornadoDragon != null && TornadoDragonSummonCheck())
        {
            return Util.CheckSelectCount(new List<ClientCard> { tornadoDragon }, cards, min, max);
        }

        ClientCard no41 = cards.FirstOrDefault(c => c != null && c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir));
        if (no41 != null && Number41BagooskatheTerriblyTiredTapirSummonCheck())
        {
            return Util.CheckSelectCount(new List<ClientCard> { no41 }, cards, min, max);
        }

        duoDriver = cards.FirstOrDefault(c => c != null && !c.IsDisabled() && c.IsCode(CardId.RyzealDuodrive));
        if (duoDriver != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { duoDriver }, cards, min, max);
        }
        return null;
    }
}
