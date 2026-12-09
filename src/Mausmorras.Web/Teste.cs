using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Roda a simulação sem tela, pra conferir equilíbrio e desempenho (docker build --target teste).</summary>
static class Teste
{
    public static void Rodar(int ciclos)
    {
        var mundo = new Mundo(1);
        ProvarComandos(mundo);
        var relogio = Stopwatch.StartNew();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Console.WriteLine("perfil ms: " + string.Join(" ", new[] { "campos", "tempo", "caravanas", "gente", "monstros", "reabastecer", "evoluir" }.Select((n, i) => $"{n} {Mundo.Perfil[i] * 1000 / Stopwatch.Frequency}")));
        var antes = new Dictionary<int, (int, Posicao)>();

        for (var i = 1; i <= ciclos; i++)
        {
            var amostra = i % 1000 == 0;
            if (amostra) antes = mundo.Habitantes.ToDictionary(h => h.Id, h => (h.Andar, h.Posicao));
            mundo.Avancar();
            if (!amostra) continue;

            Imprimir(mundo, antes, relogio.Elapsed.TotalMilliseconds / i);
        }
    }

    private static void Imprimir(Mundo mundo, Dictionary<int, (int, Posicao)> antes, double msPorCiclo)
    {
        var gente = mundo.Habitantes;
        var parados = gente.Count(h => antes.TryGetValue(h.Id, out var a) && a == (h.Andar, h.Posicao));
        var explorado = string.Join("/", mundo.Andares.Skip(1).Select(a => $"{100 * a.TotalExplorado / a.TotalCaminhavel}"));
        Console.WriteLine(string.Join(" ",
            $"dia {mundo.Dia,3} {mundo.Estacao,-9}",
            $"vivos {gente.Count,3} (crianças {gente.Count(h => h.Crianca),2}, guerreiras {gente.Count(h => h.Oficio == Oficio.Guerreira),2})",
            $"mortes {mundo.Mortes,4} nasc {mundo.Nascimentos,3}",
            $"comida {mundo.Comida,5} madeira {mundo.Madeira,5} tesouro {mundo.Tesouro,6}",
            $"casas {mundo.Casas,3} era {mundo.Era,-12} arena {(mundo.TemArena ? 's' : 'n')} mercado {(mundo.TemMercado ? 's' : 'n')}",
            $"exped {gente.Count(h => h.Expedicao)} explorado {explorado}%",
            $"invasões {mundo.Invasoes,2} chefes {mundo.ChefesAbatidos} dragão {(mundo.TemDragaoVivo ? "vivo" : "morto")} mata {mundo.Monstros[0].Count(m => m.EhSelvagem)}",
            $"nívelMáx {gente.Max(h => h.Nivel),2} parados {parados,3} {msPorCiclo:0.0}ms/ciclo"));
    }

