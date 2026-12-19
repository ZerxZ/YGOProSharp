namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    public class CardId
    {
        public const int Atori = 54842941;
        public const int Deftero = 92171126;
        public const int Ekto = 29570824;
        public const int Proto = 56187077;
        public const int Trito = 44716748;
        public const int Enato = 55965529;
        public const int Aiza = 82359538;
        public const int Asta = 28454232;
        public const int Archa = 81237046;
        public const int Atil = 71801447;
        public const int Release = 54020393;
        public const int Reverth = 80015408;
        public const int Enneapolis = 17621695;
        public const int Reset = 19504025;
        public const int MaxxC = 23434538;
    }

    private const int EnneacraftSetcode = 0x1d4;
    private const int PendulumActivateDescription = 1160;

    private static readonly int[] Level1Ids =
    {
        CardId.Deftero,
        CardId.Ekto,
        CardId.Proto,
        CardId.Trito,
        CardId.Enato
    };

    private static readonly int[] Level9Ids =
    {
        CardId.Atori,
        CardId.Aiza,
        CardId.Asta,
        CardId.Archa,
        CardId.Atil
    };

    private static readonly int[] MonsterIds =
    {
        CardId.Atori,
        CardId.Deftero,
        CardId.Ekto,
        CardId.Proto,
        CardId.Trito,
        CardId.Enato,
        CardId.Aiza,
        CardId.Asta,
        CardId.Archa,
        CardId.Atil
    };

    private static readonly int[] CoreFourIds =
    {
        CardId.Atori,
        CardId.Deftero,
        CardId.Asta,
        CardId.Proto
    };

    private static readonly int[] RouteLevel1Priority =
    {
        CardId.Trito,
        CardId.Enato,
        CardId.Ekto,
        CardId.Deftero,
        CardId.Proto
    };

    private static readonly int[] BonusPriority =
    {
        CardId.Aiza,
        CardId.Archa,
        CardId.Atil,
        CardId.Trito,
        CardId.Enato,
        CardId.Ekto,
        CardId.Deftero,
        CardId.Proto,
        CardId.Atori,
        CardId.Asta
    };
}
