namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private IList<ClientCard> SelectLadyTrap(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
            SortedDictionary<int, Func<bool>> trapCheckDict = new SortedDictionary<int, Func<bool>>{
                {_CardId.DimensionalBarrier, DimensionalBarrierActivate},
                {CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonSetCheck},
                {_CardId.InfiniteImpermanence, InfiniteImpermanenceSetCheck}
            };
            foreach (KeyValuePair<int, Func<bool>> pair in trapCheckDict)
            {
                ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
                if (target != null && pair.Value())
                {
                    SelectSTPlace(null, true);
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }

            ClientCard rollback = cards.FirstOrDefault(card => card.IsCode(CardId.TransactionRollback));
            if (rollback != null)
            {
                bool haveUnchainSoul = false;
                if (!activatedCardIdList.Contains(CardId.UnchainedSoulOfSharvara))
                {
                    haveUnchainSoul |= Bot.HasInHand(CardId.UnchainedSoulOfSharvara);
                    haveUnchainSoul |= Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2
                        && Bot.HasInExtra(CardId.UnchainedSoulLordOfYama) && !activatedCardIdList.Contains(CardId.UnchainedSoulLordOfYama)
                        && (Bot.HasInDeck(CardId.UnchainedSoulOfSharvara) || Bot.HasInGraveyard(CardId.UnchainedSoulOfSharvara))
                        && Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasRace(CardRace.Fiend) && card.Level <= 4).Count() >= 2;
                }
                bool haveAriane = false;
                if (!activatedCardIdList.Contains(CardId.ArianeTheLabrynthServant) && Duel.Player == 0 && Duel.Phase <= DuelPhase.Main2)
                {
                    haveAriane |= Bot.HasInMonstersZone(CardId.ArianeTheLabrynthServant);
                    haveAriane |= Bot.HasInHand(CardId.ArianeTheLabrynthServant) && !summoned;
                    haveAriane |= Bot.GetSpells().Any(card => card.IsFacedown() &&
                        (
                            (card.IsCode(CardId.WelcomeLabrynth) && !activatedCardIdList.Contains(CardId.WelcomeLabrynth) && (cooclockAffected || !setTrapThisTurn.Contains(card)))
                            ||
                            (card.IsCode(CardId.BigWelcomeLabrynth) && !activatedCardIdList.Contains(CardId.BigWelcomeLabrynth) && (cooclockAffected || !setTrapThisTurn.Contains(card)))
                        )
                    );
                }

                if (haveUnchainSoul || haveAriane)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { rollback }, cards, min, max);
                }
            }

            // welcome check
            SortedDictionary<int, ClientCard> welcomeCheck = new SortedDictionary<int, ClientCard> {
            {CardId.BigWelcomeLabrynth, cards.FirstOrDefault(card => card.IsCode(CardId.BigWelcomeLabrynth))},
            {CardId.WelcomeLabrynth, cards.FirstOrDefault(card => card.IsCode(CardId.WelcomeLabrynth))}
        };
            List<int> welcomeCheckIdList = new List<int> { CardId.BigWelcomeLabrynth, CardId.WelcomeLabrynth };
            foreach (KeyValuePair<int, ClientCard> checkPair in welcomeCheck)
            {
                if (checkPair.Value != null && !Bot.HasInHand(checkPair.Key) && !Bot.HasInGraveyard(checkPair.Key)
                    && !Bot.GetSpells().Any(card => card.IsCode(checkPair.Key) && card.IsFacedown()))
                {
                    SelectSTPlace(null, true);
                    return Util.CheckSelectCount(new List<ClientCard> { checkPair.Value }, cards, min, max);
                }
            }
            if (welcomeCheck[CardId.BigWelcomeLabrynth] != null &&
                !Bot.HasInHand(CardId.BigWelcomeLabrynth) && !Bot.GetSpells().Any(card => card.IsCode(CardId.BigWelcomeLabrynth) && card.IsFacedown()))
            {
                SelectSTPlace(null, true);
                return Util.CheckSelectCount(new List<ClientCard> { welcomeCheck[CardId.BigWelcomeLabrynth] }, cards, min, max);
            }

            // normal set
            List<int> checkIdList = new List<int>{_CardId.InfiniteImpermanence, _CardId.DimensionalBarrier, CardId.DestructiveDarumaKarmaCannon,
                CardId.BigWelcomeLabrynth, CardId.TransactionRollback, CardId.WelcomeLabrynth};
            foreach (int checkId in checkIdList)
            {
                ClientCard checkCard = cards.FirstOrDefault(card => card.IsCode(checkId));
                if (checkCard != null)
                {
                    SelectSTPlace(null, true);
                    return Util.CheckSelectCount(new List<ClientCard> { checkCard }, cards, min, max);
                }
            }
        return null;
    }
}
