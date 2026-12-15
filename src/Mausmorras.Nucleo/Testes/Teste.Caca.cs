using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Bichos de caça: existem, são abatidos e um save sem eles (formato antigo) ainda carrega.</summary>
    [Prova(20, "caca")]
    private static void ProvarCaca(Mundo mundo)
    {
        if (!mundo.Presas.Any(p => p.Tipo == Caca.Cervo) || !mundo.Presas.Any(p => p.Tipo == Caca.Javali)) throw new Exception("caça: faltam cervos ou javalis na mata");
        if (mundo.Cacadas == 0) throw new Exception("caça: ninguém chegou a abater um bicho");
        Console.WriteLine($"caça ok · cervos {mundo.Presas.Count(p => p.Tipo == Caca.Cervo)} javalis {mundo.Presas.Count(p => p.Tipo == Caca.Javali)} · abatidos {mundo.Cacadas}");

        var antigo = System.Text.Json.Nodes.JsonNode.Parse(mundo.Salvar())!.AsObject();
        antigo.Remove("Presas");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 3);
        velho.Avancar();
        if (velho.Presas.Count == 0) throw new Exception("caça: save antigo não ganhou bichos");
    }
}