    /// <summary>Exercita os comandos do jogador pra pegar exceções antes de ir pro ar.</summary>
    private static void ProvarComandos(Mundo mundo)
    {
        for (var i = 0; i < 50; i++) mundo.Avancar();

        var h = mundo.Habitantes.First(x => !x.Crianca && x.Andar == 0);
        mundo.Ordenar(h.Id, new Posicao(h.Posicao.X + 12, h.Posicao.Y));
        mundo.MudarOficio(h.Id, Oficio.Pescador);
        foreach (var poder in new[] { "madeira", "comida", "tesouro", "cura", "bencao", "imigrantes", "monstros", "desabamento", "dragao", "invasao" })
            mundo.InvocarPoder(poder);

        var praca = mundo.Andares[0].Chegada;
        foreach (var tipo in new[] { "casa", "lavoura", "torre" })
            mundo.ConstruirEm(tipo, new Posicao(praca.X + 25, praca.Y + 20));
        for (var i = 0; i < 100; i++) mundo.Avancar();

        // responde um punhado de decisões, aceitando e recusando
        for (int i = 0, respondidas = 0; i < 20000 && respondidas < 12; i++)
        {
            mundo.Avancar();
            if (mundo.DecisaoPendente is not { } d) continue;
            mundo.Decidir(d.Id, aceitar: respondidas++ % 3 != 2);
            if (mundo.DecisaoPendente is not null) throw new InvalidOperationException("a decisão não saiu da tela");
        }
        Console.WriteLine("decisões ok · " + string.Join(" | ", mundo.Cronica.Where(l => l.Contains("refugiado") || l.Contains("baú") || l.Contains("festa") || l.Contains("resgate") || l.Contains("mercador")).TakeLast(5)));

        for (var foco = 1; foco < Mundo.Focos.Length; foco++) { mundo.MudarFoco(foco); Console.WriteLine($"foco {Mundo.Focos[foco]}: guerreiras {mundo.Habitantes.Count(x => x.Oficio == Oficio.Guerreira)} exploradores {mundo.Habitantes.Count(x => x.Oficio == Oficio.Explorador)} coletores {mundo.Habitantes.Count(x => x.Oficio == Oficio.Coletor)}"); }
        mundo.MudarFoco(0);
        for (var dec = 1; dec < Mundo.Decretos.Length; dec++) mundo.Decretar(dec);
        if (mundo.Decreto != 2) throw new Exception("decreto não pegou");
        mundo.Decretar(0);
        {
            var gente = mundo.Habitantes.Where(x => !x.Crianca && x.Andar == 0).Take(10).ToList();
            var ids = gente.Select(x => x.Id).ToList();
            mundo.MudarOficioDoGrupo(ids, Oficio.Pescador);
            if (gente.Any(x => x.Oficio != Oficio.Pescador)) throw new Exception("grupo: ofício não trocou");
            var destino = mundo.Andares[0].Chegada;
            mundo.OrdenarGrupo(ids, destino);
            if (gente.Count(x => x.Ordem.Count > 0 || x.Posicao == destino) < 8) throw new Exception("grupo: poucos receberam a ordem");
            Console.WriteLine("grupo ok");
        }
        foreach (var tipo in new[] { "biblioteca", "estatua", "castelo" }) mundo.ConstruirEm(tipo, new Posicao(praca.X + 30, praca.Y - 20));
        mundo.Presentear(mundo.Cidades[0].Nome);
        Console.WriteLine("cidades: " + string.Join(" | ", mundo.Cidades.Select(c => $"{c.Nome} {Mundo.Estagios[c.Estagio]} {c.Gente} hab {c.Casas} casas")) + $" · caravanas na estrada {mundo.Caravanas.Count}");
        Console.WriteLine($"heróis vivos {mundo.Habitantes.Count(x => x.Titulo is not null)} · na memória {mundo.Memoria.Count} · {mundo.Memoria.FirstOrDefault()}");
        Console.WriteLine($"crônica com lugar: {mundo.Cronica.Count(l => mundo.OndeFoi(l) is not null)} de {mundo.Cronica.Count}");

        {
            var guerreira = mundo.Habitantes.FirstOrDefault(x => !x.Crianca && x.Oficio == Oficio.Guerreira);
            if (guerreira is not null)
            {
                mundo.DesignarCapita(guerreira.Id);
                if (mundo.CapitaId != guerreira.Id) throw new Exception("capitã não foi designada");
                mundo.Conversar(guerreira.Id);
                if (guerreira.UltimaConversa != mundo.Dia) throw new Exception("conversa não registrada");
                mundo.Conversar(guerreira.Id);
                Console.WriteLine($"capitã ok · {guerreira.NomeCompleto} · conversa ok");
            }
        }
        if (mundo.Minas == 0) throw new Exception("minas: nenhuma mina no mapa");
        {
            var mineiros = mundo.Habitantes.Where(x => !x.Crianca && x.Andar == 0 && !x.Expedicao).Take(6).Select(x => x.Id).ToList();
            mundo.MudarOficioDoGrupo(mineiros, Oficio.Minerador);
            var minerou = false;
            for (var i = 0; i < 1500 && !minerou; i++)
            {
                mundo.Avancar();
                minerou = mundo.Habitantes.Any(x => mineiros.Contains(x.Id) && x.Oficio == Oficio.Minerador && x.Acao == "minerando");
            }
            if (!minerou) throw new Exception("minas: ninguém chegou a minerar");
            Console.WriteLine($"minas ok · {mundo.Minas} minas, mineradores {mundo.Habitantes.Count(x => x.Oficio == Oficio.Minerador)}");
        }

        {
            // pântanos: existem, dá pra chegar neles andando e o save antigo (sem brejo) ganha pântanos ao carregar
            var mapa = mundo.Andares[0].Mapa;
            int brejos = 0, mangues = 0, alcancados = 0;
            var vistos = new HashSet<Posicao>();
            var fila = new Queue<Posicao>();
            fila.Enqueue(mundo.Andares[0].Chegada); vistos.Add(mundo.Andares[0].Chegada);
            while (fila.TryDequeue(out var p))
                foreach (var l in new[] { new Posicao(1, 0), new Posicao(-1, 0), new Posicao(0, 1), new Posicao(0, -1) })
                {
                    var n = new Posicao(p.X + l.X, p.Y + l.Y);
                    if (mapa.EhCaminhavel(n) && vistos.Add(n)) fila.Enqueue(n);
                }
            for (var x = 0; x < mapa.Largura; x++)
                for (var y = 0; y < mapa.Altura; y++)
                {
                    if (mapa[x, y] == TipoDeCelula.Brejo) { brejos++; if (vistos.Contains(new Posicao(x, y))) alcancados++; }
                    if (mapa[x, y] == TipoDeCelula.Mangue) { mangues++; if (mapa.EhCaminhavel(x, y)) throw new Exception("pântano: mangue passável"); }
                }
            if (mundo.Pantanos == 0 || brejos < 100 || mangues == 0) throw new Exception("pântano: nenhum pântano no mapa");
            if (alcancados < brejos / 2) throw new Exception("pântano: brejo inalcançável");
            var antigo = Mundo.Carregar(mundo.Salvar(), 3);
            var mapaAntigo = antigo.Andares[0].Mapa;
            for (var x = 0; x < mapaAntigo.Largura; x++)
                for (var y = 0; y < mapaAntigo.Altura; y++)
                    if (mapaAntigo[x, y] is TipoDeCelula.Brejo or TipoDeCelula.Junco or TipoDeCelula.Mangue) mapaAntigo[x, y] = TipoDeCelula.Grama;
            var recarregado = Mundo.Carregar(antigo.Salvar(), 4);
            if (recarregado.Pantanos == 0) throw new Exception("pântano: save antigo não ganhou pântanos");
            Console.WriteLine($"pântanos ok · {mundo.Pantanos} pântanos, {brejos} brejos ({alcancados} alcançáveis), {mangues} mangues · save antigo recriou {recarregado.Pantanos}");
        }

        var dados = mundo.Salvar();
        var carregado = Mundo.Carregar(dados, 2);
        if (carregado.CapitaId != mundo.CapitaId) throw new Exception("a capitã não voltou do save");
        if (!carregado.Salvar().AsSpan().SequenceEqual(dados)) throw new InvalidOperationException("o save não volta igual");
        for (var i = 0; i < 300; i++) carregado.Avancar();
        Console.WriteLine($"save ok · {dados.Length / 1024} KB · {carregado.Habitantes.Count} habitantes depois de carregar");

        Console.WriteLine("comandos ok · " + string.Join(" | ", mundo.Cronica.Reverse().Take(6)));
    }
}
