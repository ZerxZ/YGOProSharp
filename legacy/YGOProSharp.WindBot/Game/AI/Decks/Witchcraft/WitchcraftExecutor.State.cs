namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    int Witchcraft_setcode = 0x128;
    int TimeLord_setcode = 0x4a;
    int[] important_witchcraft = { CardId.Haine, CardId.MadameVerre };
    private readonly Dictionary<int, int> witchcraft_level = new Dictionary<int, int> {
        {CardId.GolemAruru, 8}, {CardId.MadameVerre, 7}, {CardId.Haine, 7}, {CardId.Schmietta, 4},
        {CardId.Pittore, 3}, {CardId.Potterie, 2}, {CardId.Genni, 1}
    };
    private readonly List<int> FirstCheckSS = new List<int>();
    private readonly List<int> UseSSEffect = new List<int>();
    private readonly List<int> ActivatedCards = new List<int>();
    private readonly List<int> currentNegatingIdList = new List<int>();
    bool MadameVerreGainedATK = false;
    bool summoned = false;
    bool MagiciansLeftHand_used = false;
    bool MagicianRightHand_used = false;
}
