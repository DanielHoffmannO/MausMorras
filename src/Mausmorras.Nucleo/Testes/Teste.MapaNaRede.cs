using System.Diagnostics;
using System.IO.Compression;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>A versão do mapa só sobe quando algo muda, e a cópia pra rede e pro save sai igual à antiga célula a célula.</summary>
    [Prova(420, "rede-versao-do-mapa")]
    private static void ProvarVersaoDoMapa()
    {
        var m = new Mundo(41, 300, 200);
        var mapa = m.Andares[0].Mapa;
        var v0 = mapa.Versao;
        _ = mapa[5, 5]; _ = mapa.FoiExplorada(5, 5); _ = Quadro.Celulas(m, 0);
        if (mapa.Versao != v0) throw new Exception("rede: ler o mapa mudou a versão");
        mapa[5, 5] = mapa[5, 5]; // mesma célula, mesmo valor
        if (mapa.Versao != v0) throw new Exception("rede: gravar o mesmo valor mudou a versão");
        mapa[5, 5] = mapa[5, 5] == TipoDeCelula.Agua ? TipoDeCelula.Grama : TipoDeCelula.Agua;
        if (mapa.Versao == v0) throw new Exception("rede: mudar uma célula não mudou a versão");
        var v1 = mapa.Versao;
        var caverna = m.Andares[1].Mapa; // a superfície pode estar toda explorada; a caverna quase nunca
        int ex = 0; while (ex < caverna.Largura && caverna.FoiExplorada(ex, 7)) ex++;
        if (ex >= caverna.Largura) throw new Exception("rede: a prova esperava uma célula sem explorar na caverna");
        var c1 = caverna.Versao;
        caverna.MarcarExplorada(ex, 7); var v2 = caverna.Versao;
        if (!caverna.FoiExplorada(ex, 7) || v2 == c1) throw new Exception("rede: explorar uma célula não mudou a versão");
        caverna.MarcarExplorada(ex, 7);
        if (caverna.Versao != v2) throw new Exception("rede: explorar de novo a mesma célula mudou a versão");

        // as cópias novas (em laço sobre o vetor) dão o mesmo que o jeito antigo (célula por célula)
        for (var n = 0; n < m.Andares.Count; n += Math.Max(1, m.Andares.Count / 3))
        {
            var mp = m.Andares[n].Mapa;
            int l = mp.Largura, h = mp.Altura;
            var rede = new byte[l * h]; var antigaRede = new byte[l * h];
            var salvo = new byte[l * h]; var explorado = new byte[l * h];
            mp.CopiarParaRede(rede); mp.CopiarParaSalvar(salvo, explorado);
            for (var y = 0; y < h; y++)
                for (var x = 0; x < l; x++)
                {
                    antigaRede[y * l + x] = mp.FoiExplorada(x, y) ? (byte)mp[x, y] : (byte)255;
                    if (salvo[y * l + x] != (byte)mp[x, y] || explorado[y * l + x] != (mp.FoiExplorada(x, y) ? 1 : 0)) throw new Exception("rede: a cópia pro save difere do mapa");
                }
            if (!Igual(rede, antigaRede)) throw new Exception("rede: a cópia pra rede difere do jeito antigo");
        }
        Console.WriteLine("rede: versão do mapa ok · só sobe quando algo muda; cópias iguais ao jeito antigo");
    }

    /// <summary>
    /// O que se manda do mapa: inteiro só na primeira vez que o navegador vê o andar, depois só mudanças, nada quando nada mudou,
    /// de volta a um andar já visto só o que mudou, e o mapa comprimido vem do cache. Um navegador simulado aplica tudo e tem de ficar igual ao servidor.
    /// </summary>
    [Prova(421, "rede-mapa-so-mudancas")]
    private static void ProvarMapaSoPorMudancas()
    {
        var m = new Mundo(42, 400, 280);
        for (var i = 0; i < 40; i++) m.Avancar();
        var cache = new CacheDoMapa();
        var visao = new Visao();
        var cliente = new Dictionary<int, byte[]>();
        int obtidos = 0, inteiros = 0;
        long bytesInteiros = 0, bytesMudancas = 0;
        var mundo = m; var cacheAtual = cache;

        EnvioDoMapa Passo(int andar, bool conferir, Visao? v = null)
        {
            v ??= visao;
            var e = v.Decidir(andar, conferir, () => CacheDoMapa.VersaoDe(mundo, andar), () => { obtidos++; return cacheAtual.Obter(mundo, andar); });
            if (e.Tipo == TipoDeEnvio.Completo) { cliente[andar] = (byte[])e.Mapa!.Celulas.Clone(); inteiros++; bytesInteiros += e.Mapa.Comprimido().Length; }
            else if (e.Tipo == TipoDeEnvio.Mudancas)
            {
                if (!cliente.TryGetValue(andar, out var c)) throw new Exception("rede: mandou só mudanças de um andar que o navegador não tem");
                for (var i = 0; i < e.Mudancas!.Length; i += 2) c[e.Mudancas[i]] = (byte)e.Mudancas[i + 1];
                bytesMudancas += e.Mudancas.Length * 4L;
            }
            return e;
        }
        void Confere(int andar, string quando)
        {
            if (!cliente.TryGetValue(andar, out var c) || !Igual(c, Quadro.Celulas(mundo, andar))) throw new Exception($"rede: o mapa do navegador (andar {andar}) ficou diferente do servidor {quando}");
        }
        void Mexer(int andar, int quantas, int deslocamento = 0)
        {
            var mp = mundo.Andares[andar].Mapa;
            for (var k = 0; k < quantas; k++)
            {
                int x = (k * 7 + deslocamento) % (mp.Largura - 2) + 1, y = (k * 13 + deslocamento) % (mp.Altura - 2) + 1;
                mp.MarcarExplorada(x, y); // célula sem explorar vai como 255 e mudar o tipo não se veria
                mp[x, y] = mp[x, y] == TipoDeCelula.Agua ? TipoDeCelula.Grama : TipoDeCelula.Agua;
            }
        }
        if (m.Andares.Count < 2) throw new Exception("rede: o mundo da prova devia ter uma masmorra");

        // 1. abrir: mapa inteiro, uma vez
        if (Passo(0, true).Tipo != TipoDeEnvio.Completo) throw new Exception("rede: a abertura devia mandar o mapa inteiro");
        Confere(0, "na abertura");
        // 2. nada mudou: nada vai, e nem se monta o mapa
        var antesObtidos = obtidos;
        for (var i = 0; i < 20; i++) if (Passo(0, true).Tipo != TipoDeEnvio.Nada) throw new Exception("rede: mandou mapa sem o mapa ter mudado");
        if (obtidos != antesObtidos) throw new Exception("rede: montou o mapa à toa enquanto nada mudava");
        // 3. poucas mudanças: só elas, e só quando é hora de conferir
        Mexer(0, 30);
        if (Passo(0, false).Tipo != TipoDeEnvio.Nada) throw new Exception("rede: conferiu fora da hora");
        var e3 = Passo(0, true);
        if (e3.Tipo != TipoDeEnvio.Mudancas || e3.Mudancas!.Length == 0 || e3.Mudancas.Length > 2 * 30) throw new Exception("rede: devia mandar só as 30 células mudadas");
        Confere(0, "depois de 30 mudanças");
        // 4. ir pra outro andar: inteiro; voltar depois de mudanças em ambos: só mudanças
        if (Passo(1, true).Tipo != TipoDeEnvio.Completo) throw new Exception("rede: o andar novo devia ir inteiro");
        Confere(1, "no andar novo");
        Mexer(0, 200, 3); Mexer(1, 20, 5);
        var inteirosAntes = inteiros;
        if (Passo(1, true).Tipo != TipoDeEnvio.Mudancas) throw new Exception("rede: o andar 1 devia mandar mudanças");
        Passo(0, true);
        if (inteiros != inteirosAntes) throw new Exception("rede: voltar a um andar já visto reenviou o mapa inteiro");
        Confere(0, "ao voltar ao andar"); Confere(1, "no andar 1");
        // 5. mudança enorme: o mapa inteiro sai mais barato
        Mexer(0, Mapas.LimiteDeCelulas + 5000, 1);
        var cheio = Passo(0, true);
        Confere(0, "depois da mudança enorme");
        if (cheio.Tipo != TipoDeEnvio.Completo) throw new Exception("rede: mudança enorme devia mandar o mapa inteiro");
        // 6. o navegador já tem exatamente esta versão (voltou a aba): nada vai; versão velha: inteiro
        var v2 = new Visao(); v2.Declarar(0, mundo.Epoca, mundo.Andares[0].Mapa.Versao);
        if (Passo(0, true, v2).Tipo != TipoDeEnvio.Nada) throw new Exception("rede: o navegador já tinha esta versão e mesmo assim recebeu o mapa");
        Mexer(0, 10, 9);
        if (Passo(0, true, v2).Tipo != TipoDeEnvio.Mudancas) throw new Exception("rede: depois de aceitar a versão do navegador, as mudanças deviam ir só como mudanças");
        var v3 = new Visao(); v3.Declarar(0, mundo.Epoca, mundo.Andares[0].Mapa.Versao - 1);
        if (Passo(0, true, v3).Tipo != TipoDeEnvio.Completo) throw new Exception("rede: versão velha do navegador devia receber o mapa inteiro");
        var v4 = new Visao(); v4.Declarar(0, mundo.Epoca + 1, mundo.Andares[0].Mapa.Versao);
        if (Passo(0, true, v4).Tipo != TipoDeEnvio.Completo) throw new Exception("rede: mapa de outra época devia ser reenviado inteiro");
        // 7. mundo novo (outra época) no meio da conexão: inteiro
        var novo = new Mundo(43, 400, 280); var cacheNovo = new CacheDoMapa();
        (mundo, cacheAtual) = (novo, cacheNovo);
        if (Passo(0, true).Tipo != TipoDeEnvio.Completo) throw new Exception("rede: mundo novo devia reenviar o mapa inteiro");
        Confere(0, "num mundo novo");
        mundo = m; cacheAtual = cache; // (volta ao mundo velho só para as próximas contas)

        // cache do mapa: a mesma versão devolve o mesmo objeto, já comprimido uma vez; mudar renova
        var a = cache.Obter(m, 0); var b = cache.Obter(m, 0);
        if (!ReferenceEquals(a, b) || !ReferenceEquals(a.Comprimido(), b.Comprimido())) throw new Exception("rede: o cache do mapa não reaproveitou o mapa comprimido");
        Mexer(0, 3, 17);
        if (ReferenceEquals(cache.Obter(m, 0), a)) throw new Exception("rede: o cache do mapa não renovou depois de mudar");
        using (var z = new ZLibStream(new MemoryStream(a.Comprimido()), CompressionMode.Decompress))
        {
            var saida = new MemoryStream(); z.CopyTo(saida);
            if (!Igual(saida.ToArray(), a.Celulas)) throw new Exception("rede: o mapa comprimido não descomprime igual");
        }
        var msg = a.Mensagem(0);
        if (BitConverter.ToInt32(msg, 0) != 0 || BitConverter.ToInt32(msg, 4) != m.Epoca || BitConverter.ToInt32(msg, 8) != a.Versao || msg.Length != 12 + a.Comprimido().Length) throw new Exception("rede: cabeçalho da mensagem binária do mapa errado");

        Console.WriteLine($"rede: mapa só por mudanças ok · {inteiros} mapas inteiros ({bytesInteiros / 1024} KB comprimidos) e {bytesMudancas} bytes de mudanças em toda a sequência; voltar a um andar não reenvia");
    }

    /// <summary>Mede o custo do mapa na rede no mundo de verdade (1000x700): montar, comprimir e a conferência de a cada 2 s, antes e depois.</summary>
    [Prova(422, "rede-medida")]
    private static void MedirMapaNaRede(Mundo mundo)
    {
        var andar = mundo.Andares[0];
        int l = andar.Mapa.Largura, h = andar.Mapa.Altura;
        byte[] Antigo() // o que Quadro.Celulas fazia
        {
            var c = new byte[l * h];
            for (var y = 0; y < h; y++) for (var x = 0; x < l; x++) c[y * l + x] = andar.Mapa.FoiExplorada(x, y) ? (byte)andar.Mapa[x, y] : (byte)255;
            return c;
        }
        double Medir(Func<byte[]> f, int vezes) { f(); var t = Stopwatch.StartNew(); for (var i = 0; i < vezes; i++) f(); return t.Elapsed.TotalMilliseconds / vezes; }
        var montarAntigo = Medir(Antigo, 5);
        var montarNovo = Medir(() => Quadro.Celulas(mundo, 0), 5);
        if (!Igual(Antigo(), Quadro.Celulas(mundo, 0))) throw new Exception("rede medida: o mapa novo difere do antigo");

        // a conferência de cada 2 s por navegador: antes montava o mapa e comparava; agora compara um inteiro
        var atual = Quadro.Celulas(mundo, 0); var anterior = (byte[])atual.Clone();
        var conferirAntigo = Medir(() => { var c = Antigo(); _ = c.AsSpan().SequenceEqual(anterior); return c; }, 5);
        var versao = andar.Mapa.Versao;
        var t0 = Stopwatch.StartNew(); var iguais = 0;
        for (var i = 0; i < 100000; i++) if (andar.Mapa.Versao == versao) iguais++;
        var conferirNovo = t0.Elapsed.TotalMilliseconds / 100000;

        var cache = new CacheDoMapa();
        var cronometro = Stopwatch.StartNew();
        var pronto = cache.Obter(mundo, 0); var tMontar = cronometro.Elapsed.TotalMilliseconds;
        cronometro.Restart(); var comprimido = pronto.Comprimido(); var tComprimir = cronometro.Elapsed.TotalMilliseconds;
        cronometro.Restart(); _ = pronto.Comprimido(); var tCache = cronometro.Elapsed.TotalMilliseconds;
        var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(mundo, 0, pronto.Celulas, 1, true), System.Text.Json.JsonSerializerOptions.Web);
        long viaWebSocket;
        using (var s = new MemoryStream())
        {
            using (var d = new DeflateStream(s, CompressionLevel.Fastest, true)) d.Write(json);
            viaWebSocket = s.Length;
        }
        Console.WriteLine($"REDE medida {l}x{h} · montar o mapa {montarAntigo:0.0} ms → {montarNovo:0.0} ms · conferir a cada 2 s por navegador {conferirAntigo:0.0} ms → {conferirNovo * 1000:0.0} µs (versão igual: nada a fazer) · mapa da abertura: antes {json.Length / 1024} KB em texto, ~{viaWebSocket / 1024} KB comprimido pelo WebSocket a cada navegador e a cada troca de andar; agora {comprimido.Length / 1024} KB comprimido uma vez e guardado ({tComprimir:0} ms para comprimir, {tCache:0.0} ms nas próximas, montar {tMontar:0.0} ms)");
        if (iguais != 100000) throw new Exception("rede medida: a versão mudou sozinha");
    }
}
