using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Mausmorras.Web;

/// <summary>O que um navegador conectado está olhando (andar) e o que ele pede (velocidade).</summary>
sealed class Visao
{
    private volatile int _andar;
    private volatile bool _mapaPendente = true;

    public int Andar => _andar;

    /// <summary>O último mapa mandado: só se manda de novo quando mudou.</summary>
    public byte[]? UltimoMapa { get; set; }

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
