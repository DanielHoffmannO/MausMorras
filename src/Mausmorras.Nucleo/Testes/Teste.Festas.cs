using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Festas das quatro estações (efeito mensurável, crônica, save) e as pesquisas.</summary>
    [Prova(40, "festas")]
    private static void ProvarFestas()
    {
        var m = new Mundo(11);
        // pula pra cada estação (8 dias cada) no dia da festa e aceita
        for (var e = 0; e < 4; e++)
        {
            while (m.Estacao != (Estacao)e || m.Dia % Mundo.DiasPorEstacao != Mundo.DiaDaFesta) m.Avancar();
            m.InvocarPoder("comida"); m.InvocarPoder("tesouro");
            m.Decidir(m.DecisaoPendente?.Id ?? -1, false); // limpa qualquer pergunta
            var (comida, tesouro, feitas) = (m.Comida, m.Tesouro, m.FestasFeitas);
            m.ProporFesta();
            if (m.DecisaoPendente is null) throw new Exception($"festa: estação {e} não propôs nada");
            m.Decidir(m.DecisaoPendente.Id, true);
            if (m.FestasFeitas != feitas + 1 || !m.EmFesta) throw new Exception($"festa: estação {e} não aconteceu");
            var mexeu = e is 0 or 2 ? m.Comida < comida + 100 : e == 1 ? m.Tesouro != tesouro : m.Comida > comida;
            if (!mexeu) throw new Exception($"festa: estação {e} sem efeito mensurável");
            if (!m.Cronica.Any(c => c.Contains(Mundo.NomesDasFestas[e]) || c.Contains("Festa") || c.Contains("Torneio") || c.Contains("Feira"))) throw new Exception("festa: sem linha na crônica");
        }
        // recusar não cobra nada
        var (c0, t0) = (m.Comida, m.Tesouro);
        m.ProporFesta(); m.Decidir(m.DecisaoPendente!.Id, false);
        if (m.Comida != c0 || m.Tesouro != t0) throw new Exception("festa: recusar custou algo");

        // pesquisa: sem material não começa; com material, leva o prazo e ganha efeito
        var p = new Mundo(12);
        p.Pesquisar(1);
        if (p.PesquisaAtual >= 0) throw new Exception("pesquisa: começou sem tesouro");
        p.InvocarPoder("tesouro");
        var antes = p.Tesouro;
        p.Pesquisar(1);
        if (p.PesquisaAtual != 1 || p.Tesouro != antes - Mundo.Pesquisas[1].Tesouro) throw new Exception("pesquisa: não cobrou ou não começou");
        for (var i = 0; i < Mundo.Pesquisas[1].Dias * Mundo.CiclosPorDia + Mundo.CiclosPorDia; i++) p.Avancar();
        if (!p.Pesquisado(1) || p.PesquisaAtual != -1) throw new Exception("pesquisa: não terminou no prazo");
        var salvo = Mundo.Carregar(p.Salvar(), 5);
        if (!salvo.Pesquisado(1) || salvo.FestasFeitas != p.FestasFeitas) throw new Exception("festas/pesquisa: save não guardou");
        var velho = System.Text.Json.Nodes.JsonNode.Parse(p.Salvar())!.AsObject();
        foreach (var campo in new[] { "FestaTipo", "FestaAte", "FestasFeitas", "PesquisasProntas", "PesquisaAtual", "PesquisaPronta" }) velho.Remove(campo);
        var carregado = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(velho.ToJsonString()), 6);
        if (carregado.Pesquisado(1) || carregado.EmFesta || carregado.PesquisaAtual != -1) throw new Exception("festas: save antigo veio sujo");
        Console.WriteLine($"festas ok · {m.FestasFeitas} festas · medicina pesquisada e save antigo carrega");
    }
}
