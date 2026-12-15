using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    private static int Manhattan(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    /// <summary>
    /// Minas finitas: cada mina tem quantidade (mais rica longe da vila), esgota, some do mapa e avisa na crônica; o save antigo
    /// (sem quantidade) ganha depósitos sem resetar o mundo; a vila acha e abre jazida nova; e nunca fica sem mina de repente.
    /// </summary>
    [Prova(420, "depositos")]
    private static void ProvarDepositos()
    {
        var m = new Mundo(21, 400, 280);
        var vila = m.Andares[0];
        var mapa = vila.Mapa;
        int Celulas(Mundo w, TipoDeCelula t) { var n = 0; var a = w.Andares[0].Mapa; for (var x = 0; x < a.Largura; x++) for (var y = 0; y < a.Altura; y++) if (a[x, y] == t) n++; return n; }
        bool Aberto(Deposito d) => d.Estado == EstadoDeDeposito.Aberto;

        // 1. todo depósito tem quantidade, há jazidas ocultas, e quanto mais longe mais rico
        var abertos = m.Depositos.Where(Aberto).ToList();
        if (abertos.Count == 0 || abertos.Count != m.Minas || abertos.Count != Celulas(m, TipoDeCelula.Mina)) throw new Exception($"depositos: minas {m.Minas}, depósitos abertos {abertos.Count}, células {Celulas(m, TipoDeCelula.Mina)}");
        if (m.Depositos.Any(d => d.Restante <= 0 || d.Inicial < d.Restante)) throw new Exception("depositos: depósito sem quantidade");
        if (!m.Depositos.Any(d => d.Estado == EstadoDeDeposito.Oculto)) throw new Exception("depositos: nenhuma jazida oculta nasceu");
        var porDistancia = m.Depositos.OrderBy(d => Manhattan(d.Posicao, vila.Chegada)).ToList();
        var metade = porDistancia.Count / 2;
        double Media(IEnumerable<Deposito> l) => l.Average(d => (double)d.Inicial);
        if (Media(porDistancia.Skip(metade)) <= Media(porDistancia.Take(metade))) throw new Exception("depositos: os depósitos longe da vila não são mais ricos");
        if (porDistancia.Select(d => d.Inicial).Distinct().Count() < porDistancia.Count / 2) throw new Exception("depositos: tamanhos não variam");

        // 2. aviso de quase vazia e esgotamento: a célula vira terra, o depósito some e a crônica avisa
        var perto = abertos.OrderBy(d => Manhattan(d.Posicao, vila.Chegada)).First();
        perto.Restante = perto.Inicial / 5 + 1;
        m.ExtrairDoDeposito(new Posicao(perto.X - 1, perto.Y), 2);
        if (!m.Cronica.Any(l => l.Contains("quase vazia"))) throw new Exception("depositos: sem aviso de mina quase vazia");
        perto.Restante = 2;
        var minasAntes = m.Minas;
        m.ExtrairDoDeposito(new Posicao(perto.X - 1, perto.Y), 2);
        if (mapa[perto.X, perto.Y] == TipoDeCelula.Mina || m.Depositos.Contains(perto) || m.Minas != minasAntes - 1) throw new Exception("depositos: mina esgotada não sumiu");
        if (!mapa.EhCaminhavel(perto.Posicao)) throw new Exception("depositos: o lugar da mina esgotada deveria ficar livre");
        if (!m.Cronica.Any(l => l.Contains("se esgotou"))) throw new Exception("depositos: a crônica não avisou o esgotamento");

        // 3. esgotada, não reabre sozinha ao carregar; o que sobrou volta igual
        var salvo = m.Salvar();
        var volta = Mundo.Carregar(salvo, 5);
        if (volta.Minas != m.Minas || !volta.Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("depositos: o save com depósitos não volta igual");
        if (volta.Depositos.Count != m.Depositos.Count) throw new Exception("depositos: depósitos mudaram ao carregar");

        // 4. migração: save de antes dos depósitos (sem o módulo) ganha quantidade em cada mina, sem mexer no mapa
        var antigo = JsonNode.Parse(salvo)!.AsObject();
        SemModulo(antigo, "depositos");
        var minasNoMapa = Celulas(m, TipoDeCelula.Mina);
        var migrado = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 6);
        if (Celulas(migrado, TipoDeCelula.Mina) != minasNoMapa || migrado.Minas != minasNoMapa) throw new Exception("depositos: a migração mexeu nas minas do mapa");
        foreach (var d in migrado.Depositos.Where(Aberto))
        {
            if (d.Restante <= 0 || d.Inicial <= 0) throw new Exception("depositos: mina migrada sem quantidade");
            if (migrado.Andares[0].Mapa[d.X, d.Y] != TipoDeCelula.Mina) throw new Exception("depositos: depósito migrado fora de uma mina");
        }
        if (migrado.Depositos.Count(Aberto) != minasNoMapa) throw new Exception("depositos: mina sem depósito depois da migração");
        var salvoMigrado = migrado.Salvar();
        if (!Mundo.Carregar(salvoMigrado, 7).Salvar().AsSpan().SequenceEqual(salvoMigrado)) throw new Exception("depositos: o save migrado não volta igual");
        for (var i = 0; i < 300; i++) migrado.Avancar();

        // 5. expansão: com todas as minas esgotadas, a vila manda procurar, acha e abre uma nova (e a crônica conta)
        var e = new Mundo(22, 400, 280);
        foreach (var d in e.Depositos.Where(Aberto).ToList()) { d.Restante = 2; e.ExtrairDoDeposito(new Posicao(d.X - 1, d.Y), 2); }
        if (e.Minas != 0) throw new Exception("depositos: sobraram minas depois de esgotar todas");
        var linhas = new List<string>();
        void Ler(Mundo w) { foreach (var l in w.Cronica) if (!linhas.Contains(l)) linhas.Add(l); }
        for (var i = 0; i < 12 * Mundo.CiclosPorDia && e.Minas == 0; i++) { e.Avancar(); if (i % 50 == 0) Ler(e); }
        Ler(e);
        if (e.Minas == 0) throw new Exception("depositos: a vila não abriu mina nova em 12 dias. crônica: " + string.Join(" | ", linhas.Where(l => l.Contains("jazida") || l.Contains("mina"))));
        if (!linhas.Any(l => l.Contains("parte atrás de nova jazida"))) throw new Exception("depositos: sem a crônica da partida atrás de jazida");
        if (!linhas.Any(l => l.Contains("exploradores") || l.Contains("avistou"))) throw new Exception("depositos: ninguém descobriu a jazida");
        var nova = e.Depositos.First(Aberto);
        if (e.Andares[0].Mapa[nova.X, nova.Y] != TipoDeCelula.Mina) throw new Exception("depositos: a mina nova não está no mapa");

        // 6. a vila não trava: muitos dias de minério, sempre há mina aberta ou jazida a caminho, e a mina próxima dura dezenas de dias
        var v = new Mundo(23, 400, 280);
        var vistos = v.Depositos.Where(Aberto).Select(d => d.Id).ToHashSet();
        var primeiraSecou = 0L;
        var diasSemMina = 0;
        var maiorSemMina = 0;
        var esgotadas = 0;
        var diasMinerando = 0;
        var mineirou = false;
        for (var dia = 1; dia <= 150; dia++)
        {
            for (var c = 0; c < Mundo.CiclosPorDia; c++)
            {
                v.Avancar();
                if (c % 20 == 0 && v.Habitantes.Any(h => h.Acao == "minerando")) mineirou = true;
            }
            if (mineirou) diasMinerando++;
            mineirou = false;
            var agora = v.Depositos.Where(Aberto).Select(d => d.Id).ToHashSet();
            var sumiram = vistos.Count(id => !agora.Contains(id));
            if (sumiram > 0 && primeiraSecou == 0) primeiraSecou = dia;
            esgotadas += sumiram;
            vistos.UnionWith(agora);
            vistos.ExceptWith(vistos.Where(id => !agora.Contains(id)).ToList());
            diasSemMina = agora.Count == 0 && !v.ProcurandoJazida ? diasSemMina + 1 : 0;
            maiorSemMina = Math.Max(maiorSemMina, diasSemMina);
            if (v.Habitantes.Count == 0) throw new Exception("depositos: a vila morreu antes do fim do teste");
        }
        if (maiorSemMina > 6) throw new Exception($"depositos: a vila ficou {maiorSemMina} dias sem mina e sem jazida a caminho");
        if (v.Minas == 0 && !v.ProcurandoJazida) throw new Exception("depositos: no fim a vila está sem mina e sem rumo");
        if (primeiraSecou != 0 && primeiraSecou < 25) throw new Exception($"depositos: a primeira mina esgotou no dia {primeiraSecou} (cedo demais)");
        if (diasMinerando < 30) throw new Exception($"depositos: só houve minério em {diasMinerando} de 150 dias");
        Console.WriteLine($"depositos ok · {abertos.Count} minas + {m.Depositos.Count - abertos.Count} jazidas · migração ok · expansão em {linhas.Count(l => l.Contains("jazida"))} avisos · 150 dias: {esgotadas} esgotadas (a primeira no dia {primeiraSecou}), {v.Minas} abertas, {diasMinerando} dias minerando, no máximo {maiorSemMina} dias sem mina");
    }
}
