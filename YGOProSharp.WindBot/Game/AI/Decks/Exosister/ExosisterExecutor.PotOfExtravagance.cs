namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public List<ClientCard> GetPotofExtravaganceBanish()
    {
        List<ClientCard> costs = [];
        void TakeCopy(int id, int reserve = 0)
        {
            var available = Bot.ExtraDeck.Where(c => c.IsCode(id) && !costs.Contains(c)).ToList();
            if (available.Count > reserve) costs.Add(available[0]);
        }

        TakeCopy(CardId.DivineArsenalAAZEUS_SkyThunder);
        TakeCopy(CardId.StellarknightConstellarDiamond);
        TakeCopy(CardId.TellarknightConstellarCaduceus);
        TakeCopy(_CardId.EvilswarmExcitonKnight);
        TakeCopy(CardId.ExosisterAsophiel, reserve: 1);
        TakeCopy(CardId.ExosisterGibrine);
        TakeCopy(CardId.ExosisterMikailis, reserve: 2);
        TakeCopy(CardId.ExosisterAsophiel);
        TakeCopy(CardId.DonnerDaggerFurHire);
        TakeCopy(CardId.ExosisterKaspitell, reserve: 1);
        TakeCopy(CardId.ExosistersMagnifica, reserve: 1);
        TakeCopy(CardId.ExosisterMikailis, reserve: 1);
        TakeCopy(CardId.ExosistersMagnifica);
        TakeCopy(CardId.ExosisterKaspitell);
        TakeCopy(CardId.ExosisterMikailis);
        return costs;
    }

    public bool PotofExtravaganceActivate()
    {
        if (CheckWhetherNegated())
        {
            return false;
        }
        List<ClientCard> banishList = GetPotofExtravaganceBanish();

        List<int> addToHandOrderList = new List<int>();

        bool marthaActivatable = CheckMarthaActivatable();
        if (marthaActivatable)
        {
            if (!Bot.HasInHand(CardId.ExosisterMartha))
            {
                addToHandOrderList.Add(CardId.ExosisterMartha);
            }
            if (Bot.HasInHand(CardId.ExosisterMartha) && !Bot.HasInHandOrInSpellZone(_CardId.CalledByTheGrave))
            {
                addToHandOrderList.Add(_CardId.CalledByTheGrave);
            }
        }
        int exosisterCount = Bot.Hand.Count(card => card?.Data != null && card.HasSetcode(SetcodeExosister));
        if (!stellaEffect1Activated && CheckCalledbytheGrave(CardId.ExosisterStella) == 0)
        {
            if (!Bot.HasInHand(CardId.ExosisterStella) && exosisterCount > 0)
            {
                addToHandOrderList.Add(CardId.ExosisterStella);
            }
            if (Bot.HasInHand(CardId.ExosisterStella) && exosisterCount == 0)
            {
                addToHandOrderList.AddRange(new List<int>{
                    CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterStella, CardId.ExosisterMartha, CardId.ExosisterElis});
            }
        }
        if (exosisterCount > 0 && !Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia))
        {
            addToHandOrderList.Add(CardId.ExosisterReturnia);
        }
        List<int> remainOrderList = new List<int>{
            CardId.Aratama, CardId.Sakitama, _CardId.MaxxC, _CardId.AshBlossom, _CardId.InfiniteImpermanence,
            _CardId.CalledByTheGrave, CardId.ExosisterVadis, CardId.ExosisterReturnia, CardId.ExosisterPax
        };
        addToHandOrderList.AddRange(remainOrderList);

        AI.SelectCard(banishList);
        AI.SelectNextCard(addToHandOrderList);
        if (!(Card.Location == CardLocation.SpellZone))
        {
            SelectSTPlace(null, true);
        }

        potActivate = true;
        return true;
    }
}
