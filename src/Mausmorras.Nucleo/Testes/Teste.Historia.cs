using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Resumo por dia: limitado, vai no save e save antigo (sem o campo) carrega.</summary>
    [Prova(90, "historia")]
    private static void ProvarHistoria(Mundo m)
    {
        if (m.Historia.Count == 0) throw new Exception("história: nenhum dia guardado");
        m.PassarDiasParaTeste(Mundo.DiasDeHistoria + 30);
        if (m.Historia.Count != Mundo.DiasDeHistoria) throw new Exception("história: lista sem limite");
        if (m.Historia.Zip(m.Historia.Skip(1)).Any(p => p.Second.Dia <= p.First.Dia)) throw new Exception("história: dias fora de ordem");
        var json = System.Text.Json.Nodes.JsonNode.Parse(m.Salvar())!.AsObject();
        if (json["Historia"] is not System.Text.Json.Nodes.JsonArray lista || lista.Count != Mundo.DiasDeHistoria) throw new Exception("história: não foi para o save");
        json.Remove("Historia");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()), 4);
        if (velho.Historia.Count != 0) throw new Exception("história: save antigo trouxe dias");
        var novo = Mundo.Carregar(m.Salvar(), 4);
        if (novo.Historia.Count != Mundo.DiasDeHistoria || novo.Historia[^1] != m.Historia[^1]) throw new Exception("história: não voltou do save");
        Console.WriteLine($"história ok · {m.Historia.Count} dias · último: gente {m.Historia[^1].Gente}, comida {m.Historia[^1].Comida}");
    }
}
