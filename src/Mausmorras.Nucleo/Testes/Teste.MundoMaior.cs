using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// O mundo de 1000x700: as cidades cabem e se espalham, tudo é alcançável a pé, e o save do mapa antigo (600x400,
    /// sem o tamanho gravado) carrega com o tamanho que tinha, roda e volta igual.
    /// </summary>
    [Prova(190, "mundomaior")]
    private static void ProvarMundoMaior(Mundo mundo)
    {
        var vila = mundo.Andares[0];
        if (vila.Mapa.Largura != Mundo.LarguraPadrao || vila.Mapa.Altura != Mundo.AlturaPadrao) throw new Exception("mundo maior: a vila não tem o tamanho novo");
        if (mundo.Cidades.Count != 6) throw new Exception($"mundo maior: {mundo.Cidades.Count} cidades em vez de 6");
        var longe = 0;
        foreach (var c in mundo.Cidades)
        {
            if (c.X < 20 || c.Y < 20 || c.X >= vila.Mapa.Largura - 20 || c.Y >= vila.Mapa.Altura - 20) throw new Exception("mundo maior: cidade na beira do mapa");
            if (vila.Distancia(Alvo.Subir, new Posicao(c.X, c.Y)) == Andar.SemCaminho) throw new Exception($"mundo maior: {c.Nome} não tem caminho até a vila");
            longe = Math.Max(longe, Math.Abs(c.X - vila.Chegada.X));
        }
        if (longe < 300) throw new Exception("mundo maior: as cidades não se espalharam");
        foreach (var boca in vila.Descidas.Keys)
            if (vila.Distancia(Alvo.Subir, boca) == Andar.SemCaminho) throw new Exception("mundo maior: boca de masmorra sem caminho");

        var antigo = new Mundo(5, Mundo.LarguraAntiga, Mundo.AlturaAntiga);
        if (antigo.Cidades.Count != 4) throw new Exception("mundo maior: o mapa antigo deveria ter 4 cidades");
        if (antigo.Andares[0].Mapa.Celulas.Any(c => c >= TipoDeCelula.Duna && c != TipoDeCelula.Veio)) throw new Exception("mundo maior: o mapa antigo ganhou bioma");
        var no = System.Text.Json.Nodes.JsonNode.Parse(antigo.Salvar())!.AsObject();
        foreach (var a in no["Andares"]!.AsArray()) { a!.AsObject().Remove("Largura"); a.AsObject().Remove("Altura"); }
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 6);
        if (velho.Andares[0].Mapa.Largura != Mundo.LarguraAntiga || velho.Andares[0].Mapa.Altura != Mundo.AlturaAntiga) throw new Exception("mundo maior: o save antigo mudou de tamanho");
        for (var i = 0; i < 300; i++) velho.Avancar();
        var de = Mundo.Carregar(velho.Salvar(), 7);
        if (!de.Salvar().AsSpan().SequenceEqual(velho.Salvar())) throw new Exception("mundo maior: o save antigo não volta igual");
        var novo = Mundo.Carregar(mundo.Salvar(), 8);
        if (novo.Andares[0].Mapa.Largura != Mundo.LarguraPadrao) throw new Exception("mundo maior: o save novo perdeu o tamanho");
        Console.WriteLine($"mundo maior ok · {Mundo.LarguraPadrao}x{Mundo.AlturaPadrao} · {mundo.Cidades.Count} cidades até {longe} células da praça · save antigo {Mundo.LarguraAntiga}x{Mundo.AlturaAntiga} carrega, roda e volta igual");
    }
}
