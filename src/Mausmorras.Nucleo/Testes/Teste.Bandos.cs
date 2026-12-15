using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Lobos em matilha: existem bandos, o alfa liga os membros, a queda do alfa dispersa e um save sem bandos os refaz.</summary>
    [Prova(110, "bandos")]
    private static void ProvarBandos(Mundo mundo)
    {
        if (mundo.Bandos.Count == 0) throw new Exception("bandos: não existe nenhum bando de lobos");
        foreach (var b in mundo.Bandos)
        {
            if (b.Membros.Count is < 3 or > 6 || !b.Membros.Contains(b.Alfa) || !b.Alfa.EhAlfa) throw new Exception("bandos: bando torto");
            if (b.Membros.Any(m => m.Bando != b || m.Especie != Especie.Lobo)) throw new Exception("bandos: o alfa não liga os membros");
        }
        var alvo = mundo.Bandos[0];
        var seguidores = alvo.Membros.Where(m => m != alvo.Alfa).ToList();
        var total = mundo.Bandos.Count;
        alvo.Alfa.Vida = 0;
        mundo.Avancar();
        if (mundo.Bandos.Contains(alvo) || seguidores.Any(m => m.Bando == alvo)) throw new Exception("bandos: a queda do alfa não dispersou o bando");

        var velho = Mundo.Carregar(mundo.Salvar(), 4);
        velho.Avancar();
        if (velho.Bandos.Count == 0) throw new Exception("bandos: o save não refez os bandos");
        Console.WriteLine($"bandos ok · {total} bandos, {mundo.Monstros[0].Count(m => m.Especie == Especie.Lobo)} lobos · alfa caiu e o bando se desfez · {velho.Bandos.Count} bandos depois de carregar");
    }
}
