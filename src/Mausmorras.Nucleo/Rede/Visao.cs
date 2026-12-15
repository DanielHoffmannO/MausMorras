using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Mausmorras.Nucleo.Rede;

/// <summary>O que um navegador conectado está olhando (andar) e o que ele pede (velocidade).</summary>
sealed class Visao
{
    private volatile int _andar;
    private volatile bool _mapaPendente = true;

    public int Andar => _andar;

    // o mapa que o navegador tem de cada andar já visitado nesta conexão (ele guarda um por andar): só se manda o que difere disto
    private readonly Dictionary<int, MapaPronto> _mapasDoNavegador = new();
    private sealed record Declaracao(int Andar, int Epoca, int Versao);
    private volatile Declaracao? _declarado;
    private volatile bool _binario;

    /// <summary>O navegador abre o mapa comprimido que vem em mensagem binária (senão o mapa vai em texto dentro do quadro).</summary>
    public bool Binario => _binario;

    /// <summary>
    /// Decide o que mandar do mapa do <paramref name="andar"/>. Só a tarefa que manda os quadros chama isto.
    /// <paramref name="conferir"/>: hora de ver se o mapa mudou (ao trocar de andar e a cada ~2 s).
    /// O mapa inteiro só vai na primeira vez que o navegador vê o andar (ou se mudou muito, ou se o mundo é outro);
    /// depois só as mudanças. Se o navegador diz já ter exatamente a versão atual, não vai nada.
    /// </summary>
    public EnvioDoMapa Decidir(int andar, bool conferir, Func<(int Epoca, int Versao)> versaoAtual, Func<MapaPronto> obter)
    {
        if (!_mapasDoNavegador.TryGetValue(andar, out var tem))
        {
            var pronto = obter();
            _mapasDoNavegador[andar] = pronto;
            var d = _declarado;
            return d is not null && d.Andar == andar && d.Epoca == pronto.Epoca && d.Versao == pronto.Versao
                ? new EnvioDoMapa(TipoDeEnvio.Nada)
                : new EnvioDoMapa(TipoDeEnvio.Completo, pronto);
        }
        if (!conferir) return new EnvioDoMapa(TipoDeEnvio.Nada);
        if (versaoAtual() == (tem.Epoca, tem.Versao)) return new EnvioDoMapa(TipoDeEnvio.Nada);

        var novo = obter();
        _mapasDoNavegador[andar] = novo;
        if (novo.Epoca != tem.Epoca || novo.Celulas.Length != tem.Celulas.Length) return new EnvioDoMapa(TipoDeEnvio.Completo, novo);
        var mudancas = Mapas.Diferencas(tem.Celulas, novo.Celulas);
        return mudancas is null ? new EnvioDoMapa(TipoDeEnvio.Completo, novo) : new EnvioDoMapa(TipoDeEnvio.Mudancas, novo, mudancas);
    }

    /// <summary>Só pros testes: o navegador diz que já tem esta versão do mapa deste andar.</summary>
    internal void Declarar(int andar, int epoca, int versao, bool binario = true) { _declarado = new Declaracao(andar, epoca, versao); _binario = binario; }

    /// <summary>Verdadeiro uma vez depois de cada troca de andar: o mapa precisa ser reenviado.</summary>
    public bool PedirMapa()
    {
        var pendente = _mapaPendente;
        _mapaPendente = false;
        return pendente;
    }

    public async Task Ouvir(WebSocket socket, Relogio relogio, CancellationToken cancelar)
    {
        var buffer = new byte[1024];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var r = await socket.ReceiveAsync(buffer, cancelar);
                if (r.MessageType == WebSocketMessageType.Close) return;

                using var json = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, r.Count));
                if (json.RootElement.TryGetProperty("andar", out var a) && a.TryGetInt32(out var n))
                {
                    // o navegador pode dizer que já guarda o mapa (época e versão) e que sabe abrir o mapa comprimido
                    _binario = json.RootElement.TryGetProperty("binario", out var b) && b.ValueKind == JsonValueKind.True;
                    _declarado = json.RootElement.TryGetProperty("epoca", out var e) && e.TryGetInt32(out var epoca)
                        && json.RootElement.TryGetProperty("versao", out var ver) && ver.TryGetInt32(out var versao) ? new Declaracao(Math.Max(0, n), epoca, versao) : null;
                    _andar = Math.Max(0, n);
                    _mapaPendente = true;
                }
                if (json.RootElement.TryGetProperty("cmd", out _)) relogio.Executar(json.RootElement);
                if (json.RootElement.TryGetProperty("velocidade", out var v) && v.TryGetInt32(out var velocidade))
                    relogio.Velocidade = Math.Clamp(velocidade, 0, 20);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or JsonException) { }
    }
}
