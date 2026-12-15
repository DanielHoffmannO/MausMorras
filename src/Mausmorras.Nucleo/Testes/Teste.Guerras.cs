using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Guerras entre vizinhas (paz, apoio, ficar de fora) e as três missões do mapa.</summary>
    [Prova(60, "guerras")]
    private static void ProvarGuerras(Mundo m)
    {
        void Limpar() { if (m.DecisaoPendente is { } d) m.Decidir(d.Id, false); }
        bool Cron(string trecho) => m.Cronica.Any(c => c.Contains(trecho));

        // 1) apaziguar
        Limpar();
        m.InvocarPoder("comida"); m.InvocarPoder("tesouro");
        if (m.GuerraAtual is not null) m.Apaziguar();
        m.InvocarPoder("comida");
        var comida = m.Comida;
        m.DeclararGuerra();
        if (m.GuerraAtual is null || m.DecisaoPendente is null || !m.DecisaoPendente.Titulo.StartsWith("Guerra")) throw new Exception("guerra: não abriu guerra com decisão");
        m.Decidir(m.DecisaoPendente.Id, true);
        if (m.GuerraAtual is not null || m.Comida != comida - 200 || !Cron("termina em paz")) throw new Exception("guerra: apaziguar não funcionou");

        // 2) apoiar um lado
        m.DeclararGuerra(); Limpar();
        var g = m.GuerraAtual!;
        var lado = m.Cidades.First(c => c.Nome == g.A);
        var tes = m.Tesouro;
        m.ApoiarNaGuerra(g.A);
        if (m.Tesouro != tes - 150 || g.Apoio != g.A) throw new Exception("guerra: apoio não cobrou");
        m.TerminarGuerraAgora();
        if (m.GuerraAtual is not null || !lado.Aliada || !Cron("com a ajuda da vila")) throw new Exception("guerra: apoio sem consequência");

        // 3) ficar de fora: refugiados chegam e a perdedora encolhe
        m.DeclararGuerra(); Limpar();
        var gente = m.Habitantes.Count;
        var soma = m.Cidades.Sum(c => c.Gente);
        m.TerminarGuerraAgora();
        if (m.GuerraAtual is not null || m.Habitantes.Count <= gente || m.Cidades.Sum(c => c.Gente) >= soma || !Cron("refugiados chegam")) throw new Exception("guerra: ficar de fora sem consequência");

        // missões: cada tipo é oferecida, o grupo marcha e a chegada resolve com crônica
        var cumpridas = 0;
        for (var tipo = 0; tipo < 3; tipo++)
        {
            Limpar();
            if (m.MissaoAtual is null && !m.OferecerMissao(tipo)) throw new Exception("missão: não achou lugar");
            if (m.MissaoAtual!.Grupo.Count == 0) m.EnviarMissao();
            var enviados = m.MissaoAtual!.Grupo.ToList();
            if (enviados.Count == 0 || !m.Habitantes.Any(h => enviados.Contains(h.Id) && h.Ordem.Count > 0)) throw new Exception("missão: o grupo não saiu");
            var antes = m.Tesouro + m.Comida;
            var tipoAtual = m.MissaoAtual.Tipo;
            m.ChegarNaMissaoAgora();
            if (tipoAtual == 0)
            {
                if (m.DecisaoPendente is null) throw new Exception("missão: ruína sem enigma");
                m.Decidir(m.DecisaoPendente.Id, true);
            }
            if (m.MissaoAtual is not null) throw new Exception("missão: não resolveu");
            if (m.Tesouro + m.Comida > antes) cumpridas++;
            if (!Cron("enigma") && !Cron("covil") && !Cron("caravana") && !Cron("armadilha") && !Cron("Bandidos")) throw new Exception("missão: sem crônica");
        }

        // save antigo (sem os campos novos) ainda carrega; com eles, volta igual
        m.DeclararGuerra(); Limpar(); m.OferecerMissao(1);
        var json = System.Text.Json.Nodes.JsonNode.Parse(m.Salvar())!.AsObject();
        foreach (var chave in new[] { "Guerra", "Missao", "GuerrasVividas", "MissoesCumpridas" }) json.Remove(chave);
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()), 3);
        if (velho.GuerraAtual is not null || velho.MissaoAtual is not null) throw new Exception("save antigo trouxe guerra");
        var novo = Mundo.Carregar(m.Salvar(), 3);
        if (novo.GuerraAtual is null || novo.MissaoAtual is null || novo.GuerrasVividas != m.GuerrasVividas) throw new Exception("guerra/missão não voltaram do save");
        Console.WriteLine($"guerras e missões ok · {m.GuerrasVividas} guerras · {cumpridas}/3 missões com ganho · {m.MissoesCumpridas} cumpridas");
    }
}
