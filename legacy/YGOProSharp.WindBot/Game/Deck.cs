using System;
using System.Collections.Generic;
using System.IO;
using YGOProSharp.Core.Cards;

namespace WindBot.Game
{
    public class Deck
    {
        public IList<NamedCard> Cards { get; private set; }
        public IList<NamedCard> ExtraCards { get; private set; }
        public IList<NamedCard> SideCards { get; private set; }
        private readonly INamedCardRepository _cardRepository;

        public Deck()
            : this(CardDatabase.Repository)
        {
        }

        public Deck(INamedCardRepository cardRepository)
        {
            _cardRepository = cardRepository ?? EmptyNamedCardRepository.Instance;
            Cards = new List<NamedCard>();
            ExtraCards = new List<NamedCard>();
            SideCards = new List<NamedCard>();
        }

        private void AddNewCard(int cardId, bool sideDeck)
        {
            if (!_cardRepository.TryGetCard(cardId, out NamedCard newCard))
                return;

            if (!sideDeck)
                AddCard(newCard);
            else
                SideCards.Add(newCard);
        }

        private void AddCard(NamedCard card)
        {
            if (card.IsExtraCard())
                ExtraCards.Add(card);
            else
                Cards.Add(card);
        }

        internal static Deck FromData(YGOProSharp.Core.YdkDeckData data, INamedCardRepository repository)
        {
            if (data.Main.Count is < 1 or > 60 || data.Extra.Count > 15 || data.Side.Count > 15)
                throw new ArgumentException("内存卡组张数超出范围。", nameof(data));

            Deck deck = new(repository);
            Copy(data.Main, deck.Cards);
            Copy(data.Extra, deck.ExtraCards);
            Copy(data.Side, deck.SideCards);
            return deck;

            void Copy(IReadOnlyList<int> ids, IList<NamedCard> target)
            {
                foreach (int id in ids)
                {
                    if (!repository.TryGetCard(id, out var card))
                        throw new ArgumentException($"卡库中找不到卡片 {id}。", nameof(data));
                    target.Add(card);
                }
            }
        }

        public static Deck Load(string name)
        {
            return Load(name, CardDatabase.Repository);
        }

        public static Deck Load(string name, INamedCardRepository cardRepository)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            try
            {
                using StreamReader reader = new StreamReader(WindBotRuntime.ReadFile("Decks", name, "ydk"));
                Deck deck = new Deck(cardRepository);
                bool side = false;

                while (!reader.EndOfStream)
                {
                    string line = reader.ReadLine();
                    if (line == null)
                        continue;

                    line = line.Trim();
                    if (line.StartsWith("#"))
                        continue;
                    if (line.Equals("!side"))
                    {
                        side = true;
                        continue;
                    }

                    if (!int.TryParse(line, out int id))
                        continue;

                    deck.AddNewCard(id, side);
                }

                if (deck.Cards.Count > 60)
                    return null;
                if (deck.ExtraCards.Count > 15)
                    return null;
                if (deck.SideCards.Count > 15)
                    return null;

                return deck;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
