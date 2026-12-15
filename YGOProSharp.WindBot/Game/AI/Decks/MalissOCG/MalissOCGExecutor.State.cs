namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    public CardCount Count = new CardCount();

    public class CardCount
    {
        public int Dimension_Shifter = 0;
        public int Summon = 0;
        public int Phase = 0;
        public List<int> Activate = new List<int>();
        public List<int> ActivateRemoved = new List<int>();
        public List<int> Position = new List<int>();
        public List<int> Set = new List<int>();
        public List<int> Oppo = new List<int>();
        public void Clear()
        {
            Activate.Clear();
            ActivateRemoved.Clear();
            Position.Clear();
            Set.Clear();
            Oppo.Clear();
            if (Dimension_Shifter > 0)
                Dimension_Shifter--;
            if (Summon > 0)
                Summon--;
        }
        public void AddActivateOppo(int id)
        {
            Oppo.Add(id);
        }
        public bool CheckActivateOppo(int id)
        {
            return !Oppo.Contains(id);
        }
        public void AddSummon()
        {
            Summon = 1;
        }
        public void AddCard(int id)
        {
            if (id == CardId.Dimension_Shifter)
                Dimension_Shifter = 2;
            else
                Activate.Add(id);
        }
        public void AddSet(int id)
        {
            Set.Add(id);
        }
        public bool CheckSet(int id)
        {
            return !Set.Contains(id);
        }
        public void AddCardRemoved(int id)
        {
            ActivateRemoved.Add(id);
        }
        public void AddPosition(int id)
        {
            Position.Add(id);
        }
        public void AddPhase()
        {
            Phase++;
        }
        public bool CheckCard(int id)
        {
            if (id == CardId.Dimension_Shifter)
                return Dimension_Shifter == 0;
            else
                return !Activate.Contains(id);
        }
        public bool CheckCardRemoved(int id)
        {
            return !ActivateRemoved.Contains(id);
        }
        public bool CheckPosition(int id)
        {
            return !Position.Contains(id);
        }
        public int CheckPhase()
        {
            return Phase;
        }
        public bool CheckSummon()
        {
            return Summon == 0;
        }
    }

    public override void OnNewTurn()
    {
        Count.AddPhase();
        Count.Clear();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card.Id == CardId.Dimension_Shifter || card.Id == CardId.Artifact_Lancea)
            Count.AddCard(card.Id);
        else if (player == 0)
            if (card.Location == CardLocation.Removed)
                Count.AddCardRemoved(card.Id);
            else
                Count.AddCard(card.Id);
        if (player == 1)
            Count.AddActivateOppo(card.Id);
        base.OnChaining(player, card);
    }

    public override void OnChainEnd()
    {
        if (DefaultCheckWhetherCardIdIsNegated(CardId.Dimension_Shifter) && !Count.CheckCard(CardId.Dimension_Shifter))
            Count.Dimension_Shifter = 0;
        Count.Oppo.Clear();
        base.OnChainEnd();
    }
}
