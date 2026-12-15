namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Alguém que já morreu e a vila não esquece.</summary>
public sealed record Heroi(string Nome, string? Titulo, int Nivel, int Chefes, long Dia, string Como);

/// <summary>Quem derruba um chefe ganha título; os grandes ficam na memória depois de mortos.</summary>
public sealed partial class Mundo
{
    private const int NivelDeLembranca = 40;
    private const int LugaresNoSalao = 15;

    /// <summary>Os mortos ilustres, do maior pro menor.</summary>
    public List<Heroi> Memoria { get; } = new();

    private static void Consagrar(Habitante h, Especie chefe)
    {
        h.Chefes++;
        // vale sempre o título mais alto que a pessoa já conquistou
        var peso = chefe switch { Especie.Dragao => 3, Especie.Wyvern => 2, _ => 1 };
        if (peso <= Peso(h.Titulo)) return;
        h.Titulo = Titulos[peso - 1];
    }

    private static readonly string[] Titulos = { "Derruba-Gigantes", "Caça-Wyverns", "Mata-Dragões" };

    private static int Peso(string? titulo) => Array.IndexOf(Titulos, titulo) + 1;

    private void Lembrar(Habitante h, string como)
    {
        if (h.Crianca || h.Titulo is null && h.Nivel < NivelDeLembranca) return;

        Memoria.Add(new Heroi(h.NomeCompleto, h.Titulo, h.Nivel, h.Chefes, Dia, como));
        var maiores = Memoria.OrderByDescending(m => Peso(m.Titulo)).ThenByDescending(m => m.Chefes).ThenByDescending(m => m.Nivel)
            .Take(LugaresNoSalao).ToList();
        Memoria.Clear();
        Memoria.AddRange(maiores);
    }
}
