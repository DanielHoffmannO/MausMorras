using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Roda a simulação sem tela, pra conferir equilíbrio e desempenho (docker build --target teste).</summary>
static class Teste
{
    /// <summary>
    /// Compara o mapa antigo (600x400) com o atual: tempo de gerar, memória, custo de um ciclo, tamanho do save e da mensagem de rede.
    /// Os números saem no log do build; nada aqui reprova, só mede (o que reprova fica em ProvarMundoMaior).
    /// </summary>
    private static void MedirTamanho()
    {
        const int Ciclos = 1500;
        foreach (var (largura, altura) in new[] { (Mundo.LarguraAntiga, Mundo.AlturaAntiga), (Mundo.LarguraPadrao, Mundo.AlturaPadrao) })
        {
            GC.Collect();
            var base0 = GC.GetTotalMemory(true);
            var cronometro = Stopwatch.StartNew();
            var m = new Mundo(11, largura, altura);
            var gerar = cronometro.ElapsedMilliseconds;
            var memoriaGerada = (GC.GetTotalMemory(true) - base0) / (1024 * 1024);

            var perfilAntes = (long[])Mundo.Perfil.Clone();
            Array.Clear(Andar.TicksPorAlvo); Array.Clear(Andar.ChamadasPorAlvo);
            Mundo.TicksDeRota = 0; Mundo.ChamadasDeRota = 0;
            var tempos = new double[Ciclos];
            for (var i = 0; i < Ciclos; i++)
            {
                cronometro.Restart();
                m.Avancar();
                tempos[i] = cronometro.Elapsed.TotalMilliseconds;
            }
            var memoriaDepois = (GC.GetTotalMemory(true) - base0) / (1024 * 1024);
            var nomesDaFase = new[] { "campos", "tempo", "caravanas", "gente", "monstros", "reabastecer", "evoluir", "resto" };
            Console.WriteLine($"MEDIDA {largura}x{altura} · ms por ciclo em cada fase: " + string.Join(" ", nomesDaFase.Select((n, i) => $"{n} {(Mundo.Perfil[i] - perfilAntes[i]) * 1000.0 / Stopwatch.Frequency / Ciclos:0.00}")));
            Console.WriteLine($"MEDIDA {largura}x{altura} · campos de distância (total em ms/chamadas): " + string.Join(" ", Enum.GetValues<Alvo>().Where(a => Andar.ChamadasPorAlvo[(int)a] > 0).Select(a => $"{a} {Andar.TicksPorAlvo[(int)a] * 1000 / Stopwatch.Frequency}/{Andar.ChamadasPorAlvo[(int)a]}")) + $" · rotas {Mundo.TicksDeRota * 1000 / Stopwatch.Frequency} ms/{Mundo.ChamadasDeRota}");
            var media = tempos.Average();
            Array.Sort(tempos);

            cronometro.Restart();
            var dados = m.Salvar();
            var tSalvar = cronometro.ElapsedMilliseconds;
            long gz;
            cronometro.Restart();
            using (var saida = new MemoryStream())
            {
                using (var compactado = new System.IO.Compression.GZipStream(saida, System.IO.Compression.CompressionLevel.Fastest, true)) compactado.Write(dados);
                gz = saida.Length;
            }
            var tGz = cronometro.ElapsedMilliseconds;
            cronometro.Restart();
            var carregado = Mundo.Carregar(dados, 2);
            var tCarregar = cronometro.ElapsedMilliseconds;

            // rede: o mapa inteiro (ao abrir ou trocar de andar) e um quadro comum, em JSON, e quanto sobra depois de comprimir
            cronometro.Restart();
            var celulas = Quadro.Celulas(m, 0);
            var tCelulas = cronometro.Elapsed.TotalMilliseconds;
            long Comprimido(byte[] bytes)
            {
                using var saida = new MemoryStream();
                using (var d = new System.IO.Compression.DeflateStream(saida, System.IO.Compression.CompressionLevel.Fastest, true)) d.Write(bytes);
                return saida.Length;
            }
            cronometro.Restart();
            var comMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, celulas, 1, true), System.Text.Json.JsonSerializerOptions.Web);
            var tQuadro = cronometro.ElapsedMilliseconds;
            var semMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, null, 1, false), System.Text.Json.JsonSerializerOptions.Web);
            var gzMapa = Comprimido(comMapa);

            Console.WriteLine($"MEDIDA {largura}x{altura} · gerar {gerar} ms · memória do mundo {memoriaGerada} MB (depois de {Ciclos} ciclos {memoriaDepois} MB) · ciclo médio {media:0.00} ms, p99 {tempos[(int)(Ciclos * 0.99)]:0.0} ms, pior {tempos[^1]:0.0} ms");
            Console.WriteLine($"MEDIDA {largura}x{altura} · save {dados.Length / 1024} KB cru, {gz / 1024} KB compactado (salvar {tSalvar} ms + gzip {tGz} ms, carregar {tCarregar} ms) · rede: mapa inteiro {comMapa.Length / 1024} KB em JSON, {gzMapa / 1024} KB comprimido (montar células {tCelulas:0.0} ms, quadro {tQuadro} ms) · quadro comum {semMapa.Length / 1024} KB · habitantes {carregado.Habitantes.Count}");
        }
        GC.Collect();
        Console.WriteLine($"MEDIDA processo: {Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024)} MB de memória residente");
    }

    public static void Rodar(int ciclos)
    {
        MedirTamanho();
        if (ciclos <= 0) return; // "--teste 0": só as medidas
        var mundo = new Mundo(1);
        ProvarComandos(mundo);
        var relogio = Stopwatch.StartNew();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Console.WriteLine("perfil ms: " + string.Join(" ", new[] { "campos", "tempo", "caravanas", "gente", "monstros", "reabastecer", "evoluir", "resto" }.Select((n, i) => $"{n} {Mundo.Perfil[i] * 1000 / Stopwatch.Frequency}")));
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
        {
            var viz = mundo.Cidades[1];
            for (var t = 0; t < 40 && !viz.Aliada; t++)
            {
                viz.RancorAte = 0; viz.ProximaDiplomacia = 0;
                mundo.InvocarPoder("tesouro");
                mundo.Diplomatizar(viz.Nome, "alianca");
            }
            if (!viz.Aliada) throw new Exception("diplomacia: aliança nunca saiu");
            var outra = mundo.Cidades[2];
            outra.Gente = Math.Max(outra.Gente, 40);
            outra.Aliada = false;
            var pagou = false;
            for (var t = 0; t < 40 && !pagou; t++)
            {
                outra.RancorAte = 0; outra.ProximaDiplomacia = 0;
                var antes = mundo.Tesouro;
                mundo.Diplomatizar(outra.Nome, "tributo");
                pagou = mundo.Tesouro > antes;
            }
            if (!pagou) throw new Exception("diplomacia: tributo nunca saiu");
            outra.RancorAte = mundo.Ciclo + 100;
            outra.ProximaDiplomacia = 0;
            var gente = outra.Gente;
            mundo.Diplomatizar(outra.Nome, "alianca");
            if (outra.Aliada) throw new Exception("diplomacia: cidade com rancor aceitou conversa");
            var torre = mundo.PosicoesDasTorres.FirstOrDefault();
            if (mundo.PosicoesDasTorres.Count > 0)
            {
                mundo.InvocarPoder("madeira");
                mundo.UsarLugar("reforcar", torre);
                if (!mundo.Reforcadas.Contains(torre)) throw new Exception("torre não foi reforçada");
            }
            if (mundo.TemTemplo)
            {
                var templo = Enumerable.Range(0, mundo.Andares[0].Mapa.Largura).SelectMany(x => Enumerable.Range(0, mundo.Andares[0].Mapa.Altura).Select(y => new Posicao(x, y)))
                    .First(p => mundo.Andares[0].Mapa[p.X, p.Y] == TipoDeCelula.Templo);
                mundo.InvocarPoder("tesouro");
                var ferida = mundo.Habitantes.First(x => x.Andar == 0);
                ferida.Vida = 1;
                mundo.UsarLugar("bencao", templo);
                if (ferida.Vida != ferida.VidaMaxima) throw new Exception("templo não curou");
            }
            Console.WriteLine($"interações ok · {viz.Nome} aliada · tributo pago · {mundo.Reforcadas.Count} torres reforçadas · templo {(mundo.TemTemplo ? "curou" : "ainda não existe")}");
        }
        ProvarCaca(mundo);
        ProvarBarcos(mundo);
        ProvarFestas();

        ProvarPantano(mundo);
        ProvarGuerras(mundo);
        ProvarGelo(mundo);
        ProvarFamilias(mundo);
        ProvarHistoria(mundo);
        ProvarLava(mundo);
        ProvarBandos(mundo);
        ProvarLetras(mundo);
        ProvarMagos(mundo);
        ProvarLuta(mundo);
        ProvarFogo();
        ProvarCorpos();
        ProvarEventos();
        ProvarTesouro();
        ProvarMundoMaior(mundo);
        ProvarBiomas(mundo);
        ProvarTerrasVivas(mundo);
        var dados = mundo.Salvar();
        var carregado = Mundo.Carregar(dados, 2);
        if (carregado.CapitaId != mundo.CapitaId) throw new Exception("a capitã não voltou do save");
        if (!carregado.Salvar().AsSpan().SequenceEqual(dados)) throw new InvalidOperationException("o save não volta igual");
        if (carregado.Habitantes.Count(h => h.ConjugeId != 0) != mundo.Habitantes.Count(h => h.ConjugeId != 0)) throw new Exception("os casamentos não voltaram do save");
        for (var i = 0; i < 300; i++) carregado.Avancar();
        Console.WriteLine($"save ok · {dados.Length / 1024} KB · {carregado.Habitantes.Count} habitantes depois de carregar");

        Console.WriteLine("comandos ok · " + string.Join(" | ", mundo.Cronica.Reverse().Take(6)));
    }

    /// <summary>
    /// O mundo de 1000x700: as cidades cabem e se espalham, tudo é alcançável a pé, e o save do mapa antigo (600x400,
    /// sem o tamanho gravado) carrega com o tamanho que tinha, roda e volta igual.
    /// </summary>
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
        if (antigo.Andares[0].Mapa.Celulas.Any(c => c >= TipoDeCelula.Duna)) throw new Exception("mundo maior: o mapa antigo ganhou bioma");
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

    /// <summary>Os quatro biomas: células, longe da vila, criaturas que não saem do bioma, saque e crônica, excursão ao tesouro e save.</summary>
    private static void ProvarBiomas(Mundo mundo)
    {
        var vila = mundo.Andares[0];
        var mapa = vila.Mapa;
        var cont = new Dictionary<TipoDeCelula, int>();
        var perto = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var c = mapa[x, y];
                if (c < TipoDeCelula.Duna) continue;
                cont[c] = cont.GetValueOrDefault(c) + 1;
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1) perto++;
            }
        foreach (var (tipo, minimo) in new[] { (TipoDeCelula.Duna, 3000), (TipoDeCelula.Cacto, 100), (TipoDeCelula.Oasis, 20), (TipoDeCelula.MataDensa, 3000), (TipoDeCelula.Cipo, 1000), (TipoDeCelula.Lama, 300), (TipoDeCelula.Micelio, 2000), (TipoDeCelula.CogumeloGigante, 500), (TipoDeCelula.Tundra, 3000), (TipoDeCelula.Pinheiro, 500) })
            if (cont.GetValueOrDefault(tipo) < minimo) throw new Exception($"biomas: {tipo} tem {cont.GetValueOrDefault(tipo)} células (mínimo {minimo})");
        if (perto > 0) throw new Exception($"biomas: {perto} células de bioma em cima da vila");
        if (mapa.EhCaminhavel(vila.Chegada.X, vila.Chegada.Y) == false) throw new Exception("biomas: a praça ficou trancada");
        foreach (var t in new[] { TipoDeCelula.Cacto, TipoDeCelula.MataDensa, TipoDeCelula.CogumeloGigante, TipoDeCelula.Pinheiro })
            for (var x = 0; x < mapa.Largura; x += 7)
                for (var y = 0; y < mapa.Altura; y += 5)
                    if (mapa[x, y] == t && mapa.EhCaminhavel(x, y)) throw new Exception($"biomas: {t} deveria bloquear");

        // o que já existia continua: rio, ponte, estrada, minas, cidades alcançáveis
        var tem = new Dictionary<TipoDeCelula, int>();
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] is TipoDeCelula.Agua or TipoDeCelula.Ponte or TipoDeCelula.Estrada or TipoDeCelula.Mina or TipoDeCelula.Pedra)
                    tem[mapa[x, y]] = tem.GetValueOrDefault(mapa[x, y]) + 1;
        if (tem.GetValueOrDefault(TipoDeCelula.Agua) < 2000 || tem.GetValueOrDefault(TipoDeCelula.Ponte) < 4 || tem.GetValueOrDefault(TipoDeCelula.Estrada) < 500 || mundo.Minas == 0) throw new Exception("biomas: rio, ponte, estrada ou mina sumiram");

        // as criaturas existem e estão no chão do seu bioma (depois de milhares de ciclos)
        var escorpioes = mundo.Monstros[0].Where(m => m.Especie == Especie.Escorpiao).ToList();
        var aranhas = mundo.Monstros[0].Where(m => m.Especie == Especie.AranhaGigante).ToList();
        var esporos = mundo.Monstros[0].Where(m => m.Especie == Especie.Esporo).ToList();
        var ursos = mundo.Monstros[0].Where(m => m.Especie == Especie.UrsoPolar).ToList();
        if (escorpioes.Count < 4 || aranhas.Count < 4 || esporos.Count < 4 || ursos.Count < 3) throw new Exception($"biomas: poucas criaturas (escorpiões {escorpioes.Count}, aranhas {aranhas.Count}, esporos {esporos.Count}, ursos {ursos.Count})");
        foreach (var (lista, bioma) in new[] { (escorpioes, Bioma.Deserto), (aranhas, Bioma.Selva), (esporos, Bioma.Cogumelos), (ursos, Bioma.Tundra) })
            if (lista.Any(m => !Mundo.ChaoDoBioma(bioma, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception($"biomas: uma criatura saiu do bioma {bioma}");

        // saque e crônica: abatendo uma série de bichos, a notícia aparece e o tesouro cresce
        var gente = mundo.Habitantes.First(h => !h.Crianca && h.Id % 4 != 0);
        var (andarAntes, posAntes, nivelAntes, vidaAntes, cargaAntes) = (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida, gente.Carga);
        foreach (var (especie, bioma, frase) in new[] { (Especie.Escorpiao, Bioma.Deserto, "abate um escorpião do deserto no deserto"), (Especie.AranhaGigante, Bioma.Selva, "abate uma aranha gigante na selva"), (Especie.Esporo, Bioma.Cogumelos, "abate um esporo-monstro no campo de cogumelos"), (Especie.UrsoPolar, Bioma.Tundra, "abate um urso polar na tundra"), (Especie.Devorador, Bioma.Corrompido, "abate um devorador nas terras corrompidas") })
        {
            var onde = Enumerable.Range(0, mapa.Largura).SelectMany(x => Enumerable.Range(0, mapa.Altura).Select(y => new Posicao(x, y)))
                .First(p => Mundo.ChaoDoBioma(bioma, mapa[p.X, p.Y]) && mapa.EhCaminhavel(p));
            var tesouroAntes = mundo.Tesouro;
            var noticiou = false;
            for (var k = 0; k < 12 && !noticiou; k++)
            {
                var bicho = Monstro.Criar(especie, onde, 1);
                mundo.Monstros[0].Add(bicho);
                gente.Andar = 0; gente.Posicao = onde; gente.Nivel = 30; gente.Vida = 100000;
                for (var i = 0; i < 20 && mundo.Monstros[0].Contains(bicho); i++) mundo.MatarParaTeste(gente, bicho);
                if (mundo.Monstros[0].Contains(bicho)) throw new Exception($"biomas: {especie} não morreu");
                noticiou = mundo.Cronica.Any(l => l.Contains(frase));
            }
            if (!noticiou) throw new Exception($"biomas: a crônica não contou o abate ({frase})");
            if (mundo.Tesouro <= tesouroAntes) throw new Exception($"biomas: {especie} não deixou saque");
        }
        (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida, gente.Carga) = (andarAntes, posAntes, nivelAntes, Math.Min(vidaAntes, gente.VidaMaxima), cargaAntes);

        // excursão: quem sai rumo ao tesouro chega, saqueia (com crônica) e volta pra casa
        var chegou = false;
        mundo.EncherBausDeBiomaParaTeste();
        var baus = mundo.TesourosDeBioma.Where(p => mapa[p.X, p.Y] == TipoDeCelula.Bau && vila.Distancia(Alvo.Subir, p) != Andar.SemCaminho && vila.Distancia(Alvo.Tesouro, p) == 0).ToList();
        if (baus.Count < 6) throw new Exception($"biomas: só {baus.Count} baús de bioma de pé e alcançáveis");
        var alvo = baus[0];
        Posicao? ponto = null;
        for (var dx = -90; dx <= 90 && ponto is null; dx++)
            for (var dy = -60; dy <= 60 && ponto is null; dy++)
            {
                var q = new Posicao(alvo.X + dx, alvo.Y + dy);
                if (mapa.EhCaminhavel(q) && vila.Distancia(Alvo.Tesouro, q) is >= 30 and <= 60 && !mundo.Monstros[0].Any(m => Math.Abs(m.Posicao.X - q.X) + Math.Abs(m.Posicao.Y - q.Y) < 25)) ponto = q;
            }
        if (ponto is not { } partida) throw new Exception("biomas: sem ponto de partida pra excursão");
        var explorador = mundo.Habitantes.First(h => !h.Crianca && h.Id % 4 != 0 && h != gente);
        var antes = (explorador.Andar, explorador.Posicao, explorador.Oficio, explorador.Nivel);
        explorador.Oficio = Oficio.Explorador; explorador.Andar = 0; explorador.Posicao = partida; explorador.Nivel = 40; explorador.Vida = 100000;
        (explorador.Fome, explorador.Carga, explorador.Voltando, explorador.Treino, explorador.Folga, explorador.Expedicao, explorador.NaExcursao) = (0, 0, false, 0, 0, false, true);
        var cronicaAntes = mundo.Cronica.Count(l => l.Contains("saqueia"));
        for (var i = 0; i < 900 && !chegou; i++)
        {
            mundo.Avancar();
            chegou = mundo.Cronica.Count(l => l.Contains("saqueia")) > cronicaAntes || explorador.Voltando && explorador.Carga >= 4;
        }
        if (!chegou) throw new Exception($"biomas: a excursão não chegou ao tesouro (em {explorador.Posicao}, {explorador.Acao}, fome {explorador.Fome:0})");
        explorador.Vida = Math.Min(explorador.Vida, explorador.VidaMaxima);
        (explorador.Andar, explorador.Posicao, explorador.Oficio, explorador.Nivel) = antes;
        explorador.NaExcursao = false; explorador.Voltando = true;

        // save ida e volta, e save sem o campo dos baús de bioma
        var dados = mundo.Salvar();
        var de = Mundo.Carregar(dados, 9);
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("biomas: o save não volta igual");
        if (de.Monstros[0].Count(m => m.Especie == Especie.Escorpiao) != mundo.Monstros[0].Count(m => m.Especie == Especie.Escorpiao)) throw new Exception("biomas: os escorpiões não voltaram do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("TesourosDeBioma");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 10);
        for (var i = 0; i < 200; i++) velho.Avancar();
        Console.WriteLine($"biomas ok · duna {cont[TipoDeCelula.Duna]} cacto {cont[TipoDeCelula.Cacto]} oásis {cont[TipoDeCelula.Oasis]} · mata densa {cont[TipoDeCelula.MataDensa]} cipó {cont[TipoDeCelula.Cipo]} lama {cont[TipoDeCelula.Lama]} · micélio {cont[TipoDeCelula.Micelio]} cogumelo {cont[TipoDeCelula.CogumeloGigante]} · tundra {cont[TipoDeCelula.Tundra]} pinheiro {cont[TipoDeCelula.Pinheiro]} · escorpiões {escorpioes.Count} aranhas {aranhas.Count} esporos {esporos.Count} ursos {ursos.Count} dentro do bioma · {baus.Count} baús · excursão chegou e saqueou · save ida e volta e sem o campo novo");
    }

    /// <summary>
    /// Terras corrompidas e sagradas: células no lugar certo, criaturas dentro do bioma, altar, espalhamento devagar e com teto
    /// (sem tocar rio, estrada, vila e cidades), devorador que limpa o chão ao cair, unicórnio que cura e não apanha, e save.
    /// </summary>
    private static void ProvarTerrasVivas(Mundo mundo)
    {
        var vila = mundo.Andares[0];
        var mapa = vila.Mapa;
        var cont = new Dictionary<TipoDeCelula, int>();
        var perto = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var c = mapa[x, y];
                if (c < TipoDeCelula.TerraCorrompida) continue;
                cont[c] = cont.GetValueOrDefault(c) + 1;
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1 || mundo.Cidades.Any(k => ((x - k.X) / 38.0) * ((x - k.X) / 38.0) + ((y - k.Y) / 27.0) * ((y - k.Y) / 27.0) < 1)) perto++;
            }
        foreach (var (tipo, minimo) in new[] { (TipoDeCelula.TerraCorrompida, 2000), (TipoDeCelula.ArvoreRetorcida, 200), (TipoDeCelula.Espinhos, 50), (TipoDeCelula.ChaoSagrado, 2000), (TipoDeCelula.CristalSagrado, 20), (TipoDeCelula.FlorBrilhante, 200) })
            if (cont.GetValueOrDefault(tipo) < minimo) throw new Exception($"terras vivas: {tipo} tem {cont.GetValueOrDefault(tipo)} células (mínimo {minimo})");
        if (perto > 0) throw new Exception($"terras vivas: {perto} células em cima da vila ou de cidades");
        foreach (var t in new[] { TipoDeCelula.ArvoreRetorcida, TipoDeCelula.Espinhos, TipoDeCelula.CristalSagrado })
            for (var x = 0; x < mapa.Largura; x += 3)
                for (var y = 0; y < mapa.Altura; y += 3)
                    if (mapa[x, y] == t && mapa.EhCaminhavel(x, y)) throw new Exception($"terras vivas: {t} deveria bloquear");

        // o altar das terras sagradas existe, cercado de chão sagrado
        var altares = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Altar && Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[x + 1, y]) && Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[x - 1, y]))
                    altares++;
        if (altares < 1) throw new Exception("terras vivas: sem altar nas terras sagradas");

        // as criaturas existem e estão no chão do seu bioma
        var devoradores = mundo.Monstros[0].Where(m => m.Especie == Especie.Devorador).ToList();
        var unicornios = mundo.Monstros[0].Where(m => m.Especie == Especie.Unicornio).ToList();
        if (devoradores.Count < 3 || unicornios.Count < 2) throw new Exception($"terras vivas: poucas criaturas (devoradores {devoradores.Count}, unicórnios {unicornios.Count})");
        if (devoradores.Any(m => !Mundo.ChaoDoBioma(Bioma.Corrompido, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um devorador saiu das terras corrompidas");
        if (unicornios.Any(m => !Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um unicórnio saiu das terras sagradas");

        int Doentes() { var n = 0; foreach (var c in mapa.Celulas) if (c is TipoDeCelula.TerraCorrompida or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos) n++; return n; }
        int Preservados() { var n = 0; foreach (var c in mapa.Celulas) if (c is TipoDeCelula.Agua or TipoDeCelula.Ponte or TipoDeCelula.Estrada or TipoDeCelula.Mina or TipoDeCelula.Casa or TipoDeCelula.Duna or TipoDeCelula.MataDensa) n++; return n; }

        // devagar: num dia a corrupção ganha poucas células (no máximo uma a cada 40 ciclos)
        var antesDoDia = Doentes();
        for (var i = 0; i < 400; i++) mundo.Avancar();
        if (Doentes() - antesDoDia > 11) throw new Exception($"terras vivas: a corrupção correu ({Doentes() - antesDoDia} células em 400 ciclos)");

        // uma tentativa muda no máximo uma célula, e só uma célula natural colada na corrupção
        var antes = (Celulas: (TipoDeCelula[])mapa.Celulas.Clone(), Doentes: Doentes(), Preservados: Preservados(), Espalhada: mundo.CorrupcaoEspalhada);
        if (!mundo.EspalharCorrupcao(4000)) throw new Exception("terras vivas: a corrupção não conseguiu se espalhar");
        var mudou = Enumerable.Range(0, mapa.Celulas.Length).Where(i => mapa.Celulas[i] != antes.Celulas[i]).ToList();
        if (mudou.Count != 1 || Doentes() != antes.Doentes + 1 || mundo.CorrupcaoEspalhada != antes.Espalhada + 1) throw new Exception($"terras vivas: o espalhamento mudou {mudou.Count} células");

        // com teto: martelando o espalhamento a área para de crescer, e rio, estrada, casas e outros biomas ficam como estão
        var antesDoTeto = Doentes();
        var tomadas = 0;
        for (var i = 0; i < 3000 && mundo.EspalharCorrupcao(4000); i++) tomadas++;
        if (tomadas > 1500 || mundo.CorrupcaoEspalhada > 1500 || Doentes() - antesDoTeto != tomadas) throw new Exception($"terras vivas: o teto falhou ({tomadas} células tomadas, contador {mundo.CorrupcaoEspalhada})");
        if (mundo.EspalharCorrupcao(4000)) throw new Exception("terras vivas: a corrupção passou do teto");
        if (Preservados() != antes.Preservados) throw new Exception("terras vivas: a corrupção comeu rio, estrada, casa ou outro bioma");
        for (var x = 0; x < mapa.Largura; x += 2)
            for (var y = 0; y < mapa.Altura; y += 2)
            {
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1 && mapa[x, y] is TipoDeCelula.TerraCorrompida or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos) throw new Exception("terras vivas: a corrupção chegou na vila");
            }

        // o devorador que cai limpa o chão em volta e devolve folga ao teto
        var doente = Enumerable.Range(0, mapa.Largura).SelectMany(x => Enumerable.Range(0, mapa.Altura).Select(y => new Posicao(x, y)))
            .First(p => mapa[p.X, p.Y] == TipoDeCelula.TerraCorrompida && mapa.EhCaminhavel(p) && mapa[p.X + 1, p.Y] == TipoDeCelula.TerraCorrompida);
        var gente = mundo.Habitantes.First(h => !h.Crianca);
        var (andar0, pos0, nivel0, vida0) = (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida);
        var antesDaLimpeza = (Doentes(), mundo.CorrupcaoEspalhada);
        var bicho = Monstro.Criar(Especie.Devorador, doente, 1);
        mundo.Monstros[0].Add(bicho);
        gente.Andar = 0; gente.Posicao = doente; gente.Nivel = 30; gente.Vida = 100000;
        for (var i = 0; i < 20 && mundo.Monstros[0].Contains(bicho); i++) mundo.MatarParaTeste(gente, bicho);
        if (mundo.Monstros[0].Contains(bicho)) throw new Exception("terras vivas: o devorador não morreu");
        if (Doentes() >= antesDaLimpeza.Item1 || mundo.CorrupcaoEspalhada > antesDaLimpeza.Item2) throw new Exception("terras vivas: o devorador não limpou o chão");

        // o unicórnio cura quem passa perto e não leva golpe de ninguém
        var u = unicornios[0];
        gente.Andar = 0; gente.Posicao = u.Posicao; gente.Vida = 1;
        u.Alerta = 0;
        if (!mundo.Abencoar(u, gente) || gente.Vida != gente.VidaMaxima) throw new Exception("terras vivas: o unicórnio não curou");
        if (mundo.Abencoar(u, gente)) throw new Exception("terras vivas: o unicórnio abençoou duas vezes seguidas");
        mundo.IndexarMonstros();
        if (mundo.MonstroAoLado(gente) is { Especie: Especie.Unicornio }) throw new Exception("terras vivas: a gente luta com o unicórnio");
        (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida) = (andar0, pos0, nivel0, Math.Min(vida0, gente.VidaMaxima));
        for (var i = 0; i < 200; i++) mundo.Avancar();
        if (mundo.Monstros[0].Where(m => m.Especie == Especie.Unicornio).Any(m => !Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um unicórnio saiu do chão sagrado");
        if (mundo.Monstros[0].Where(m => m.Especie == Especie.Devorador).Any(m => !Mundo.ChaoDoBioma(Bioma.Corrompido, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um devorador saiu do chão corrompido");

        // save ida e volta, e save antigo sem o contador
        var dados = mundo.Salvar();
        var de = Mundo.Carregar(dados, 11);
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("terras vivas: o save não volta igual");
        if (de.CorrupcaoEspalhada != mundo.CorrupcaoEspalhada || de.Monstros[0].Count(m => m.Especie == Especie.Unicornio) != mundo.Monstros[0].Count(m => m.Especie == Especie.Unicornio))
            throw new Exception("terras vivas: a corrupção ou os unicórnios não voltaram do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("CorrupcaoEspalhada");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 12);
        for (var i = 0; i < 100; i++) velho.Avancar();
        Console.WriteLine($"terras vivas ok · corrompido {cont[TipoDeCelula.TerraCorrompida]} retorcida {cont[TipoDeCelula.ArvoreRetorcida]} espinhos {cont[TipoDeCelula.Espinhos]} · sagrado {cont[TipoDeCelula.ChaoSagrado]} cristal {cont[TipoDeCelula.CristalSagrado]} flor {cont[TipoDeCelula.FlorBrilhante]} · {altares} altar · devoradores {devoradores.Count} unicórnios {unicornios.Count} dentro do bioma · espalhou {tomadas + 1} células até o teto · devorador limpa o chão · unicórnio cura · save ida e volta");
    }

    /// <summary>Economia do tesouro: o gasto automático respeita a reserva mínima, o tesouro cresce e a vila ainda forja e festeja.</summary>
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

    /// <summary>Magos sombrios: levantam zumbis fracos, o saque vale mais, há limites, a queda do mago derruba os zumbis e o save guarda tudo.</summary>
    private static void ProvarMagos(Mundo m)
    {
        const int A = 1;
        var andar = m.Andares[A];
        var livres = new List<Posicao>();
        for (var dx = -4; dx <= 4; dx++)
            for (var dy = -4; dy <= 4; dy++)
                if (Math.Abs(dx) + Math.Abs(dy) <= 4 && andar.Mapa.EhCaminhavel(andar.Chegada + new Posicao(dx, dy))) livres.Add(andar.Chegada + new Posicao(dx, dy));
        if (livres.Count < 4) throw new Exception("magos: sem chão pra testar");
        var h = m.Habitantes.First(x => !x.Crianca);
        var (andarAntes, posAntes, cargaAntes) = (h.Andar, h.Posicao, h.Carga);
        h.Andar = A; h.Posicao = livres[0];
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        Monstro Zumbis1(Monstro mago, int quantos) { for (var i = 0; i < quantos; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[i % livres.Count], 1)); m.LevantarZumbis(); } return mago; }

        // 1. levantamento e fraqueza (metade da vida e do dano)
        var mago = m.AcrescentarMagoParaTeste(A, livres[0]);
        var orc = Monstro.Criar(Especie.Orc, livres[1], 1);
        m.DeixarCorpoParaTeste(A, orc);
        m.LevantarZumbis();
        var zumbi = m.Monstros[A].FirstOrDefault(z => z.EhZumbi) ?? throw new Exception("magos: o mago não levantou o orc morto");
        if (zumbi.MagoId != mago.Id || mago.Id == 0 || zumbi.Original != Especie.Orc) throw new Exception("magos: o zumbi não está ligado ao mago");
        if (zumbi.Vida != orc.VidaMaxima / 2 || zumbi.Forca != orc.Forca / 2) throw new Exception($"magos: o zumbi devia ter metade ({zumbi.Vida}/{zumbi.Forca} contra {orc.VidaMaxima}/{orc.Forca})");
        if (!m.Cronica.Any(c => c.Contains("levanta") && c.Contains("zumbi"))) throw new Exception("magos: o levantamento não foi pra crônica");

        var vidaDoZumbi = zumbi.Vida;
        // 2. saque do zumbi vale mais ou igual ao do vivo
        var vivo = Monstro.Criar(Especie.Orc, livres[2], 1);
        m.Monstros[A].Add(vivo);
        h.Carga = 0; var t0 = m.Tesouro;
        m.MatarParaTeste(h, vivo);
        var valorVivo = h.Carga * 5 + (m.Tesouro - t0);
        h.Carga = 0; t0 = m.Tesouro;
        m.MatarParaTeste(h, zumbi);
        var valorZumbi = h.Carga * 5 + (m.Tesouro - t0);
        if (valorZumbi < valorVivo || m.Tesouro <= t0) throw new Exception($"magos: o saque do zumbi ({valorZumbi}) não vale o do vivo ({valorVivo})");
        if (m.Monstros[A].Any(z => z.EhZumbi)) throw new Exception("magos: o zumbi morto continua de pé");

        // 3. limite por mago
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        mago = m.AcrescentarMagoParaTeste(A, livres[0]);
        Zumbis1(mago, 12);
        var seus = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == mago.Id);
        if (seus != Mundo.ZumbisPorMago) throw new Exception($"magos: um mago devia ter {Mundo.ZumbisPorMago} zumbis, tem {seus}");

        // 4. limite no mundo: muitos magos, nunca passa do teto
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        for (var i = 0; i < 10; i++) m.AcrescentarMagoParaTeste(A, livres[i % livres.Count]);
        for (var i = 0; i < 50; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Goblin, livres[i % livres.Count], 1)); if (i % 5 == 4) for (var k = 0; k < 5; k++) m.LevantarZumbis(); }
        if (m.ZumbisVivos != Mundo.ZumbisNoMundo) throw new Exception($"magos: o teto de zumbis no mundo devia ser {Mundo.ZumbisNoMundo}, está em {m.ZumbisVivos}");

        // 5. a queda do mago derruba só os zumbis dele; zumbi de mago morto sem alarde também some
        m.Monstros[A].Clear(); m.LimparCorposParaTeste(); m.LevantarZumbis();
        var primeiro = m.AcrescentarMagoParaTeste(A, livres[0]);
        var segundo = m.AcrescentarMagoParaTeste(A, livres[1]);
        m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[2], 1));
        m.LevantarZumbis(); // levanta pro primeiro
        for (var i = 0; i < 2; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[2], 1)); m.LevantarZumbis(); }
        var doPrimeiro = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == primeiro.Id);
        var doSegundo = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == segundo.Id);
        if (doPrimeiro + doSegundo != 3 || doPrimeiro == 0) throw new Exception($"magos: esperava 3 zumbis, achei {doPrimeiro + doSegundo}");
        var derrubados = m.MagosDerrubados;
        m.MatarParaTeste(h, primeiro);
        if (m.Monstros[A].Any(z => z.EhZumbi && z.MagoId == primeiro.Id)) throw new Exception("magos: os zumbis não desabaram com o mago");
        if (m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == segundo.Id) != doSegundo) throw new Exception("magos: a queda de um mago derrubou zumbi de outro");
        if (m.MagosDerrubados != derrubados + 1 || !m.Cronica.Any(c => c.Contains(h.NomeCompleto + " derruba um mago sombrio"))) throw new Exception("magos: a crônica não diz quem derrubou o mago");
        segundo.Vida = 0; // morreu de outro jeito
        m.LevantarZumbis();
        if (m.Monstros[A].Any(z => z.EhZumbi && z.MagoId == segundo.Id)) throw new Exception("magos: zumbi de mago morto ficou de pé");

        // 6. a invasão traz mago
        var veio = false;
        for (var i = 0; i < 8 && !veio; i++) veio = m.InvasaoTrazMagoParaTeste();
        if (!veio) throw new Exception("magos: a invasão não trouxe mago");

        // 7. save ida e volta com zumbis, e save antigo sem os campos novos
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        var terceiro = m.AcrescentarMagoParaTeste(A, livres[0]);
        for (var i = 0; i < 2; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Troll, livres[1], 1.5)); m.LevantarZumbis(); }
        var antes = m.Monstros[A].Where(z => z.EhZumbi).Select(z => (z.Vida, z.Forca, z.Original, z.MagoId)).ToList();
        if (antes.Count != 2) throw new Exception("magos: faltou zumbi pro teste do save");
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (!de.Monstros[A].Where(z => z.EhZumbi).Select(z => (z.Vida, z.Forca, z.Original, z.MagoId)).SequenceEqual(antes)) throw new Exception("magos: os zumbis não voltaram do save");
        de.LevantarZumbis();
        if (de.Monstros[A].Count(z => z.EhZumbi) != 2) throw new Exception("magos: o zumbi carregado perdeu o mago");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("magos: o save com zumbis não volta igual");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("MagosDerrubados"); no.Remove("ZumbisLevantados");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 6);
        if (velho.MagosDerrubados != 0 || velho.ZumbisLevantados != 0) throw new Exception("magos: o save antigo trouxe contagem");
        for (var i = 0; i < 300; i++) velho.Avancar();

        m.Monstros[A].Clear();
        (h.Andar, h.Posicao, h.Carga) = (andarAntes, posAntes, cargaAntes);
        Console.WriteLine($"magos ok · zumbi com {vidaDoZumbi} de vida (orc vivo {orc.VidaMaxima}) · saque {valorZumbi} contra {valorVivo} · limites {Mundo.ZumbisPorMago} por mago e {Mundo.ZumbisNoMundo} no mundo · a queda do mago derruba os zumbis · invasão traz mago · save ida e volta");
    }

    /// <summary>Lobos em matilha: existem bandos, o alfa liga os membros, a queda do alfa dispersa e um save sem bandos os refaz.</summary>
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

    /// <summary>Casamentos, rivalidades e linhagens.</summary>
    private static void ProvarFamilias(Mundo m)
    {
        var xp = m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000);
        var casou = false; var brigou = false;
        for (var i = 0; i < 300 && !(casou && brigou); i++)
        {
            m.CuidarDasFamiliasParaTeste();
            casou |= m.Cronica.Any(c => c.Contains("se casaram"));
            brigou |= m.Cronica.Any(c => c.Contains("são rivais"));
        }
        if (!casou) throw new Exception("família: ninguém se casou");
        if (!brigou) throw new Exception("família: nenhuma rivalidade");
        foreach (var h in m.Habitantes.Where(h => h.ConjugeId != 0))
            if (m.Parente(h.ConjugeId) is not { } c || c.ConjugeId != h.Id || c.Feminino == h.Feminino) throw new Exception("família: casamento sem volta");
        foreach (var h in m.Habitantes.Where(h => h.RivalId != 0))
            if (m.Parente(h.RivalId) is not { } r || r.RivalId != h.Id || r.Id == h.ConjugeId) throw new Exception("família: rivalidade sem volta");
        // o efeito só vale para rival que está na vila: põe os rivais na vila e dá alguns dias para a experiência subir
        foreach (var r in m.Habitantes.Where(h => h.RivalId != 0)) { r.Andar = 0; r.Expedicao = false; if (r.Vida <= 0) r.Vida = 1; }
        xp = m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000);
        for (var i = 0; i < 5; i++) m.CuidarDasFamiliasParaTeste();
        if (m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000) <= xp) throw new Exception("família: a rivalidade não teve efeito");

        var (mae, pai, filho) = m.CasarEDarFilho();
        if (filho.MaeId != mae.Id || filho.PaiId != pai.Id) throw new Exception("família: filho sem pais");
        var viva = m.Habitantes.Count(h => h.ConjugeId != 0);
        m.Habitantes.Remove(pai);
        m.CuidarDasFamiliasParaTeste();
        if (mae.ConjugeId != 0 && mae.ConjugeId == pai.Id) throw new Exception("família: viúva continua casada");
        Console.WriteLine($"famílias ok · {viva} pessoas casadas · {m.Habitantes.Count(h => h.RivalId != 0)} rivais");
    }

    /// <summary>Resumo por dia: limitado, vai no save e save antigo (sem o campo) carrega.</summary>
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

    /// <summary>Festas das quatro estações (efeito mensurável, crônica, save) e as pesquisas.</summary>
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

    /// <summary>Bichos de caça: existem, são abatidos e um save sem eles (formato antigo) ainda carrega.</summary>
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

    /// <summary>Bichos do pântano: existem, mordem quem chega perto, morrem pra quem revida e um save sem eles ainda carrega.</summary>
    /// <summary>Guerras entre vizinhas (paz, apoio, ficar de fora) e as três missões do mapa.</summary>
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

    private static void ProvarPantano(Mundo mundo)
    {
        if (mundo.Pantanos == 0) { Console.WriteLine("pântano: mundo sem brejo, pulei"); return; }
        if (!mundo.Brejeiros.Any(b => b.Tipo == BichoDoBrejo.Sapo) || !mundo.Brejeiros.Any(b => b.Tipo == BichoDoBrejo.Jacare)) throw new Exception("pântano: faltam sapos ou jacarés");
        var alvo = mundo.Brejeiros.First(b => b.Tipo == BichoDoBrejo.Jacare); // o jacaré aguenta mais de uma rodada: a mordida é certa
        var vitima = mundo.Habitantes.First(h => !h.Crianca && h.Vida > 0);
        var (andarAntes, posAntes, vidaAntes, nivelAntes, tesouroAntes) = (vitima.Andar, vitima.Posicao, vitima.Vida, vitima.Nivel, mundo.Tesouro);
        vitima.Expedicao = false; vitima.Voltando = false;
        alvo.Vida = 200; // dura várias rodadas: a mordida é certa
        var armaAntes = vitima.Arma; vitima.Arma = 0; // sem arma boa o jacaré não morre na primeira rodada, e a mordida é certa
        vitima.Andar = 0; vitima.Posicao = alvo.Posicao; vitima.Nivel = 20; vitima.Vida = 100000;
        var abatidosAntes = mundo.BrejeirosAbatidos;
        for (var i = 0; i < 200 && mundo.Brejeiros.Contains(alvo); i++) { vitima.Posicao = alvo.Posicao; mundo.Avancar(); } // a vítima passeia: segura ela junto do bicho
        if (mundo.BrejeirosAbatidos == abatidosAntes) throw new Exception($"pântano: ninguém abateu o bicho (vítima: {vitima.Acao}, expedição {vitima.Expedicao}, em {vitima.Posicao} / bicho em {alvo.Posicao})");
        // (quem matou o bicho é quem fica com Voltando: se foi outro morador por perto, a vítima pode não ter sido mordida)
        if (vitima.Voltando && vitima.Vida >= 100000) throw new Exception($"pântano: o bicho não mordeu (vida {vitima.Vida}/{vitima.VidaMaxima}, nível {vitima.Nivel}, abatidos +{mundo.BrejeirosAbatidos - abatidosAntes}, andar {vitima.Andar}, perto do bicho {mundo.Habitantes.Count(h => h.Andar == 0 && Math.Abs(h.Posicao.X - alvo.Posicao.X) + Math.Abs(h.Posicao.Y - alvo.Posicao.Y) <= 1)})");
        vitima.Andar = andarAntes; vitima.Posicao = posAntes; vitima.Nivel = nivelAntes; vitima.Arma = armaAntes; vitima.Vida = Math.Min(vidaAntes, vitima.VidaMaxima);
        Console.WriteLine($"pântano ok · sapos {mundo.Brejeiros.Count(b => b.Tipo == BichoDoBrejo.Sapo)} jacarés {mundo.Brejeiros.Count(b => b.Tipo == BichoDoBrejo.Jacare)} · abatidos {mundo.BrejeirosAbatidos}");

        var antigo = System.Text.Json.Nodes.JsonNode.Parse(mundo.Salvar())!.AsObject();
        antigo.Remove("Brejeiros");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 3);
        velho.Avancar();
        if (velho.Brejeiros.Count == 0) throw new Exception("pântano: save antigo não ganhou bichos");
    }

    /// <summary>Píer e barco: constrói numa margem, e pescadores passam a pescar de barco.</summary>
    private static void ProvarBarcos(Mundo mundo)
    {
        var antes = mundo.Pieres;
        if (antes < 4)
        {
            if (mundo.MargemParaPier() is not { } margem) throw new Exception("barcos: nenhuma margem serve pra um píer");
            mundo.InvocarPoder("madeira");
            mundo.ConstruirEm("pier", margem);
            if (mundo.Pieres != antes + 1) throw new Exception("barcos: o píer não foi construído");
        }
        var cais = mundo.Andares[0].Mapa;
        if (!Enumerable.Range(0, cais.Largura).Any(x => Enumerable.Range(0, cais.Altura).Any(y => cais[x, y] == TipoDeCelula.Barco))) throw new Exception("barcos: não há barco no mapa");

        var elegiveis = mundo.Habitantes.Where(x => !x.Crianca && x.Andar == 0 && !x.Expedicao && x.Id % 100 < 34).Take(8).Select(x => x.Id).ToList();
        mundo.MudarOficioDoGrupo(elegiveis, Oficio.Pescador);
        var pescou = false;
        for (var i = 0; i < 3000 && !pescou; i++)
        {
            mundo.Avancar();
            pescou = mundo.Habitantes.Any(x => elegiveis.Contains(x.Id) && x.Acao == "pescando de barco");
        }
        if (!pescou)
        {
            var quadro = string.Join(" | ", mundo.Habitantes.Where(x => elegiveis.Contains(x.Id)).Select(x => $"{x.Acao} em {x.Posicao} andar {x.Andar} oficio {x.Oficio} voltando {x.Voltando} treino {x.Treino} pier {mundo.Andares[0].Distancia(Alvo.Pier, x.Posicao)} peixe {mundo.Andares[0].Distancia(Alvo.Peixe, x.Posicao)}"));
            throw new Exception($"barcos: ninguém chegou a pescar de barco (píeres {mundo.Pieres}, eleitos {elegiveis.Count}, comida {mundo.Comida}, dia {mundo.Dia}): {quadro}");
        }
        Console.WriteLine($"barcos ok · {mundo.Pieres} píeres");
    }

    /// <summary>Gruta gelada: andares, células novas, bichos e chefe próprios, expedição até o fundo, e save antigo sem ela.</summary>
    private static void ProvarGelo(Mundo mundo)
    {
        var andares = mundo.Andares.Where(a => a.Masmorra == Mundo.MasmorraDoGelo).ToList();
        if (andares.Count != 3 || andares[0].Nome != "D1" || andares[2].Nome != "D3") throw new Exception("gelo: faltam os andares D1 a D3");
        if (!mundo.GeloAlcancavel()) throw new Exception("gelo: a boca da gruta não é alcançável da praça");
        if (mundo.Andares[0].Mapa[mundo.BocaDoGelo!.Value.X, mundo.BocaDoGelo.Value.Y] != TipoDeCelula.EntradaMasmorra) throw new Exception("gelo: sem entrada na vila");

        int Contar(Mausmorras.Nucleo.Mapa.MapaDaMasmorra m, TipoDeCelula t) => Enumerable.Range(0, m.Largura).Sum(x => Enumerable.Range(0, m.Altura).Count(y => m[x, y] == t));
        var d1 = andares[0].Mapa;
        if (Contar(d1, TipoDeCelula.Gelo) < 500 || Contar(d1, TipoDeCelula.Neve) < 20 || Contar(d1, TipoDeCelula.Geleira) < 200) throw new Exception("gelo: o visual da gruta não foi aplicado");
        if (d1.EhCaminhavel(Enumerable.Range(0, d1.Largura).SelectMany(x => Enumerable.Range(0, d1.Altura).Select(y => new Posicao(x, y))).First(p => d1[p.X, p.Y] == TipoDeCelula.Geleira))) throw new Exception("gelo: geleira deveria bloquear");

        var bichos = andares.SelectMany(a => mundo.Monstros[a.Indice]).ToList();
        if (!bichos.Any(m => m.Especie == Especie.Morcego) || !bichos.Any(m => m.Especie == Especie.LoboGelado) || !bichos.Any(m => m.Especie == Especie.Yeti)) throw new Exception("gelo: faltam bichos próprios");
        if (mundo.Monstros[andares[2].Indice].Count(m => m.Especie == Especie.Colosso) > 1) throw new Exception("gelo: mais de um Colosso no fundo"); // pode ter caído numa expedição antes: outro se forma com o tempo
        if (mundo.Monstros.Where((_, n) => mundo.Andares[n].Masmorra != Mundo.MasmorraDoGelo).Any(l => l.Any(m => m.Especie is Especie.Morcego or Especie.Yeti or Especie.Colosso))) throw new Exception("gelo: bicho do gelo fora da gruta");

        // expedição escolhida pelo jogador marcha até o fundo da gruta
        foreach (var h in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { h.Nivel = 40; h.Vida = h.VidaMaxima; }
        foreach (var h in mundo.Habitantes.Where(x => x.Expedicao).ToList()) { h.Expedicao = false; h.Voltando = true; }
        mundo.MandarExpedicao(andares[2].Indice);
        var chegou = false;
        for (var i = 0; i < 12000 && !chegou; i++)
        {
            mundo.Avancar();
            // um evento ou uma invasão pode ter desfeito a expedição no meio do caminho: cura os fortes e manda de novo
            if (i % 600 == 599 && !mundo.Habitantes.Any(x => x.Expedicao))
            {
                foreach (var h in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { h.Nivel = Math.Max(h.Nivel, 40); h.Vida = h.VidaMaxima; h.Voltando = false; }
                mundo.MandarExpedicao(andares[2].Indice);
            }
            chegou = mundo.Habitantes.Any(x => x.Expedicao && x.Andar == andares[2].Indice);
        }
        if (!chegou) throw new Exception("gelo: a expedição não chegou ao fundo da gruta");
        mundo.ChamarDeVolta();

        // save antigo: sem a gruta, ela é aberta ao carregar
        var base0 = new Mundo(7);
        var no = System.Text.Json.Nodes.JsonNode.Parse(base0.Salvar())!;
        var lista = no["Andares"]!.AsArray();
        var boca = base0.BocaDoGelo!.Value;
        foreach (var chave in new[] { "Andares", "Monstros", "Acampamentos" })
            for (var k = 0; k < 6; k++) no[chave]!.AsArray().RemoveAt(no[chave]!.AsArray().Count - 1);
        var descidas = lista[0]!["Descidas"]!.AsArray();
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == boca.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == boca.Y) descidas.RemoveAt(k);
        var bocaLava = base0.BocaDaLava!.Value; // o vulcão também sai (os 3 últimos andares a mais)
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == bocaLava.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == bocaLava.Y) descidas.RemoveAt(k);
        var celulas = Convert.FromBase64String(lista[0]!["Celulas"]!.GetValue<string>());
        celulas[bocaLava.Y * Mundo.LarguraPadrao + bocaLava.X] = (byte)TipoDeCelula.Grama;
        celulas[boca.Y * Mundo.LarguraPadrao + boca.X] = (byte)TipoDeCelula.Grama;
        lista[0]!["Celulas"] = Convert.ToBase64String(celulas);
        if (Contar(base0.Andares.First(a => a.Masmorra == Mundo.MasmorraDoGelo).Mapa, TipoDeCelula.Cogumelo) != 0) throw new Exception("gelo: cogumelo na gruta nova");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 3);
        if (velho.Andares.Count(a => a.Masmorra == Mundo.MasmorraDoGelo) != 3) throw new Exception("gelo: save antigo não ganhou a gruta");
        if (!velho.GeloAlcancavel()) throw new Exception("gelo: save antigo ficou com a gruta inalcançável");
        if (velho.Monstros.Count != velho.Andares.Count) throw new Exception("gelo: save antigo com monstros desalinhados");
        for (var i = 0; i < 200; i++) velho.Avancar();
        // e a gruta sobrevive ao ciclo de salvar e carregar
        var de = Mundo.Carregar(velho.Salvar(), 4);
        if (de.Andares.Count != velho.Andares.Count || !de.Salvar().AsSpan().SequenceEqual(velho.Salvar())) throw new Exception("gelo: o save com a gruta não volta igual");
        Console.WriteLine($"gelo ok · boca em {mundo.BocaDoGelo} · {bichos.Count} bichos · expedição chegou ao fundo · save antigo ganhou a gruta");
    }

    /// <summary>O Vulcão (Masmorra E): andares, células de lava, bichos, chefe, dano da lava, expedição e save antigo.</summary>
    private static void ProvarLava(Mundo mundo)
    {
        var andares = mundo.Andares.Where(a => a.Masmorra == Mundo.MasmorraDaLava).ToList();
        if (andares.Count != 3 || andares[0].Nome != "E1" || andares[2].Nome != "E3") throw new Exception("lava: faltam os andares E1 a E3");
        if (!mundo.LavaAlcancavel()) throw new Exception("lava: a boca do vulcão não é alcançável da praça");
        if (mundo.Andares[0].Mapa[mundo.BocaDaLava!.Value.X, mundo.BocaDaLava.Value.Y] != TipoDeCelula.EntradaMasmorra) throw new Exception("lava: sem entrada na vila");
        if (mundo.BocaDaLava == mundo.BocaDoGelo) throw new Exception("lava: a boca é a mesma do gelo");

        int Contar(Mausmorras.Nucleo.Mapa.MapaDaMasmorra m, TipoDeCelula t) => Enumerable.Range(0, m.Largura).Sum(x => Enumerable.Range(0, m.Altura).Count(y => m[x, y] == t));
        var e1 = andares[0].Mapa;
        if (Contar(e1, TipoDeCelula.Cinzas) < 500 || Contar(e1, TipoDeCelula.Lava) < 8 || Contar(e1, TipoDeCelula.Basalto) < 200) throw new Exception("lava: o visual do vulcão não foi aplicado");
        var todas = Enumerable.Range(0, e1.Largura).SelectMany(x => Enumerable.Range(0, e1.Altura).Select(y => new Posicao(x, y))).ToList();
        if (e1.EhCaminhavel(todas.First(p => e1[p.X, p.Y] == TipoDeCelula.Basalto))) throw new Exception("lava: basalto deveria bloquear");
        var poca = todas.First(p => e1[p.X, p.Y] == TipoDeCelula.Lava);
        if (!e1.EhCaminhavel(poca)) throw new Exception("lava: lava deveria ser pisável (e queimar)");

        // quem pisa na lava se fere
        var h = mundo.Habitantes.First(x => !x.Crianca);
        var vida = h.Vida;
        mundo.QueimarNaLava(h);
        if (h.Vida >= vida || h.Ferimento != "na lava") throw new Exception("lava: pisar na lava não feriu");
        h.Vida = h.VidaMaxima;

        var bichos = andares.SelectMany(a => mundo.Monstros[a.Indice]).ToList();
        if (!bichos.Any(m => m.Especie == Especie.Diabrete) || !bichos.Any(m => m.Especie == Especie.Salamandra) || !bichos.Any(m => m.Especie == Especie.Golem)) throw new Exception("lava: faltam bichos próprios");
        if (mundo.Monstros[andares[2].Indice].Count(m => m.Especie == Especie.Tita) != 1) throw new Exception("lava: o Titã não está no fundo");
        if (mundo.Monstros.Where((_, n) => mundo.Andares[n].Masmorra != Mundo.MasmorraDaLava).Any(l => l.Any(m => m.Especie is Especie.Diabrete or Especie.Salamandra or Especie.Golem or Especie.Tita))) throw new Exception("lava: bicho do vulcão fora dele");

        // expedição escolhida pelo jogador marcha até o fundo do vulcão
        foreach (var g in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { g.Nivel = 40; g.Vida = g.VidaMaxima; g.Voltando = false; g.Expedicao = false; g.Fome = 0; g.Carga = 0; g.Andar = 0; g.Posicao = mundo.Andares[0].Chegada; } // descansadas, na praça (a prova do gelo as deixou voltando e com fome)
        foreach (var g in mundo.Habitantes.Where(x => x.Expedicao).ToList()) { g.Expedicao = false; g.Voltando = true; }
        mundo.MandarExpedicao(andares[2].Indice);
        if (!mundo.Habitantes.Any(x => x.Expedicao && x.AndarDaExpedicao == andares[2].Indice)) throw new Exception("lava: a expedição contra o Titã não saiu");
        var chegou = false;
        for (var i = 0; i < 8000 && !chegou; i++)
        {
            // a lava e os bichos desgastam: o teste é do caminho, então a tropa é mantida inteira e alimentada no meio da marcha
            if (i % 5 == 0)
                foreach (var x in mundo.Habitantes.Where(x => x.Expedicao)) { x.Vida = x.VidaMaxima; x.Fome = 0; x.Carga = 0; }
            mundo.Avancar();
            chegou = mundo.Habitantes.Any(x => x.Expedicao && x.Andar == andares[2].Indice);
        }
        if (!chegou) throw new Exception("lava: a expedição não chegou ao fundo do vulcão (em expedição: " + mundo.Habitantes.Count(x => x.Expedicao) + ", andares " + string.Join(",", mundo.Habitantes.Where(x => x.Expedicao).Select(x => x.Andar).Distinct()) + ", chefe no fundo " + andares[2].TemChefe + ", crônica: " + string.Join(" | ", mundo.Cronica.Reverse().Take(4)) + ")");
        mundo.ChamarDeVolta();

        // save antigo: sem o vulcão (os 3 últimos andares), ele é aberto ao carregar
        var base0 = new Mundo(7);
        var no = System.Text.Json.Nodes.JsonNode.Parse(base0.Salvar())!;
        var lista = no["Andares"]!.AsArray();
        var boca = base0.BocaDaLava!.Value;
        foreach (var chave in new[] { "Andares", "Monstros", "Acampamentos" })
            for (var k = 0; k < 3; k++) no[chave]!.AsArray().RemoveAt(no[chave]!.AsArray().Count - 1);
        var descidas = lista[0]!["Descidas"]!.AsArray();
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == boca.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == boca.Y) descidas.RemoveAt(k);
        var celulas = Convert.FromBase64String(lista[0]!["Celulas"]!.GetValue<string>());
        celulas[boca.Y * Mundo.LarguraPadrao + boca.X] = (byte)TipoDeCelula.Grama;
        lista[0]!["Celulas"] = Convert.ToBase64String(celulas);
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 3);
        if (velho.Andares.Count(a => a.Masmorra == Mundo.MasmorraDaLava) != 3) throw new Exception("lava: save antigo não ganhou o vulcão");
        if (!velho.LavaAlcancavel() || !velho.GeloAlcancavel()) throw new Exception("lava: save antigo ficou com uma boca inalcançável");
        if (velho.Monstros.Count != velho.Andares.Count) throw new Exception("lava: save antigo com monstros desalinhados");
        for (var i = 0; i < 200; i++) velho.Avancar();
        var de = Mundo.Carregar(velho.Salvar(), 4);
        if (de.Andares.Count != velho.Andares.Count || !de.Salvar().AsSpan().SequenceEqual(velho.Salvar())) throw new Exception("lava: o save com o vulcão não volta igual");
        Console.WriteLine($"lava ok · boca em {mundo.BocaDaLava} · {bichos.Count} bichos · expedição chegou ao fundo · save antigo ganhou o vulcão");
    }

    /// <summary>Bardos cantam, feitos viram balada, escritores fecham livros, prestígio sobe, save ida e volta e save antigo.</summary>
    private static void ProvarLetras(Mundo m)
    {
        var gente = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && !h.Expedicao && h.Vida > 0).ToList();
        var bardos = gente.Skip(0).Take(3).Select(h => h.Id).ToList();
        var escritores = gente.Skip(3).Take(2).Select(h => h.Id).ToList();
        m.MudarOficioDoGrupo(bardos, Oficio.Bardo);
        m.MudarOficioDoGrupo(escritores, Oficio.Escritor);
        m.ErguerBibliotecaParaTeste();

        // 1. o bardo canta
        var cantou = false;
        for (var i = 0; i < 1500 && !cantou; i++)
        {
            m.Avancar();
            cantou = m.Cantigas > 0 && m.Habitantes.Any(h => bardos.Contains(h.Id) && h.Acao.StartsWith("cantando"));
        }
        if (!cantou) throw new Exception("letras: nenhum bardo cantou");

        // 2. um feito, achado pela vila (chefe a mais), vira balada; cada tentativa começa num dia novo (as baladas têm limite por dia)
        Habitante heroi = null!;
        var composta = false;
        for (var tentativa = 0; tentativa < 4 && !composta; tentativa++)
        {
            while (m.Ciclo % Mundo.CiclosPorDia != 1) m.Avancar();
            // as invasões podem ter levado os bardos: chama reforços (ao menos um bardo vivo precisa existir pra compor)
            var reforco = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && h.Vida > 0 && h.Oficio != Oficio.Bardo && h.Oficio != Oficio.Escritor).Skip(5).Take(3).Select(h => h.Id).ToList();
            m.MudarOficioDoGrupo(reforco, Oficio.Bardo);
            heroi = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && h.Vida > 0 && h.Oficio is not (Oficio.Bardo or Oficio.Escritor) && !m.FeitosDe(h.Id).Any(f => f.Contains("derrubou um chefe"))).Skip(5).First();
            heroi.Nivel = Math.Max(heroi.Nivel, 12);
            for (var i = 0; i < 31; i++) m.Avancar(); // deixa a vila registrar o nível do herói
            if (!m.Habitantes.Contains(heroi) || heroi.Vida <= 0) continue;
            var baladas = m.Baladas;
            heroi.Chefes++;
            for (var i = 0; i < 31; i++) m.Avancar();
            composta = m.Habitantes.Contains(heroi) && m.FeitosDe(heroi.Id).Any(f => f.Contains("derrubou um chefe")) && m.Baladas > baladas && m.Cronica.Any(c => c.Contains("compõe a balada"));
        }
        if (!composta) throw new Exception($"letras: o feito não gerou balada (bardos vivos {m.Habitantes.Count(h => h.Oficio == Oficio.Bardo)}, baladas {m.Baladas})");

        // criança e nível baixo não ganham feito; e o limite de oito por herói
        var baixo = m.Habitantes.First(h => !h.Crianca && h.Id != heroi.Id && !bardos.Contains(h.Id)); var nivelBaixo = baixo.Nivel; baixo.Nivel = 2;
        if (m.RegistrarFeitoParaTeste(baixo, "feito de teste")) throw new Exception("letras: nível baixo ganhou feito");
        baixo.Nivel = nivelBaixo;
        for (var k = 0; k < 12; k++) m.RegistrarFeitoParaTeste(heroi, "façanha " + k);
        if (m.FeitosDe(heroi.Id).Count != 8) throw new Exception("letras: o herói deveria guardar só 8 feitos, tem " + m.FeitosDe(heroi.Id).Count);

        // 3. o escritor escreve a página e termina o livro
        var livros = m.Livros;
        for (var i = 0; i < 6000 && m.Livros == livros; i++) m.Avancar();
        if (m.Livros == livros) throw new Exception("letras: nenhum livro foi terminado");
        if (!m.Cronica.Any(c => c.Contains("terminou o livro de"))) throw new Exception("letras: o livro não foi pra crônica");
        var comPagina = m.Habitantes.FirstOrDefault(h => m.PaginaDe(h) is not null) ?? throw new Exception("letras: ninguém ganhou página");
        var pagina = m.PaginaDe(comPagina)!;
        if (!pagina.Contains("Feitos:") || !pagina.Contains("Família:") || !pagina.Contains("Inimigos:")) throw new Exception("letras: página incompleta");

        // 4. com livros, o prestígio sobe e viajantes chegam
        var prestigio = m.Prestigio;
        m.AcrescentarLivrosParaTeste(6);
        if (m.Prestigio <= prestigio && prestigio < 5) throw new Exception("letras: o prestígio não subiu com os livros"); // 5 é o teto: um mundo que já escreveu 15 livros não sobe mais
        var chegaram = m.ChegarViajantesParaTeste();
        if (chegaram == 0 && m.Habitantes.Count < Math.Min(m.LimiteDePopulacao, 360)) throw new Exception("letras: o prestígio não atraiu ninguém");

        // 5. save ida e volta (só heróis vivos de nível >= 5, até 8 feitos) e save antigo sem os campos
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (de.Livros != m.Livros || de.Prestigio != m.Prestigio) throw new Exception("letras: os livros não voltaram do save");
        if (!de.FeitosDe(heroi.Id).SequenceEqual(m.FeitosDe(heroi.Id))) throw new Exception("letras: os feitos não voltaram do save");
        if (de.PaginaDe(comPagina) != m.PaginaDe(comPagina)) throw new Exception("letras: a página não voltou do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        if (no["Feitos"]!.AsObject().Any(e => e.Value!.AsArray().Count > 8)) throw new Exception("letras: o save guardou mais de 8 feitos");
        foreach (var chave in new[] { "Feitos", "Livros", "LivrosDe" }) no.Remove(chave);
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 6);
        if (velho.Livros != 0 || velho.Prestigio != 0 || velho.FeitosDe(heroi.Id).Count != 0) throw new Exception("letras: o save antigo trouxe livros");
        for (var i = 0; i < 700; i++) velho.Avancar();
        Console.WriteLine($"letras ok · {m.Cantigas} cantigas · {m.Baladas} baladas · {m.Livros} livros · prestígio {m.Prestigio} · +{chegaram} viajantes · save antigo carrega");
    }

    /// <summary>Fogo: acende, espalha, a água e a pedra seguram, gente se fere e foge, chuva apaga, casa vira escombro e é refeita, árvore rebrota, save ida e volta.</summary>
    /// <summary>Luta dinâmica: empurrão (lava, parede, chefe), investida, esquiva, recuo, e o mundo segue estável com e sem elas.</summary>
    private static void ProvarLuta(Mundo mundo)
    {
        var m = new Mundo(21);
        var mapa = m.Andares[0].Mapa;
        const int OX = 60, OY = 60;
        for (var x = OX; x < OX + 30; x++) for (var y = OY; y < OY + 14; y++) mapa[x, y] = TipoDeCelula.Grama;
        foreach (var antigo in m.Monstros[0].Where(k => k.Posicao.X >= OX - 5 && k.Posicao.X < OX + 35 && k.Posicao.Y >= OY - 5 && k.Posicao.Y < OY + 20).ToList()) m.Monstros[0].Remove(antigo);

        var gente = m.Habitantes.Where(h => !h.Crianca).Take(2).ToList();
        var g = gente[0]; var leve = gente[1];
        g.Oficio = Oficio.Guerreira; g.Andar = 0; g.Expedicao = false; g.Nivel = 5; g.Armadura = 0; g.Vida = g.VidaMaxima;
        leve.Oficio = Oficio.Coletor; leve.Andar = 0; leve.Expedicao = false; leve.Armadura = 0; leve.Vida = leve.VidaMaxima;
        Monstro Criar(Especie e, int x, int y) { var k = Monstro.Criar(e, new Posicao(x, y), 1.0, invasor: true); m.Monstros[0].Add(k); return k; }
        void Limpar(int x0, int x1, int y) { for (var x = x0; x <= x1; x++) mapa[x, y] = TipoDeCelula.Grama; }

        // empurrão na lava: o inimigo cai nela e leva dano extra; a crônica anota
        var y0 = OY + 2;
        Limpar(OX, OX + 20, y0); mapa[OX + 7, y0] = TipoDeCelula.Lava; mapa[OX + 8, y0] = TipoDeCelula.Lava;
        g.Posicao = new Posicao(OX + 5, y0);
        var orc = Criar(Especie.Troll, OX + 6, y0);
        var vida = orc.Vida;
        if (!m.Empurrar(g, orc)) throw new Exception("luta: o empurrão não aconteceu");
        if (orc.Posicao != new Posicao(OX + 7, y0)) throw new Exception("luta: o inimigo não caiu na lava");
        if (orc.Vida >= vida && m.Monstros[0].Contains(orc)) throw new Exception("luta: a lava não machucou");
        if (m.EmpurroesNoPerigo != 1 || !m.Cronica.Any(c => c.Contains("na lava"))) throw new Exception("luta: empurrão na lava sem contagem ou sem crônica");
        if (!m.Efeitos.Any(e => e.Tipo == Mundo.EfeitoChama && e.X == OX + 7)) throw new Exception("luta: sem clarão na lava");

        // quem é de fogo não se queima
        var sal = Criar(Especie.Salamandra, OX + 6, y0);
        var antesSal = m.EmpurroesNoPerigo;
        m.Empurrar(g, sal);
        if (m.EmpurroesNoPerigo != antesSal) throw new Exception("luta: salamandra queimou na lava");

        // parede: o inimigo bate e fica onde está
        var y1 = OY + 4;
        Limpar(OX, OX + 20, y1); mapa[OX + 7, y1] = TipoDeCelula.Parede;
        g.Posicao = new Posicao(OX + 5, y1);
        var goblin = Criar(Especie.Orc, OX + 6, y1);
        vida = goblin.Vida;
        m.Empurrar(g, goblin);
        if (goblin.Posicao != new Posicao(OX + 6, y1) || goblin.Vida >= vida && m.Monstros[0].Contains(goblin)) throw new Exception("luta: parede não segurou ou não machucou");
        if (!m.Efeitos.Any(e => e.Tipo == Mundo.EfeitoBatida)) throw new Exception("luta: sem efeito de batida");

        // chão aberto: desloca uma ou duas casas; chefe grande não sai do lugar
        var y2 = OY + 6;
        Limpar(OX, OX + 20, y2);
        g.Posicao = new Posicao(OX + 5, y2);
        var rato = Criar(Especie.Orc, OX + 6, y2);
        rato.Vida = 100000;
        m.Empurrar(g, rato);
        if (rato.Posicao.X is not (OX + 7 or OX + 8) || rato.Posicao.Y != y2) throw new Exception("luta: empurrão em chão aberto errou");
        var gigante = Criar(Especie.Gigante, OX + 10, y2);
        g.Posicao = new Posicao(OX + 9, y2);
        if (m.Empurrar(g, gigante) || gigante.Posicao != new Posicao(OX + 10, y2)) throw new Exception("luta: chefe foi empurrado");

        // investida: a duas casas ou três, em linha, a guerreira chega e bate mais forte
        var y3 = OY + 8;
        Limpar(OX, OX + 20, y3);
        g.Posicao = new Posicao(OX + 2, y3); g.Vida = g.VidaMaxima; g.Recarga = 0;
        var alvo = Criar(Especie.Orc, OX + 5, y3);
        alvo.Vida = 100000;
        if (!m.AvancarNaLuta(g, m.Andares[0]) || m.Investidas != 1 || g.Posicao != new Posicao(OX + 4, y3) || alvo.Vida >= 100000) throw new Exception("luta: a investida não aconteceu");
        g.Posicao = new Posicao(OX + 2, y3);
        m.AvancarNaLuta(g, m.Andares[0]);
        if (m.Investidas != 1) throw new Exception("luta: a investida não tem pausa");

        // esquiva: quem é leve desvia mais que a guerreira, e nunca pula pra lava
        int Desvios(Habitante h)
        {
            var algoz = Criar(Especie.Orc, OX + 11, OY + 11);
            var certos = 0;
            for (var i = 0; i < 2500; i++)
            {
                h.Posicao = new Posicao(OX + 10, OY + 11); h.Andar = 0;
                if (m.TentarEsquivar(algoz, h)) { certos++; if (Math.Abs(h.Posicao.X - (OX + 10)) + Math.Abs(h.Posicao.Y - (OY + 11)) != 1) throw new Exception("luta: esquiva foi longe demais"); }
            }
            m.Monstros[0].Remove(algoz);
            return certos;
        }
        for (var x = OX; x < OX + 20; x++) mapa[x, OY + 11] = mapa[x, OY + 10] = mapa[x, OY + 12] = TipoDeCelula.Grama;
        int dLeve = Desvios(leve), dGuer = Desvios(g);
        if (dLeve < 100 || dLeve <= dGuer) throw new Exception($"luta: a esquiva não favorece o leve ({dLeve} contra {dGuer})");
        foreach (var l in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) mapa[OX + 10 + l.Item1, OY + 11 + l.Item2] = TipoDeCelula.Lava;
        leve.Posicao = new Posicao(OX + 10, OY + 11);
        for (var i = 0; i < 500; i++) if (m.TentarEsquivar(Monstro.Criar(Especie.Goblin, new Posicao(OX + 11, OY + 11), 1), leve)) throw new Exception("luta: esquivou pra dentro da lava");
        for (var x = OX; x < OX + 20; x++) mapa[x, OY + 11] = mapa[x, OY + 10] = mapa[x, OY + 12] = TipoDeCelula.Grama;

        // recuo: com a vida baixa, ela se afasta e vai embora
        var inimigo = Criar(Especie.Orc, OX + 11, OY + 11);
        inimigo.Vida = 100000;
        for (var i = 0; i < 80 && m.Recuos == 0; i++)
        {
            g.Posicao = new Posicao(OX + 10, OY + 11); g.Vida = 3; g.Voltando = false; inimigo.Posicao = new Posicao(OX + 11, OY + 11);
            m.ForcarLutaParaTeste(g, inimigo);
        }
        if (m.Recuos == 0 || Math.Abs(g.Posicao.X - inimigo.Posicao.X) + Math.Abs(g.Posicao.Y - inimigo.Posicao.Y) < 2 || !g.Voltando) throw new Exception("luta: não recuou com a vida baixa");

        // o mundo segue estável: mesma semente com e sem as ações; a vila não pode ficar pior
        const int CiclosDeComparacao = 4800;
        var com = new Mundo(5); var sem = new Mundo(5) { LutaDinamica = false };
        for (var i = 0; i < CiclosDeComparacao; i++) { com.Avancar(); sem.Avancar(); }
        if (com.Investidas + com.Avancos == 0 || com.Esquivas == 0) throw new Exception($"luta: as ações não aconteceram no mundo (investidas {com.Investidas}, avanços {com.Avancos}, esquivas {com.Esquivas})");
        if (sem.Investidas + sem.Esquivas + sem.Empurroes + sem.Recuos + sem.Avancos != 0) throw new Exception("luta: desligada, ainda agiu");
        if (com.Habitantes.Count < sem.Habitantes.Count * 0.85 - 3) throw new Exception($"luta: a vila encolheu ({com.Habitantes.Count} contra {sem.Habitantes.Count})");
        if (com.Mortes > sem.Mortes * 1.25 + 10) throw new Exception($"luta: morre gente demais ({com.Mortes} contra {sem.Mortes})");
        if (com.Abates < sem.Abates * 0.8 - 5) throw new Exception($"luta: abate pouco ({com.Abates} contra {sem.Abates})");
        if (com.Efeitos.Count > 60) throw new Exception("luta: lista de efeitos sem limite");
        Console.WriteLine($"luta ok · empurrão na lava, na parede, chefe firme, investida, esquiva ({dLeve} leve contra {dGuer} guerreira em 2500), recuo · mundo com/sem: " +
            $"{com.Habitantes.Count}/{sem.Habitantes.Count} vivos, {com.Mortes}/{sem.Mortes} mortes, {com.Abates}/{sem.Abates} abates, {com.ChefesAbatidos}/{sem.ChefesAbatidos} chefes · " +
            $"investidas {com.Investidas}, avanços {com.Avancos}, esquivas {com.Esquivas}, empurrões {com.Empurroes} ({com.EmpurroesNoPerigo} no perigo), recuos {com.Recuos}");
    }

    private static void ProvarFogo()
    {
        var m = new Mundo(11);
        var mapa = m.Andares[0].Mapa;
        int Contar(int ox, int oy, int lado, params TipoDeCelula[] tipos) =>
            Enumerable.Range(ox, lado).Sum(x => Enumerable.Range(oy, lado).Count(y => tipos.Contains(mapa[x, y])));
        void Pintar(int ox, int oy, int lado, TipoDeCelula t) { for (var x = ox; x < ox + lado; x++) for (var y = oy; y < oy + lado; y++) mapa[x, y] = t; }
        const int OX = 100, OY = 100, L = 40;
        m.ForcarClima(0);

        // mata densa com casas, uma poça e uma pedra: o fogo tem de pegar, avançar e deixar casas em escombros
        var ok = false;
        int queimadas = 0, escombros = 0;
        for (var tentativa = 0; tentativa < 400 && !ok; tentativa++)
        {
            Pintar(OX, OY, L, TipoDeCelula.Arvore);
            for (var x = OX + 2; x < OX + L - 3; x += 6) for (var y = OY + 2; y < OY + L - 3; y += 6) for (var i = 0; i < 2; i++) for (var j = 0; j < 2; j++) mapa[x + i, y + j] = TipoDeCelula.Casa;
            mapa[OX + 20, OY + 20] = TipoDeCelula.Agua; mapa[OX + 21, OY + 20] = TipoDeCelula.Pedra;
            mapa[OX + 19, OY + 20] = TipoDeCelula.Estrada; mapa[OX + 20, OY + 21] = TipoDeCelula.Terra;
            if (!m.AcenderFogo(new Posicao(OX + 19, OY + 19), "Um raio cai")) throw new Exception("fogo: não acendeu na árvore");
            for (var passo = 0; passo < 600 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
            if (m.CelulasEmChamas != 0 || Contar(OX, OY, L, TipoDeCelula.Fogo) != 0) throw new Exception("fogo: o incêndio não acabou sozinho");
            if (mapa[OX + 20, OY + 20] != TipoDeCelula.Agua || mapa[OX + 21, OY + 20] != TipoDeCelula.Pedra || mapa[OX + 19, OY + 20] != TipoDeCelula.Estrada || mapa[OX + 20, OY + 21] != TipoDeCelula.Terra)
                throw new Exception("fogo: água, pedra, estrada ou terra pegaram fogo");
            queimadas = Contar(OX, OY, L, TipoDeCelula.Queimado);
            escombros = Contar(OX, OY, L, TipoDeCelula.Entulho);
            ok = queimadas >= 25 && escombros >= 1;
        }
        if (!ok) throw new Exception($"fogo: o incêndio nunca se espalhou (queimadas {queimadas}, escombros {escombros})");
        if (!m.Cronica.Any(l => l.Contains("incêndio na mata")) || !m.Cronica.Any(l => l.Contains("O incêndio acabou e destruiu"))) throw new Exception("fogo: a crônica não contou o incêndio");

        // casas queimadas são refeitas pela vila, com madeira, e as árvores rebrotam com os dias
        var casasPerdidas = escombros;
        var casasAntes = Contar(OX, OY, L, TipoDeCelula.Casa);
        m.Habitantes.ForEach(h => h.Posicao = m.Andares[0].Chegada);
        m.DarMadeira(5000);
        for (var i = 0; i < 400 && Contar(OX, OY, L, TipoDeCelula.Entulho) > 0; i++) m.ReconstruirCasas();
        if (Contar(OX, OY, L, TipoDeCelula.Entulho) != 0 || Contar(OX, OY, L, TipoDeCelula.Casa) != casasAntes + casasPerdidas) throw new Exception("fogo: as casas queimadas não foram reconstruídas");
        if (!m.Cronica.Any(l => l.Contains("reconstrói as casas"))) throw new Exception("fogo: a crônica não contou a reconstrução");
        m.ForcarCiclo(m.Ciclo + 4 * Mundo.CiclosPorDia);
        m.RebrotarOQueQueimou();
        if (Contar(OX, OY, L, TipoDeCelula.Queimado, TipoDeCelula.Cinzas) != 0) throw new Exception("fogo: o que queimou não rebrotou");
        if (Contar(OX, OY, L, TipoDeCelula.Arvore) < queimadas) throw new Exception("fogo: faltam árvores depois do rebrote");

        // quem está no fogo se fere e sai de lá
        const int GX = 200, GY = 100;
        Pintar(GX, GY, 7, TipoDeCelula.Grama);
        var pessoa = m.Habitantes.First(x => !x.Crianca);
        var centro = new Posicao(GX + 3, GY + 3);
        pessoa.Andar = 0; pessoa.Posicao = centro; pessoa.Vida = pessoa.VidaMaxima;
        m.AcenderFogo(centro, "Uma tocha cai");
        m.PassoDoFogo();
        if (pessoa.Vida >= pessoa.VidaMaxima || pessoa.Ferimento != "no incêndio") throw new Exception("fogo: quem estava no fogo não se feriu");
        if (mapa[pessoa.Posicao.X, pessoa.Posicao.Y] == TipoDeCelula.Fogo) throw new Exception("fogo: quem estava no fogo ficou parado nele");
        for (var passo = 0; passo < 200 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
        pessoa.Posicao = m.Andares[0].Chegada; pessoa.Vida = pessoa.VidaMaxima;

        // chuva apaga o fogo e salva o que ainda não queimou
        const int RX = 300, RY = 100;
        Pintar(RX, RY, 12, TipoDeCelula.Grama);
        for (var x = RX; x < RX + 12; x += 3) m.AcenderFogo(new Posicao(x, RY + 5), "Um raio cai");
        if (m.CelulasEmChamas == 0) throw new Exception("fogo: nada acendeu na grama");
        m.ForcarClima(1);
        for (var passo = 0; passo < 40 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
        if (m.CelulasEmChamas != 0) throw new Exception("fogo: a chuva não apagou");
        m.ForcarClima(0);

        // um dragão cuspindo fogo acende a mata
        Pintar(GX, GY, 7, TipoDeCelula.Grama);
        var dragao = Monstro.Criar(Especie.Dragao, centro, 1);
        for (var i = 0; i < 80 && m.CelulasEmChamas == 0; i++) m.SoprarFogo(dragao, centro);
        if (m.CelulasEmChamas == 0) throw new Exception("fogo: o dragão não acendeu nada");
        for (var passo = 0; passo < 200 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();

        // save e carga com fogo no meio: a lista ativa volta do mapa
        Pintar(RX, RY, 12, TipoDeCelula.Grama);
        Pintar(OX, OY, 6, TipoDeCelula.Arvore);
        for (var x = OX; x < OX + 6; x++) m.AcenderFogo(new Posicao(x, OY + 2), "Um raio cai");
        var emChamas = m.CelulasEmChamas;
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (de.CelulasEmChamas != emChamas || emChamas == 0) throw new Exception($"fogo: o fogo não voltou do save ({de.CelulasEmChamas} de {emChamas})");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("fogo: o save com fogo não volta igual");
        for (var passo = 0; passo < 300 && de.CelulasEmChamas > 0; passo++) de.PassoDoFogo();
        if (de.CelulasEmChamas != 0) throw new Exception("fogo: o fogo carregado não acabou");
        for (var i = 0; i < 300; i++) de.Avancar();
        Console.WriteLine($"fogo ok · {queimadas} árvores e {casasPerdidas} pedaços de casa queimados · reconstrução, rebrote, chuva, dragão e save ida e volta");
    }

    /// <summary>
    /// Eventos do mundo: o portão (dia ímpar, intervalo, sem invasão nem festa, um por vez), a frequência baixa, e para cada evento:
    /// liga com aviso na crônica, as ondas chegam, o efeito se mede, termina com recompensa, a vila não fica mais fraca que sem ele
    /// e o save no meio do evento volta igual (e o save antigo, sem os campos, carrega).
    /// </summary>
    private static void ProvarEventos()
    {
        const long Manha = 12L * Mundo.CiclosPorDia; // dia 13, de manhã: ímpar e longe do dia da festa
        var m = new Mundo(31);
        m.ForcarCiclo(Manha);
        if (!m.PodeIniciarEvento()) throw new Exception("eventos: numa manhã livre o evento devia poder ligar");
        m.ForcarCiclo(13L * Mundo.CiclosPorDia);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou em dia par (noite de invasão)");
        m.ForcarCiclo(10L * Mundo.CiclosPorDia);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou na véspera do dia da festa");
        m.ForcarCiclo(Manha);
        var intruso = Monstro.Criar(Especie.Goblin, m.Andares[0].Chegada + new Posicao(5, 5), 1.0, invasor: true);
        m.Monstros[0].Add(intruso);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou com uma invasão em andamento");
        m.Monstros[0].Remove(intruso);
        var noFesta = System.Text.Json.Nodes.JsonNode.Parse(m.Salvar())!.AsObject();
        noFesta["FestaTipo"] = 0; noFesta["FestaAte"] = Manha + 2000;
        var emFesta = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(noFesta.ToJsonString()), 6);
        if (!emFesta.EmFesta || emFesta.PodeIniciarEvento()) throw new Exception("eventos: ligou durante a festa");
        m.IniciarEvento(Mundo.DiaDeVento);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: dois eventos ao mesmo tempo");
        m.ForcarCiclo(m.EventoAte);
        m.EncerrarEvento();
        var fim = m.Ciclo;
        for (var d = fim / Mundo.CiclosPorDia + 1; d < fim / Mundo.CiclosPorDia + 10; d++)
        {
            m.ForcarCiclo(d * Mundo.CiclosPorDia);
            if (m.PodeIniciarEvento()) throw new Exception("eventos: o intervalo mínimo de dias não foi respeitado");
        }
        var voltou = false;
        for (var d = fim / Mundo.CiclosPorDia + 10; d < fim / Mundo.CiclosPorDia + 16 && !voltou; d++)
        {
            m.ForcarCiclo(d * Mundo.CiclosPorDia);
            voltou = m.PodeIniciarEvento();
        }
        if (!voltou) throw new Exception("eventos: depois do intervalo o evento nunca pôde ligar de novo");

        // frequência: em 800 dias de manhãs sorteadas, raros e nunca colados
        var f = new Mundo(32);
        int vezes = 0, menorIntervalo = int.MaxValue; long ultimoInicio = -1;
        var porTipo = new int[4];
        for (var d = 8L; d < 808; d++)
        {
            f.ForcarCiclo(d * Mundo.CiclosPorDia);
            f.SortearEvento();
            if (!f.EventoAtivo) continue;
            if (f.Dia % 2 == 0) throw new Exception("eventos: o sorteio ligou em dia par");
            vezes++; porTipo[f.EventoTipo]++;
            if (ultimoInicio >= 0) menorIntervalo = (int)Math.Min(menorIntervalo, (f.Ciclo - ultimoInicio) / Mundo.CiclosPorDia);
            ultimoInicio = f.Ciclo;
            f.ForcarCiclo(f.EventoAte);
            f.EncerrarEvento();
        }
        if (vezes < 15 || vezes > 66 || menorIntervalo < Mundo.DiasEntreEventos || porTipo.Any(x => x == 0))
            throw new Exception($"eventos: frequência fora do esperado ({vezes} em 800 dias, menor intervalo {menorIntervalo}, por tipo {string.Join("/", porTipo)})");

        // saque da lua de sangue e da gosma: o mesmo abate rende mais com o evento ligado
        (int Tesouro, int Carga) Matar(Mundo w, Especie e)
        {
            var g = w.Habitantes.First(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Andar == 0);
            var k = Monstro.Criar(e, g.Posicao, 1.0, invasor: true);
            w.Monstros[0].Add(k);
            var (t0, c0) = (w.Tesouro, g.Carga);
            w.LutaDinamica = false;
            for (var i = 0; i < 300 && w.Monstros[0].Contains(k); i++) w.Lutar(g, k);
            w.LutaDinamica = true;
            if (w.Monstros[0].Contains(k)) throw new Exception("eventos: o monstro de teste não morreu");
            return (w.Tesouro - t0, g.Carga - c0);
        }
        var cedo = new Mundo(33); cedo.ForcarCiclo(Manha + 450);
        var semLua = Matar(cedo, Especie.Goblin);
        cedo.IniciarEvento(Mundo.LuaDeSangue);
        if (!cedo.LuaVermelha) throw new Exception("eventos: a lua não ficou vermelha à noite");
        var comLua = Matar(cedo, Especie.Goblin);
        if (comLua.Tesouro < semLua.Tesouro + 3 || comLua.Carga != semLua.Carga + 1) throw new Exception($"eventos: o saque da lua de sangue não é maior (sem {semLua}, com {comLua})");
        var lodo = new Mundo(34); lodo.ForcarCiclo(Manha);
        var semLodo = Matar(lodo, Especie.Gosma);
        lodo.IniciarEvento(Mundo.ChuvaDeLodo);
        var comLodo = Matar(lodo, Especie.Gosma);
        if (comLodo.Tesouro < semLodo.Tesouro + 5) throw new Exception("eventos: a gosma não rende saque na chuva de lodo");

        var resumo = new List<string>();
        for (var tipo = 0; tipo < 4; tipo++)
        {
            var nome = Mundo.NomesDosEventos[tipo];
            var basal = new Mundo(35); basal.ForcarCiclo(Manha);
            var w = new Mundo(35); w.ForcarCiclo(Manha);
            var gente0 = w.Habitantes.Count;
            w.IniciarEvento(tipo);
            var (inicio, ate) = (w.Ciclo, w.EventoAte);
            if (!w.EventoAtivo || w.NomeDoEvento != nome || ate <= inicio) throw new Exception($"eventos: {nome} não ligou");
            if (!w.Cronica.Any(c => c.Contains(nome.ToUpperInvariant()))) throw new Exception($"eventos: {nome} não avisou na crônica");
            if (w.PodeIniciarEvento()) throw new Exception("eventos: aceitou outro durante um evento");

            var ganhos = new List<int>();
            bool salvou = false, viuLuaVermelha = false, viuRei = false, matouRei = false;
            long passos = 0, passos0 = w.PassosDeFogoDados, ciclosMedidos = 0;
            (int Comida, int Madeira, int Tesouro) antesDoFim = default;
            var guardas = 0;
            while (w.EventoAtivo && guardas++ < 1000)
            {
                if (w.Ciclo == ate - 1) antesDoFim = (w.Comida, w.Madeira, w.Tesouro);
                var inv0 = w.Monstros[0].Count(k => k.Invasor);
                var onda0 = w.EventoOnda;
                w.Avancar();
                if (w.EventoOnda > onda0 && w.EventoAtivo) ganhos.Add(w.Monstros[0].Count(k => k.Invasor) - inv0);
                if (w.LuaVermelha) viuLuaVermelha = true;
                if (tipo == Mundo.ExercitoDeGoblins && w.EventoOnda == 4 && !matouRei && w.Monstros[0].FirstOrDefault(k => k.Especie == Especie.ReiGoblin) is { } rei)
                {
                    viuRei = rei.Lado == 2;
                    var g = w.Habitantes.First(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Andar == 0);
                    rei.Vida = 1; w.LutaDinamica = false;
                    for (var i = 0; i < 50 && w.Monstros[0].Contains(rei); i++) w.Lutar(g, rei);
                    w.LutaDinamica = true;
                    matouRei = !w.Monstros[0].Contains(rei);
                }
                // save no meio do evento: volta igual e continua de onde parou
                if (!salvou && (w.EventoOnda >= 1 || tipo == Mundo.DiaDeVento && w.Ciclo - inicio >= 300) && w.EventoAtivo)
                {
                    salvou = true;
                    passos += w.PassosDeFogoDados - passos0; ciclosMedidos += w.Ciclo - inicio;
                    var dados = w.Salvar();
                    var de = Mundo.Carregar(dados, 9);
                    if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception($"eventos: o save no meio de {nome} não volta igual");
                    if (de.EventoTipo != tipo || de.EventoOnda != w.EventoOnda || de.EventoAte != ate || de.EventoAbates != w.EventoAbates) throw new Exception($"eventos: {nome} voltou do save diferente");
                    w = de; passos0 = w.PassosDeFogoDados; inicio = w.Ciclo;
                }
            }
            if (w.EventoAtivo) throw new Exception($"eventos: {nome} nunca terminou");
            passos += w.PassosDeFogoDados - passos0; ciclosMedidos += w.Ciclo - inicio;
            if (!salvou) throw new Exception($"eventos: {nome} acabou sem passar pelo ponto do save");
            if (w.EventosFeitos != 1) throw new Exception($"eventos: {nome} não foi contado");
            var (dComida, dTesouro) = (w.Comida - antesDoFim.Comida, w.Tesouro - antesDoFim.Tesouro);

            switch (tipo)
            {
                case Mundo.LuaDeSangue:
                    if (!viuLuaVermelha) throw new Exception("eventos: a noite nunca ficou vermelha");
                    if (ganhos.Count != 3 || ganhos.Any(x => x < 3)) throw new Exception($"eventos: ondas da lua de sangue erradas ({string.Join(",", ganhos)})");
                    if (dTesouro < 80 || !w.Cronica.Any(c => c.Contains("lua vermelha se vai"))) throw new Exception($"eventos: lua de sangue sem recompensa ({dTesouro})");
                    break;
                case Mundo.ExercitoDeGoblins:
                    if (ganhos.Count != 4 || ganhos.Any(x => x < 3)) throw new Exception($"eventos: ondas do exército erradas ({string.Join(",", ganhos)})");
                    if (!viuRei || !matouRei || !w.Cronica.Any(c => c.Contains("derruba o REI GOBLIN"))) throw new Exception("eventos: o rei goblin não veio, não tinha 2x2 ou a crônica não contou a queda");
                    if (dTesouro < 250 || !w.Cronica.Any(c => c.Contains("foi vencido"))) throw new Exception($"eventos: exército vencido sem prêmio ({dTesouro})");
                    break;
                case Mundo.ChuvaDeLodo:
                    if (ganhos.Count < 6 || ganhos.Sum() < 10) throw new Exception($"eventos: poucas gosmas caíram ({string.Join(",", ganhos)})");
                    if (w.Monstros[0].Any(k => k.Especie == Especie.Gosma)) throw new Exception("eventos: sobraram gosmas depois da chuva");
                    if (dComida < 80 || !w.Cronica.Any(c => c.Contains("chuva de lodo passa"))) throw new Exception($"eventos: chuva de lodo sem recompensa ({dComida})");
                    break;
                default:
                    // o fogo anda a cada 3 ciclos (e não 5) e os barcos pescam mais
                    if (passos * 5 < ciclosMedidos * 3 / 2) throw new Exception($"eventos: o fogo não correu mais depressa no vento ({passos} passos em {ciclosMedidos} ciclos)");
                    if (dComida < 100 || !w.Cronica.Any(c => c.Contains("O vento amansa"))) throw new Exception($"eventos: dia de vento sem recompensa ({dComida})");
                    break;
            }
            if (tipo == Mundo.DiaDeVento)
            {
                w.IniciarEvento(Mundo.DiaDeVento);
                var (sorteio, ganho, passo) = (w.SorteioDoBarco, w.GanhoDoBarco, w.CiclosEntrePassosDoFogo);
                w.EncerrarEvento();
                if (sorteio >= w.SorteioDoBarco || ganho <= w.GanhoDoBarco || passo >= w.CiclosEntrePassosDoFogo) throw new Exception("eventos: o vento não acelerou os barcos e o fogo");
            }

            // a vila não fica mais fraca: mesma duração sem evento, quase a mesma gente
            while (basal.Ciclo < w.Ciclo) basal.Avancar();
            if (w.Habitantes.Count < gente0 * 85 / 100 || w.Habitantes.Count < basal.Habitantes.Count * 88 / 100)
                throw new Exception($"eventos: {nome} enfraqueceu a vila (gente {gente0} → {w.Habitantes.Count}, sem evento {basal.Habitantes.Count})");
            resumo.Add($"{nome} (ondas {string.Join("+", ganhos)}, gente {w.Habitantes.Count}/{basal.Habitantes.Count})");
        }

        // o rei que escapa: sem ele derrubado não há prêmio, só o aviso
        var fuga = new Mundo(36); fuga.ForcarCiclo(Manha);
        fuga.IniciarEvento(Mundo.ExercitoDeGoblins);
        fuga.ForcarCiclo(fuga.Ciclo + 560); fuga.Avancar();
        if (!fuga.Monstros[0].Any(k => k.Especie == Especie.ReiGoblin)) throw new Exception("eventos: o rei não apareceu na última onda");
        fuga.ForcarCiclo(fuga.EventoAte - 1);
        var cofre = fuga.Tesouro;
        fuga.Avancar();
        if (fuga.EventoAtivo || fuga.Tesouro > cofre + 100 || !fuga.Cronica.Any(c => c.Contains("o rei escapou"))) throw new Exception("eventos: rei vivo não devia dar o prêmio");

        // save antigo, sem os campos do evento, carrega sem evento
        var velho = System.Text.Json.Nodes.JsonNode.Parse(fuga.Salvar())!.AsObject();
        foreach (var campo in new[] { "EventoTipo", "EventoInicio", "EventoAte", "EventoOnda", "EventoAbates", "EventoUltimoFim", "EventoUltimoTipo", "EventosFeitos" }) velho.Remove(campo);
        var antigo = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(velho.ToJsonString()), 7);
        if (antigo.EventoAtivo || antigo.EventosFeitos != 0) throw new Exception("eventos: save antigo veio com evento");
        for (var i = 0; i < 50; i++) antigo.Avancar();
        Console.WriteLine($"eventos ok · {vezes} em 800 dias (menor intervalo {menorIntervalo} dias, por tipo {string.Join("/", porTipo)}) · {string.Join(" · ", resumo)} · save no meio e save antigo carregam");
    }

    /// <summary>Monstros grandes da mata: tamanho por espécie, corpo todo conta, anda sem travar, save compatível.</summary>
    private static void ProvarCorpos()
    {
        var m = new Mundo(31);
        var vila = m.Andares[0];
        var mapa = vila.Mapa;
        m.Cidades.Clear();
        m.ForcarClima(0);
        // um campo de grama longe da praça, pra os bichos da mata poderem andar à vontade
        const int C = 40;
        int OX = -1, OY = -1;
        for (var x = 20; x + C < mapa.Largura - 20 && OX < 0; x += 20)
            for (var y = 20; y + C < mapa.Altura - 20 && OX < 0; y += 20)
                if (Math.Abs(x - vila.Chegada.X) > 150 || Math.Abs(y - vila.Chegada.Y) > 100) { OX = x; OY = y; }
        if (OX < 0) throw new Exception("corpos: sem lugar longe da vila pro teste");
        for (var x = OX - 6; x < OX + C + 6; x++) for (var y = OY - 6; y < OY + C + 6; y++) mapa[x, y] = TipoDeCelula.Grama;
        var centro = new Posicao(OX + C / 2, OY + C / 2);
        foreach (var h in m.Habitantes) { h.Andar = 0; h.Posicao = vila.Chegada; }

        // 1) o tamanho segue a espécie e o corpo ocupa exatamente lado x lado células
        var esperado = new (Especie, int)[] { (Especie.Rato, 1), (Especie.Lobo, 1), (Especie.Orc, 1), (Especie.Troll, 2), (Especie.Ogro, 2), (Especie.Gigante, 3), (Especie.Wyvern, 3), (Especie.Dragao, 4) };
        foreach (var (especie, lado) in esperado)
        {
            var b = Monstro.Criar(especie, centro, 1);
            m.Encorpar(b, 0);
            var celulas = Enumerable.Range(centro.X - 6, 14).SelectMany(x => Enumerable.Range(centro.Y - 6, 14).Select(y => new Posicao(x, y))).Count(b.Ocupa);
            if (b.Lado != lado || celulas != lado * lado) throw new Exception($"corpos: {especie} devia ter {lado}x{lado} e ocupa {celulas} células (lado {b.Lado})");
            var dentro = Enumerable.Range(0, lado).SelectMany(dx => Enumerable.Range(0, lado).Select(dy => centro + new Posicao(dx, dy)));
            if (dentro.Any(p => b.DistanciaAte(p) != 0) || b.DistanciaAte(centro + new Posicao(lado + 2, 0)) != 3) throw new Exception($"corpos: distância ao corpo de {especie} errada");
        }
        var nasMasmorras = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(nasMasmorras, 1);
        if (nasMasmorras.Lado != 1) throw new Exception("corpos: monstro de masmorra não pode crescer");

        // 2) nunca fora do mapa nem em cima de parede: na borda do mapa e com uma pedra no meio do corpo
        var canto = Monstro.Criar(Especie.Gigante, new Posicao(mapa.Largura - 1, mapa.Altura - 1), 1);
        m.Encorpar(canto, 0);
        if (canto.Lado > 1 && !m.Cabe(vila, canto.Posicao, canto.Lado)) throw new Exception("corpos: gigante de canto ficou fora do mapa ou em parede");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Pedra;
        var torto = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(torto, 0);
        if (torto.Lado > 1 && !m.Cabe(vila, torto.Posicao, torto.Lado)) throw new Exception("corpos: gigante nasceu em cima de pedra");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Grama;

        // 3) acertar qualquer célula do corpo conta (e só o corpo e a volta dele)
        var g = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(g, 0);
        g.Vida = 100000;
        m.Monstros[0].Clear();
        m.Monstros[0].Add(g);
        var guerreira = m.Habitantes.First(h => !h.Crianca);
        guerreira.Andar = 0;
        var tocados = 0;
        for (var x = centro.X - 3; x <= centro.X + 5; x++)
            for (var y = centro.Y - 3; y <= centro.Y + 5; y++)
            {
                guerreira.Posicao = new Posicao(x, y);
                m.IndexarMonstros();
                var achou = m.MonstroAoLado(guerreira);
                var perto = g.DistanciaAte(guerreira.Posicao) <= 1;
                if (perto && achou != g) throw new Exception($"corpos: a célula {x},{y} do corpo (ou ao lado dele) não conta como alvo");
                if (!perto && achou is not null) throw new Exception($"corpos: a célula {x},{y} longe do corpo conta como alvo");
                if (perto) tocados++;
            }
        if (tocados != 21) throw new Exception($"corpos: o alcance do gigante cobre {tocados} células, devia cobrir 21 (3x3 e a volta)");
        // o golpe em qualquer célula tira vida e a morte tira o corpo todo do mapa
        foreach (var alvo in new[] { centro, centro + new Posicao(2, 2), centro + new Posicao(3, 1) })
        {
            guerreira.Posicao = alvo; m.IndexarMonstros();
            var antes = g.Vida;
            m.Lutar(guerreira, m.MonstroAoLado(guerreira)!);
            if (g.Vida >= antes) throw new Exception("corpos: o golpe numa célula do corpo não tirou vida");
        }
        g.Vida = 1; guerreira.Posicao = centro + new Posicao(2, 2); m.IndexarMonstros();
        m.Lutar(guerreira, m.MonstroAoLado(guerreira)!);
        m.IndexarMonstros();
        if (m.Monstros[0].Contains(g) || m.MonstroAoLado(guerreira) is not null) throw new Exception("corpos: o gigante morto continuou no mapa");

        // 4) ataca e persegue pela borda do corpo
        var ogro = Monstro.Criar(Especie.Ogro, centro, 1);
        m.Encorpar(ogro, 0);
        ogro.Vida = 100000;
        m.Monstros[0].Add(ogro);
        guerreira.Vida = 100000;
        guerreira.Posicao = centro + new Posicao(7, 1); // a 6 passos da borda do corpo 2x2
        var alcancou = false;
        for (var i = 0; i < 80 && !alcancou; i++) { m.MoverMonstros(0); alcancou = ogro.DistanciaAte(guerreira.Posicao) <= 1; }
        if (!alcancou) throw new Exception("corpos: o ogro não chegou até a presa");
        guerreira.Ferimento = "";
        for (var i = 0; i < 200 && guerreira.Vida == 100000; i++) m.MoverMonstros(0);
        if (guerreira.Vida == 100000) throw new Exception("corpos: o ogro encostado na presa nunca atacou");
        m.Monstros[0].Clear();

        // 5) anda sem travar: gigante e troll vagam muitos ciclos sempre inteiros em chão livre
        var vaga = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(vaga, 0);
        vaga.Vida = 100000;
        var troll = Monstro.Criar(Especie.Troll, centro + new Posicao(10, 10), 1);
        m.Encorpar(troll, 0);
        troll.Vida = 100000;
        m.Monstros[0].Add(vaga); m.Monstros[0].Add(troll);
        guerreira.Posicao = vila.Chegada;
        var lugares = new HashSet<Posicao>();
        for (var i = 0; i < 600; i++)
        {
            m.Avancar();
            foreach (var b in new[] { vaga, troll })
                if (m.Monstros[0].Contains(b) && b.Lado > 1 && !m.Cabe(vila, b.Posicao, b.Lado))
                    throw new Exception($"corpos: o corpo de {b.Especie} invadiu parede ou saiu do mapa em {b.Posicao.X},{b.Posicao.Y}");
            if (m.Monstros[0].Contains(vaga)) lugares.Add(vaga.Posicao);
        }
        if (!m.Monstros[0].Contains(vaga) || vaga.Lado != 3) throw new Exception("corpos: o gigante sumiu ou encolheu");
        if (lugares.Count < 8) throw new Exception($"corpos: o gigante quase não saiu do lugar ({lugares.Count} posições em 600 ciclos)");

        // 6) save: o corpo não vai no arquivo, volta pela espécie; save antigo (corpo torto) se acomoda
        m.Monstros[0].Clear();
        var salvo = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(salvo, 0);
        m.Monstros[0].Add(salvo);
        var dados = m.Salvar();
        if (System.Text.Encoding.UTF8.GetString(dados).Contains("\"Lado\"")) throw new Exception("corpos: o corpo foi parar no arquivo do save");
        var de = Mundo.Carregar(dados, 5);
        if (de.Monstros[0].Count(x => x.Especie == Especie.Gigante && x.Lado == 3) != 1) throw new Exception("corpos: o gigante não voltou 3x3 do save");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("corpos: o save com monstro grande não volta igual");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Pedra; // mundo mudou entre o save e a carga
        var de2 = Mundo.Carregar(m.Salvar(), 5);
        foreach (var b in de2.Monstros[0]) if (b.Lado > 1 && !de2.Cabe(de2.Andares[0], b.Posicao, b.Lado)) throw new Exception("corpos: monstro carregado em cima de parede");
        for (var i = 0; i < 200; i++) de2.Avancar();
        Console.WriteLine($"corpos ok · 2x2 ogro/troll, 3x3 gigante/wyvern, 4x4 dragão · {tocados} células de alcance no gigante · {lugares.Count} posições em 600 ciclos · save ida e volta");
    }
}
