using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

public sealed class Monstro
{
    public required Especie Especie { get; init; }
    public Posicao Posicao { get; set; }
    public int Vida { get; set; }
    /// <summary>Pra barra de vida; zero em monstros de saves antigos.</summary>
    public int VidaMaxima { get; init; }
    public int Forca { get; init; }
    /// <summary>A que distância (em passos) ele sente uma presa.</summary>
    public int Faro { get; init; }
    public bool Invasor { get; init; }
    // magos e zumbis (opcionais: save antigo não tem). Id só existe no mago; o zumbi guarda o Id do seu mago e o que era em vida
    public int Id { get; set; }
    public int MagoId { get; init; }
    public Especie Original { get; init; }
    public int Levantados { get; set; }
    // matilha: só existe na memória (ao carregar o save os bandos são refeitos)
    [System.Text.Json.Serialization.JsonIgnore] public Bando? Bando { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int Alerta { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int Foge { get; set; }
    // corpo: só os monstros da mata (andar 0) crescem; a âncora (Posicao) é o canto superior esquerdo. Não vai pro save: sai da espécie ao carregar
    [System.Text.Json.Serialization.JsonIgnore] public int Lado { get; set; } = 1;
    [System.Text.Json.Serialization.JsonIgnore] public int Preso { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public bool EhAlfa => Bando is { } b && b.Alfa == this;

    /// <param name="ameaca">Multiplica vida e força: os monstros crescem junto com a vila.</param>
    public static Monstro Criar(Especie especie, Posicao posicao, double ameaca, bool invasor = false)
    {
        var (vida, forca, faro) = especie switch
        {
            Especie.Rato => (9, 3, 7),
            Especie.Goblin => (18, 5, 9),
            Especie.Orc => (36, 8, 10),
            Especie.Troll => (75, 12, 8),
            Especie.Lobo => (30, 7, 12),
            Especie.Ogro => (130, 16, 10),
            Especie.Gigante => (380, 26, 12),
            Especie.Wyvern => (520, 21, 20),
            Especie.Morcego => (14, 4, 10),
            Especie.LoboGelado => (42, 9, 12),
            Especie.Yeti => (115, 15, 9),
            Especie.Colosso => (900, 24, 14),
            Especie.Mago => (55, 6, 12),
            Especie.Diabrete => (16, 5, 11),
            Especie.Salamandra => (50, 10, 10),
            Especie.Golem => (140, 17, 8),
            Especie.Tita => (1000, 27, 14),
            Especie.Escorpiao => (40, 9, 7),
            Especie.AranhaGigante => (65, 11, 9),
            Especie.Esporo => (34, 7, 6),
            Especie.UrsoPolar => (170, 18, 9),
            Especie.Devorador => (260, 22, 10),
            Especie.Unicornio => (80, 0, 0),
            Especie.Gosma => (14, 4, 8),
            Especie.ReiGoblin => (260, 13, 14),
            _ => (700, 22, 16)
        };
        return new Monstro { Especie = especie, Posicao = posicao, Vida = (int)(vida * ameaca), VidaMaxima = (int)(vida * ameaca), Forca = (int)(forca * ameaca), Faro = faro, Invasor = invasor };
    }

    /// <summary>Metade da vida e do dano que o monstro tinha em vida; fica sempre ligado ao mago que o levantou.</summary>
    public static Monstro Reanimar(Especie original, Posicao posicao, int vida, int forca, int faro, bool invasor, int magoId) =>
        new() { Especie = Especie.Zumbi, Original = original, MagoId = magoId, Posicao = posicao, Vida = Math.Max(1, vida / 2), VidaMaxima = Math.Max(1, vida / 2), Forca = Math.Max(1, forca / 2), Faro = Math.Max(4, faro / 2), Invasor = invasor };

    public string Nome => Especie == Especie.Zumbi ? $"um zumbi ({NomeDa(Original)} em vida)" : NomeDa(Especie);

    public static string NomeDa(Especie especie) => especie switch
    {
        Especie.Rato => "um rato gigante",
        Especie.Goblin => "um goblin",
        Especie.Orc => "um orc",
        Especie.Troll => "um troll",
        Especie.Lobo => "um lobo",
        Especie.Ogro => "um ogro",
        Especie.Gigante => "um GIGANTE",
        Especie.Wyvern => "uma WYVERN",
        Especie.Morcego => "um morcego de gelo",
        Especie.LoboGelado => "um lobo gelado",
        Especie.Yeti => "um yeti",
        Especie.Colosso => "o COLOSSO DE GELO",
        Especie.Diabrete => "um diabrete",
        Especie.Salamandra => "uma salamandra",
        Especie.Golem => "um golem de magma",
        Especie.Tita => "o TITÃ DE MAGMA",
        Especie.Mago => "um mago sombrio",
        Especie.Escorpiao => "um escorpião do deserto",
        Especie.AranhaGigante => "uma aranha gigante",
        Especie.Esporo => "um esporo-monstro",
        Especie.UrsoPolar => "um urso polar",
        Especie.Devorador => "um devorador",
        Especie.Unicornio => "um unicórnio",
        Especie.Gosma => "uma gosma",
        Especie.ReiGoblin => "o REI GOBLIN",
        _ => "o DRAGÃO"
    };

    /// <summary>Quantas células de lado o corpo tem fora das masmorras.</summary>
    public static int LadoDaEspecie(Especie e) => e switch
    {
        Especie.Ogro or Especie.Troll => 2,
        Especie.Gigante or Especie.Wyvern => 3,
        Especie.ReiGoblin => 2,
        Especie.Dragao => 4,
        _ => 1
    };

    public bool Ocupa(Posicao p) => p.X >= Posicao.X && p.X < Posicao.X + Lado && p.Y >= Posicao.Y && p.Y < Posicao.Y + Lado;

    /// <summary>Distância (em passos) de <paramref name="p"/> até a célula do corpo mais próxima; zero se está dentro.</summary>
    public int DistanciaAte(Posicao p) =>
        Math.Max(0, Math.Max(Posicao.X - p.X, p.X - (Posicao.X + Lado - 1))) + Math.Max(0, Math.Max(Posicao.Y - p.Y, p.Y - (Posicao.Y + Lado - 1)));

    [System.Text.Json.Serialization.JsonIgnore] public bool EhZumbi => Especie == Especie.Zumbi;
    public bool EhChefe => Especie is Especie.Dragao or Especie.Gigante or Especie.Wyvern or Especie.Colosso or Especie.Tita;
    public bool EhSelvagem => Especie is Especie.Lobo or Especie.Ogro or Especie.Gigante or Especie.Wyvern;
}
