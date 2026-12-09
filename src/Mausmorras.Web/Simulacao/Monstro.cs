using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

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
            _ => (700, 22, 16)
        };
        return new Monstro { Especie = especie, Posicao = posicao, Vida = (int)(vida * ameaca), VidaMaxima = (int)(vida * ameaca), Forca = (int)(forca * ameaca), Faro = faro, Invasor = invasor };
    }

    public string Nome => Especie switch
    {
        Especie.Rato => "um rato gigante",
        Especie.Goblin => "um goblin",
        Especie.Orc => "um orc",
        Especie.Troll => "um troll",
        Especie.Lobo => "um lobo",
        Especie.Ogro => "um ogro",
        Especie.Gigante => "um GIGANTE",
        Especie.Wyvern => "uma WYVERN",
        _ => "o DRAGÃO"
    };

    public bool EhChefe => Especie is Especie.Dragao or Especie.Gigante or Especie.Wyvern;
    public bool EhSelvagem => Especie is Especie.Lobo or Especie.Ogro or Especie.Gigante or Especie.Wyvern;
}
