using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>O save do mundo inteiro volta igual, carrega e roda mais um pouco (sempre por último).</summary>
    [Prova(9000, "save")]
    private static void ProvarSave(Mundo mundo)
    {
        var dados = mundo.Salvar();
        var carregado = Mundo.Carregar(dados, 2);
        if (carregado.CapitaId != mundo.CapitaId) throw new Exception("a capitã não voltou do save");
        if (!carregado.Salvar().AsSpan().SequenceEqual(dados)) throw new InvalidOperationException("o save não volta igual");
        if (carregado.Habitantes.Count(h => h.ConjugeId != 0) != mundo.Habitantes.Count(h => h.ConjugeId != 0)) throw new Exception("os casamentos não voltaram do save");
        for (var i = 0; i < 300; i++) carregado.Avancar();
        Console.WriteLine($"save ok · {dados.Length / 1024} KB · {carregado.Habitantes.Count} habitantes depois de carregar");

        Console.WriteLine("comandos ok · " + string.Join(" | ", mundo.Cronica.Reverse().Take(6)));
    }
}
