using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

/// <summary>Dá corda no mundo, guarda ele em disco, executa os comandos do jogador e tira fotografias pros clientes (navegador ou terminal). Não depende de rede nem de ASP.NET.</summary>
sealed class Relogio(Arquivo arquivo)
{
    private static readonly TimeSpan IntervaloDoSave = TimeSpan.FromMinutes(2);

    private readonly object _trava = new();
    private int _plateia;
    private volatile bool _mudou = true;
    private Mundo _mundo = arquivo.Carregar() ?? new Mundo(Environment.TickCount);

    /// <summary>Multiplicador de cerca de 7 ciclos por segundo; 0 pausa.</summary>
    public volatile int Velocidade = 1;

    /// <summary>Avança o mundo à mão, sem esperar o laço (para provas e para quem não roda o laço).</summary>
    public void Passo(int ciclos)
    {
        for (var i = 0; i < ciclos; i++) lock (_trava) _mundo.Avancar();
        _mudou = true;
    }

    public void Entrar() => Interlocked.Increment(ref _plateia);

    public void Sair() => Interlocked.Decrement(ref _plateia);

    /// <summary>O laço do mundo (uns 7 ciclos por segundo vezes a velocidade, e o save de tempos em tempos); roda até <paramref name="parar"/>.</summary>
    public async Task Rodar(CancellationToken parar)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
        var ultimoSave = DateTime.UtcNow;
        while (await timer.WaitForNextTickAsync(parar))
        {
            // sem nenhuma tela aberta o mundo fica parado: nada acontece sem ninguém pra ver
            var ciclos = Volatile.Read(ref _plateia) > 0 ? Velocidade : 0;
            for (var i = 0; i < ciclos; i++)
                lock (_trava) _mundo.Avancar();
            if (ciclos > 0) _mudou = true;

            if (!_mudou || DateTime.UtcNow - ultimoSave < IntervaloDoSave || !_gravando.IsCompleted) continue;
            IniciarSave();
            ultimoSave = DateTime.UtcNow;
        }
    }

    /// <summary>Grava o mundo uma última vez (chamar depois que <see cref="Rodar"/> parou).</summary>
    public async Task Encerrar()
    {
        await _gravando; // não corre dois saves ao mesmo tempo
        IniciarSave();
        await _gravando;
    }

    private Task _gravando = Task.CompletedTask;

    /// <summary>
    /// Só tirar a cópia do estado trava o mundo (alguns ms); montar, comprimir e gravar o arquivo é feito fora da trava, em outra tarefa.
    /// Só um save por vez: o chamador confere <c>_gravando</c>.
    /// </summary>
    private void IniciarSave()
    {
        Mundo.Instantaneo instantaneo;
        _mudou = false;
        var inicio = Stopwatch.GetTimestamp();
        lock (_trava) instantaneo = _mundo.TirarInstantaneo();
        var pausa = Stopwatch.GetElapsedTime(inicio);
        _gravando = Task.Run(() =>
        {
            if (!arquivo.Gravar(instantaneo, pausa)) _mudou = true; // não gravou: tenta de novo no próximo intervalo
        });
    }

    /// <summary>Executa um comando do jogador, vindo do navegador.</summary>
    public void Executar(JsonElement comando)
    {
        if (!comando.TryGetProperty("cmd", out var nome)) return;

        int Inteiro(string campo) => comando.TryGetProperty(campo, out var v) && v.TryGetInt32(out var n) ? n : -1;
        string Texto(string campo) => comando.TryGetProperty(campo, out var v) ? v.GetString() ?? "" : "";

        IEnumerable<int> Ids() => Texto("ids").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => int.TryParse(t, out var n) ? n : -1).ToList();

        _mudou = true;
        lock (_trava)
            switch (nome.GetString())
            {
                case "poder": _mundo.InvocarPoder(Texto("nome")); break;
                case "ordem": _mundo.Ordenar(Inteiro("id"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "construir": _mundo.ConstruirEm(Texto("tipo"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "oficio" when Enum.IsDefined(typeof(Oficio), Inteiro("oficio")):
                    _mundo.MudarOficio(Inteiro("id"), (Oficio)Inteiro("oficio"));
                    break;
                case "decidir": _mundo.Decidir(Inteiro("id"), Inteiro("aceitar") == 1); break;
                case "expedicao": _mundo.MandarExpedicao(Inteiro("andar")); break;
                case "retirada": _mundo.ChamarDeVolta(); break;
                case "furia": _mundo.InvocarFuria(); break;
                case "grupoordem": _mundo.OrdenarGrupo(Ids(), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "grupooficio" when Enum.IsDefined(typeof(Oficio), Inteiro("oficio")): _mundo.MudarOficioDoGrupo(Ids(), (Oficio)Inteiro("oficio")); break;
                case "decreto": _mundo.Decretar(Inteiro("opcao")); break;
                case "foco": _mundo.MudarFoco(Inteiro("opcao")); break;
                case "presente": _mundo.Presentear(Texto("cidade")); break;
                case "capita": _mundo.DesignarCapita(Inteiro("id")); break;
                case "conversar": _mundo.Conversar(Inteiro("id")); break;
                case "diplomacia": _mundo.Diplomatizar(Texto("cidade"), Texto("acao")); break;
                case "lugar": _mundo.UsarLugar(Texto("acao"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "pesquisar": _mundo.Pesquisar(Inteiro("opcao")); break;
                case "guerra":
                    switch (Texto("acao")) { case "apaziguar": _mundo.Apaziguar(); break; case "apoiar": _mundo.ApoiarNaGuerra(Texto("cidade")); break; }
                    break;
                case "praca": _mundo.ChamarParaPraca(Inteiro("id")); break;
                case "descansar": _mundo.MandarDescansar(Inteiro("id")); break;
                case "guardar": _mundo.GuardarAqui(Inteiro("id"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "posto": _mundo.PostoDeGuarda(new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "demolir": _mundo.Demolir(new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "missao": _mundo.EnviarMissao(); break;
                case "novo": _mundo = new Mundo(Environment.TickCount); break;
            }
    }

    private readonly CacheDoMapa _mapas = new();

    /// <summary>Época e versão do mapa deste andar (barato: não monta nada).</summary>
    public (int Epoca, int Versao) VersaoDoMapa(int andar)
    {
        lock (_trava) return CacheDoMapa.VersaoDe(_mundo, andar);
    }

    /// <summary>O mapa do andar na versão de agora; igual (e já comprimido) enquanto nada nele mudar.</summary>
    public MapaPronto Mapa(int andar)
    {
        lock (_trava) return _mapas.Obter(_mundo, andar);
    }

    public object Fotografar(int andar, byte[]? celulas, bool completo, int[]? mudancas = null, int[]? versaoDoMapa = null)
    {
        lock (_trava) return Quadro.De(_mundo, andar, celulas, Velocidade, completo, mudancas, versaoDoMapa);
    }
}

/// <summary>O save no disco, compactado. A pasta vem de MAUSMORRAS_DADOS (um volume, no Docker).</summary>
sealed class Arquivo(Action<string, Exception?>? log = null)
{
    private readonly string _caminho = Path.Combine(
        Environment.GetEnvironmentVariable("MAUSMORRAS_DADOS") ?? Path.Combine(AppContext.BaseDirectory, "dados"),
        "mundo.json.gz");

    public Mundo? Carregar()
    {
        if (!File.Exists(_caminho)) return null;
        try
        {
            using var compactado = new GZipStream(File.OpenRead(_caminho), CompressionMode.Decompress);
            using var memoria = new MemoryStream();
            compactado.CopyTo(memoria);
            return Mundo.Carregar(memoria.ToArray(), Environment.TickCount);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
        {
            // não apaga: guarda de lado, caso dê pra recuperar depois
            log?.Invoke("Save ilegível; começando um mundo novo.", ex);
            File.Move(_caminho, _caminho + ".quebrado", overwrite: true);
            return null;
        }
    }

    /// <summary>Monta, comprime e grava um instantâneo (fora da trava do mundo). <paramref name="pausa"/> é quanto o mundo ficou parado pra tirá-lo.</summary>
    public bool Gravar(Mundo.Instantaneo instantaneo, TimeSpan pausa)
    {
        try
        {
            var relogio = Stopwatch.StartNew();
            var dados = instantaneo.Serializar();
            var montar = relogio.Elapsed;
            var ok = Gravar(dados);
            if (ok) log?.Invoke($"Save: mundo parado {pausa.TotalMilliseconds:0} ms, montar {montar.TotalMilliseconds:0} ms, comprimir e gravar {(relogio.Elapsed - montar).TotalMilliseconds:0} ms, {dados.Length / 1024} KB", null);
            return ok;
        }
        catch (Exception ex)
        {
            log?.Invoke("Não consegui montar o save do mundo.", ex);
            return false;
        }
    }

    public bool Gravar(byte[] dados)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_caminho)!);
            // grava ao lado, força pro disco e troca de uma vez: uma queda no meio não estraga o save anterior
            var temporario = _caminho + ".tmp";
            using (var arquivo = new FileStream(temporario, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var compactado = new GZipStream(arquivo, CompressionLevel.Fastest, leaveOpen: true)) compactado.Write(dados);
                arquivo.Flush(flushToDisk: true);
            }
            File.Move(temporario, _caminho, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log?.Invoke("Não consegui salvar o mundo.", ex);
            return false;
        }
    }
}
