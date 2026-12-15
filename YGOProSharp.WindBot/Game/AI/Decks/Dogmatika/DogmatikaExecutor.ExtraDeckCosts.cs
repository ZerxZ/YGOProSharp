namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public ClientCard GetExtraToDiscard(int baseAtk = 0, ClientCard avoidDestroyEnemyCard = null)
    {
        ClientCard Extra(int id) => Bot.ExtraDeck.FirstOrDefault(c => c.IsCode(id));
        if (baseAtk <= 2500 && Extra(CardId.ElderEntityNtss) is { } elder && CheckCalledbytheGrave(elder.Id) == 0)
        {
            var destroy = GetNormalEnemyTargetList(true, false);
            if (destroy.Count > 1 || (destroy.Count == 1 && destroy[0] != avoidDestroyEnemyCard)) return elder;
        }
        if (baseAtk <= 1500 && Extra(CardId.GaruraWingsOfResonantLife) is { } garura && CheckCalledbytheGrave(garura.Id) == 0
            && !activatedCardIdList.Contains(garura.Id) && DefaultCheckWhetherBotCanDraw()) return garura;
        if (baseAtk <= 2500 && Extra(CardId.TitanikladTheAshDragon) is { } dragon && CheckCalledbytheGrave(dragon.Id) == 0
            && !discardExtraThisTurn.Contains(dragon.Id) && DefaultCheckWhetherBotCanSearch())
        {
            if (!activatedCardIdList.Contains(CardId.DogmatikaEcclesia) && Bot.HasInDeck(CardId.DogmatikaEcclesia))
                return dragon;
            if (Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasSetcode(SetcodeDogmatika))
                && !Bot.HasInHand(CardId.DogmatikaFleurdelis) && Bot.HasInDeck(CardId.DogmatikaFleurdelis)) return dragon;
        }
        if (baseAtk <= 2500 && Extra(CardId.GranguignolTheDuskDragon) is { } dusk
            && (Bot.HasInExtra(CardId.DespianLuluwalilith)
                || Bot.HasInDeck(CardId.DogmatikaEcclesia, CardId.DogmatikaFleurdelis, CardId.DogmatikaMaximus))) return dusk;
        if (baseAtk <= 600 && Extra(CardId.HeraldOfTheArcLight) is { } herald && DefaultCheckWhetherBotCanSearch()
            && GetNeedSearchRitualCardIdList().Count > 0) return herald;
        if (baseAtk <= 2800 && Extra(CardId.PSYFramelordOmega) is { } omega) return omega;

        var choices = Bot.ExtraDeck.Where(c => c != null && c.Attack >= baseAtk).ToList();
        choices.Sort(CardContainer.CompareCardAttack);
        return choices.FirstOrDefault();
    }
}
