namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    public class CardCount
    {
        public int Summon = 0;
        public List<int> Activate = new List<int>();
        public List<int> SPSummon = new List<int>();
        public List<int> Position = new List<int>();
        public bool BeastOnly = false;
        public void Clear()
        {
            Position.Clear();
            SPSummon.Clear();
            Activate.Clear();
            BeastOnly = false;
            Summon = 0;
        }
        public void SetBeastOnly()
        {
            BeastOnly = true;
        }
        public bool ChkBeastOnly()
        {
            return BeastOnly;
        }
        public void AddSummon()
        {
            Summon = 1;
        }
        public void AddSpSummon(int id)
        {
            SPSummon.Add(id);
        }
        public void AddActivate(int id)
        {
            Activate.Add(id);
        }
        public bool CheckActivate(int id)
        {
            return !Activate.Contains(id);
        }
        public bool CheckSpSummon(int id)
        {
            return !SPSummon.Contains(id);
        }
        public bool CheckPosition(int id)
        {
            return !Position.Contains(id);
        }
        public void AddPosition(int id)
        {
            Position.Add(id);
        }
        public bool CheckSummon()
        {
            return Summon == 0;
        }
    }

    private CardCount Count = new CardCount();
    private bool Activate_Neko_Quick = false;
}
