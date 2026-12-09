using System.IO.Compression;
using System.Text.Json;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Dá corda no mundo, guarda ele em disco e tira fotografias pros navegadores.</summary>
sealed class Relogio(Arquivo arquivo) : BackgroundService
{
    private static readonly TimeSpan IntervaloDoSave = TimeSpan.FromMinutes(2);

    private readonly object _trava = new();
    private int _plateia;
    private volatile bool _mudou = true;
    private Mundo _mundo = arquivo.Carregar() ?? new Mundo(Environment.TickCount);

    /// <summary>Multiplicador de cerca de 7 ciclos por segundo; 0 pausa.</summary>
    public volatile int Velocidade = 1;

    public void Entrar() => Interlocked.Increment(ref _plateia);

    public void Sair() => Interlocked.Decrement(ref _plateia);

    protected override async Task ExecuteAsync(CancellationToken parar)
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

            if (!_mudou || DateTime.UtcNow - ultimoSave < IntervaloDoSave) continue;
            Salvar();
            ultimoSave = DateTime.UtcNow;
        }
    }

    public override async Task StopAsync(CancellationToken cancelar)
    {
        await base.StopAsync(cancelar);
        Salvar();
    }

    private void Salvar()
    {
        byte[] dados;
        _mudou = false;
        lock (_trava) dados = _mundo.Salvar();
        arquivo.Gravar(dados);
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
                case "missao": _mundo.EnviarMissao(); break;
                case "novo": _mundo = new Mundo(Environment.TickCount); break;
            }
    }

    public byte[] Celulas(int andar)
    {
        lock (_trava) return Quadro.Celulas(_mundo, andar);
    }

    public object Fotografar(int andar, byte[]? celulas, bool completo, int[]? mudancas = null)
    {
        lock (_trava) return Quadro.De(_mundo, andar, celulas, Velocidade, completo, mudancas);
    }
}

/// <summary>O save no disco, compactado. A pasta vem de MAUSMORRAS_DADOS (um volume, no Docker).</summary>
sealed class Arquivo(ILogger<Arquivo> log)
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
            log.LogError(ex, "Save ilegível; começando um mundo novo.");
            File.Move(_caminho, _caminho + ".quebrado", overwrite: true);
            return null;
        }
    }

    public void Gravar(byte[] dados)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_caminho)!);
            // grava ao lado e troca de uma vez: uma queda no meio não estraga o save anterior
            var temporario = _caminho + ".tmp";
            using (var compactado = new GZipStream(File.Create(temporario), CompressionLevel.Fastest))
                compactado.Write(dados);
            File.Move(temporario, _caminho, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogError(ex, "Não consegui salvar o mundo.");
        }
    }
}
