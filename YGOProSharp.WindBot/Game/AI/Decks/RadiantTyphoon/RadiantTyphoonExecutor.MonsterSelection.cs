namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private IList<ClientCard> SelectMeghalaSummon(IList<ClientCard> cards, int min, int max)
    {
        List<int> priority;
        if (Duel.Player == 0)
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonKrosea,
                CardId.RadiantTyphoonDachs,
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex);
        }
        else
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonKrosea,
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs);
        }
        return SelectByIds(cards, min, max, 1, priority.ToArray());
    }

    private IList<ClientCard> SelectDachsSearch(IList<ClientCard> cards, int min, int max)
    {
        if (NeedMstStarter() && cards.Any(c => c.IsCode(CardId.MysticalSpaceTyphoon)))
        {
            return SelectMstForHand(cards, min, max);
        }

        List<int> priority;
        if (HasRadiantQuickPlayInHand())
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonKrosea,
                CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.MysticalSpaceTyphoon);
        }
        else
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonKrosea,
                CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.MysticalSpaceTyphoon);
        }
        return SelectByIds(cards, min, max, 1, priority.ToArray());
    }

    private IList<ClientCard> SelectSwenSearch(IList<ClientCard> cards, int min, int max)
    {
        List<int> priority = BuildSearchPriorityWithoutFieldMeghala(
            CardId.RadiantTyphoonChant,
            CardId.RadiantTyphoonVision,
            CardId.RadiantTyphoonAscendance);
        return SelectByIds(cards, min, max, 1, priority.ToArray());
    }

    private IList<ClientCard> SelectKroseaSearch(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> result = new List<ClientCard>();
        if (NeedMstStarter())
        {
            ClientCard priorityMst = GetPreferredMst(cards, true);
            if (priorityMst != null)
            {
                result.Add(priorityMst);
            }
        }

        List<int> priority;
        if (ShouldPreferKroseaAscendanceSearch(cards))
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonAscendance,
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs,
                CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonVision,
                CardId.RadiantTyphoonChant,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.RadiantTyphoonMandate,
                CardId.RadiantTyphoonKrosea,
                CardId.MysticalSpaceTyphoon);
        }
        else
        {
            priority = BuildSearchPriorityWithoutFieldMeghala(
                CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs,
                CardId.RadiantTyphoonMeghala,
                CardId.RadiantTyphoonVision,
                CardId.RadiantTyphoonChant,
                CardId.RadiantTyphoonAscendance,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex,
                CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.RadiantTyphoonMandate,
                CardId.RadiantTyphoonKrosea,
                CardId.MysticalSpaceTyphoon);
        }

        if (result.Count < max)
        {
            IList<ClientCard> radiantSelection = SelectByIds(cards, 0, 1, 1, priority.ToArray());
            if (radiantSelection != null)
            {
                result.AddRange(radiantSelection.Where(c => IsRadiantCard(c) &&
                    !c.IsCode(CardId.RadiantTyphoonKrosea) && !result.Contains(c)));
            }
        }

        ClientCard mst = GetPreferredMst(cards, result.Count < min);
        if (mst != null && result.Count < max && !result.Contains(mst))
        {
            result.Add(mst);
        }
        return SelectCount(result, cards, min, max, Math.Min(max, Math.Max(min, result.Count)));
    }
}
