using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Economia do tesouro: o gasto automático respeita a reserva mínima, o tesouro cresce e a vila ainda forja e festeja.</summary>
    [Prova(180, "tesouro")]
    private static void ProvarTesouro()
    {
        const int Dias = 24;
        var m = new Mundo(31);
        var gasto = new int[8];
        var anterior = new int[8];
        var violacoes = 0;
        var ultima = "";
        var obrasAntes = 0;
        var fim = new List<int>();
        var diaAnterior = m.Dia;
        var fontes = new[] { Mundo.Fonte.Forja, Mundo.Fonte.Festa, Mundo.Fonte.Casas };
        for (var i = 0; i < Dias * Mundo.CiclosPorDia; i++)
        {
            m.Avancar();
            if (m.Dia != diaAnterior) { fim.Add(m.Tesouro); Array.Clear(anterior); obrasAntes = 0; diaAnterior = m.Dia; }
            var gastouAgora = false;
            foreach (var f in fontes)
            {
                var s = m.SaiuHojeEm(f);
                if (s > anterior[(int)f]) { gasto[(int)f] += s - anterior[(int)f]; gastouAgora = true; }
                anterior[(int)f] = s;
            }
            // obra grande no mesmo ciclo usa o tesouro de propósito (a reserva dela é outra), então esse ciclo não vale
            var obraAgora = m.SaiuHojeEm(Mundo.Fonte.Obras) > obrasAntes;
            obrasAntes = m.SaiuHojeEm(Mundo.Fonte.Obras);
            // 150 de folga: a caravana do mercado pode comprar comida no mesmo ciclo
            if (gastouAgora && !obraAgora && m.Tesouro < m.ReservaMinima - 150) { violacoes++; ultima = $"dia {m.Dia} tesouro {m.Tesouro} reserva {m.ReservaMinima} gente {m.Habitantes.Count} evento {m.NomeDoEvento} hoje {m.TesouroHoje}"; }
        }
        if (violacoes > 0) throw new Exception($"tesouro: o gasto automático furou a reserva {violacoes} vezes (última: {ultima})");
        if (gasto[(int)Mundo.Fonte.Forja] == 0) throw new Exception("tesouro: a vila nunca forjou");
        if (gasto[(int)Mundo.Fonte.Festa] == 0) throw new Exception("tesouro: a vila nunca fez festa");
        var metade = fim.Count / 2;
        var primeira = fim.Take(metade).Average();
        var segunda = fim.Skip(metade).Average();
        if (segunda < primeira * 0.9) throw new Exception($"tesouro: não cresce (média {primeira:0} depois {segunda:0})");
        if (!m.TesouroHoje.StartsWith("+")) throw new Exception("tesouro: linha do dia torta: " + m.TesouroHoje);
        if (m.Historia.Count == 0 || m.Historia[^1].Entrou <= 0) throw new Exception("tesouro: o resumo do dia não guardou as entradas");

        // save antigo sem o fluxo carrega; o novo volta igual
        var dados = m.Salvar();
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("Fluxo");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 7);
        if (velho.EntrouHoje != 0) throw new Exception("tesouro: save antigo trouxe fluxo");
        for (var i = 0; i < 100; i++) velho.Avancar();
        if (!Mundo.Carregar(dados, 8).Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("tesouro: o save não volta igual");
        Console.WriteLine($"tesouro ok · média dos dias {primeira:0} -> {segunda:0} · forja {gasto[(int)Mundo.Fonte.Forja]}, festa {gasto[(int)Mundo.Fonte.Festa]}, casas {gasto[(int)Mundo.Fonte.Casas]} (pedra {m.CasasDePedra}) · reserva mínima {m.ReservaMinima} · hoje {m.TesouroHoje} · dias {string.Join(" ", fim)}");
    }
}
