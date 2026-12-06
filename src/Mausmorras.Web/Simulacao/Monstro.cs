using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

public sealed class Monstro
{
    public required Especie Especie { get; init; }
    public Posicao Posicao { get; set; }
    public int Vida { get; set; }
    public int Forca { get; init; }
    /// <summary>A que distância (em passos) ele sente uma presa.</summary>
    public int Faro { get; init; }
    public bool Invasor { get; init; }

    public static Monstro Criar(Especie especie, Posicao posicao, bool invasor = false)
    {
        var (vida, forca, faro) = especie switch
        {
            Especie.Rato => (9, 3, 7),
            Especie.Goblin => (18, 5, 9),
            Especie.Orc => (36, 8, 10),
            Especie.Troll => (75, 12, 8),
            _ => (700, 22, 16)
        };
        return new Monstro { Especie = especie, Posicao = posicao, Vida = vida, Forca = forca, Faro = faro, Invasor = invasor };
    }

    public string Nome => Especie switch
    {
        Especie.Rato => "um rato gigante",
        Especie.Goblin => "um goblin",
        Especie.Orc => "um orc",
        Especie.Troll => "um troll",
        _ => "o DRAGÃO"
    };
}
