using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Mausmorras.Nucleo.Rede;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Aplicativo;

/// <summary>Uma pessoa da vila como o terminal precisa dela.</summary>
sealed record Pessoa(int Id, string Nome, int Oficio, bool Crianca, bool Expedicao, int Andar, int X, int Y, string Acao, int Vida, int VidaMaxima);

/// <summary>O que o terminal vê num instante: o quadro (o MESMO json do navegador), as células do andar e a gente.</summary>
sealed record Estado(JsonElement Quadro, byte[] Celulas, int Andar, IReadOnlyList<Pessoa> Gente)
{
    public int Largura => Quadro.Int("largura");
    public int Altura => Quadro.Int("altura");
    public byte Celula(int x, int y) => x < 0 || y < 0 || x >= Largura || y >= Altura || y * Largura + x >= Celulas.Length ? (byte)255 : Celulas[y * Largura + x];
}

/// <summary>De onde vem o jogo: dentro deste processo ou de um servidor web. Os comandos são o mesmo json que o navegador manda.</summary>
abstract class Fonte
{
    public volatile Estado? Atual;
    public volatile int AndarPedido;

    /// <summary>Manda um comando ({"cmd":...}), uma velocidade ({"velocidade":n}) ou uma troca de andar ({"andar":n}).</summary>
    public abstract void Enviar(string json);

    protected static IReadOnlyList<Pessoa> Mesclar(IReadOnlyList<Pessoa>? antes, JsonElement quadro)
    {
        var antigos = antes?.ToDictionary(p => p.Id) ?? new Dictionary<int, Pessoa>();
        var lista = new List<Pessoa>();
        foreach (var h in quadro.Lista("habitantes"))
        {
            if (h.ValueKind == JsonValueKind.Array) // quadro leve: id, ofício, bandeiras, andar, x, y
            {
                var id = h.Item(0);
                var p = antigos.GetValueOrDefault(id) ?? new Pessoa(id, "?", 0, false, false, 0, 0, 0, "", 1, 1);
                var bandeiras = h.Item(2);
                lista.Add(p with { Oficio = h.Item(1), Crianca = (bandeiras & 1) != 0, Expedicao = (bandeiras & 2) != 0, Andar = h.Item(3), X = h.Item(4), Y = h.Item(5) });
            }
            else lista.Add(new Pessoa(h.Int("id"), h.Texto("nome"), h.Int("oficio"), h.Bool("crianca"), h.Bool("expedicao"), h.Int("andar"), h.Int("x"), h.Int("y"), h.Texto("acao"), h.Int("vida", 1), Math.Max(1, h.Int("vidaMaxima", 1))));
        }
        return lista;
    }
}

/// <summary>O jogo roda neste processo: o mesmo <see cref="Relogio"/> do servidor web, e o quadro é o mesmo que iria para o navegador.</summary>
sealed class FonteLocal : Fonte
{
    private readonly Relogio _relogio;
    private byte[] _celulas = [];
    private int _andarDasCelulas = -1, _epoca = -1, _versao = -1;

    public FonteLocal(Relogio relogio) { _relogio = relogio; _relogio.Entrar(); }

    public override void Enviar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        if (raiz.TryGetProperty("andar", out var a) && a.TryGetInt32(out var n)) AndarPedido = Math.Max(0, n);
        if (raiz.TryGetProperty("velocidade", out var v) && v.TryGetInt32(out var velocidade)) _relogio.Velocidade = Math.Clamp(velocidade, 0, 20);
        if (raiz.TryGetProperty("cmd", out _)) _relogio.Executar(raiz);
    }

    /// <summary>Tira uma fotografia agora (o laço de fundo chama de tempos em tempos; os testes chamam à mão).</summary>
    public void Tirar()
    {
        var andar = AndarPedido;
        var (epoca, versao) = _relogio.VersaoDoMapa(andar);
        if (andar != _andarDasCelulas || epoca != _epoca || versao != _versao)
        {
            var mapa = _relogio.Mapa(andar);
            (_celulas, _andarDasCelulas, _epoca, _versao) = (mapa.Celulas, andar, mapa.Epoca, mapa.Versao);
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(_relogio.Fotografar(andar, null, true), JsonSerializerOptions.Web);
        using var doc = JsonDocument.Parse(bytes);
        var quadro = doc.RootElement.Clone();
        Atual = new Estado(quadro, _celulas, andar, Mesclar(null, quadro));
    }
}

/// <summary>Cliente do servidor web (ws://host:porta/ws): lê o mesmo json do navegador, sem pedir o mapa comprimido.</summary>
sealed class FonteRemota(Uri endereco) : Fonte, IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly Dictionary<int, byte[]> _mapas = new();
    private readonly SemaphoreSlim _envio = new(1, 1);
    private readonly CancellationTokenSource _parar = new();
    public volatile string? Erro;

    public async Task Conectar()
    {
        await _socket.ConnectAsync(endereco, _parar.Token);
        await Mandar("{\"andar\":0}");
        _ = Task.Run(Ouvir);
    }

    private async Task Mandar(string json)
    {
        await _envio.WaitAsync();
        try { if (_socket.State == WebSocketState.Open) await _socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, _parar.Token); }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { Erro = ex.Message; }
        finally { _envio.Release(); }
    }

    public override void Enviar(string json)
    {
        using (var doc = JsonDocument.Parse(json))
            if (doc.RootElement.TryGetProperty("andar", out var a) && a.TryGetInt32(out var n)) AndarPedido = Math.Max(0, n);
        _ = Mandar(json);
    }

    private async Task Ouvir()
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (_socket.State == WebSocketState.Open)
            {
                using var mensagem = new MemoryStream();
                ValueWebSocketReceiveResult r;
                do { r = await _socket.ReceiveAsync(buffer.AsMemory(), _parar.Token); mensagem.Write(buffer, 0, r.Count); } while (!r.EndOfMessage);
                if (r.MessageType == WebSocketMessageType.Close) break;
                if (r.MessageType != WebSocketMessageType.Text) continue;
                var quadro = JsonDocument.Parse(mensagem.ToArray()).RootElement.Clone();
                var andar = quadro.Int("andar");
                if (quadro.Campo("mapa") is { ValueKind: JsonValueKind.String } m) _mapas[andar] = Convert.FromBase64String(m.GetString()!);
                else if (quadro.Campo("mudancas") is { ValueKind: JsonValueKind.Array } ms && _mapas.TryGetValue(andar, out var antigo))
                {
                    var novo = (byte[])antigo.Clone();
                    var pares = ms.EnumerateArray().Select(e => e.GetInt32()).ToArray();
                    for (var i = 0; i + 1 < pares.Length; i += 2) if (pares[i] < novo.Length) novo[pares[i]] = (byte)pares[i + 1];
                    _mapas[andar] = novo;
                }
                Atual = new Estado(quadro, _mapas.GetValueOrDefault(andar) ?? [], andar, Mesclar(Atual?.Gente, quadro));
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or InvalidOperationException) { Erro = ex.Message; }
        Erro ??= "o servidor fechou a conexão";
    }

    public void Dispose() { _parar.Cancel(); _socket.Dispose(); }
}
