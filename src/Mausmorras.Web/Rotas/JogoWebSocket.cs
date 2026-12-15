using System.Net.WebSockets;
using System.Text.Json;
using Mausmorras.Nucleo.Rede;

namespace Mausmorras.Web.Rotas;

static class JogoWebSocket
{
    /// <summary>Derruba quem sumiu sem se despedir (notebook fechado, Wi-Fi caído), senão contaria como plateia.</summary>
    public static void UseJogoWebSockets(this WebApplication app) =>
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30), KeepAliveTimeout = TimeSpan.FromSeconds(30) });

    public static void MapJogoWebSocket(this WebApplication app) => app.Map("/ws", Atender);

    private static async Task Atender(HttpContext contexto, Relogio relogio)
    {
        if (!contexto.WebSockets.IsWebSocketRequest) { contexto.Response.StatusCode = 400; return; }

        // o mapa é grande e repetitivo: comprimido cabe em poucos KB (não há segredo nos quadros)
        using var socket = await contexto.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { DangerousEnableCompression = true });
        var visao = new Visao();
        var leitura = visao.Ouvir(socket, relogio, contexto.RequestAborted);
        relogio.Entrar();
        try
        {
            var quadro = 0;
            while (socket.State == WebSocketState.Open && !leitura.IsCompleted)
            {
                // o mapa é pesado: vai inteiro só na primeira vez que o navegador vê o andar; depois só as células que mudaram,
                // conferidas a cada ~2 s (e de graça quando o mapa nem mudou: ver Visao.Decidir). Os detalhes de cada pessoa vão
                // uma vez por segundo, e nos outros quadros só as posições
                var andar = visao.Andar; // lido uma vez: a mensagem e o quadro são do mesmo andar
                var pediu = visao.PedirMapa();
                var envio = visao.Decidir(andar, pediu || quadro % 10 == 0, () => relogio.VersaoDoMapa(andar), () => relogio.Mapa(andar));
                byte[]? celulas = null;
                int[]? versao = envio.Mapa is { } m ? [m.Epoca, m.Versao] : null;
                if (envio.Tipo == TipoDeEnvio.Completo)
                {
                    if (visao.Binario) // comprimido uma vez e guardado; já vem comprimido, então o WebSocket não comprime de novo
                        await socket.SendAsync(envio.Mapa!.Mensagem(andar), WebSocketMessageType.Binary, WebSocketMessageFlags.EndOfMessage | WebSocketMessageFlags.DisableCompression, contexto.RequestAborted);
                    else celulas = envio.Mapa!.Celulas;
                }
                var completo = pediu || envio.Tipo == TipoDeEnvio.Completo || quadro % 5 == 0;
                var bytes = JsonSerializer.SerializeToUtf8Bytes(relogio.Fotografar(andar, celulas, completo, envio.Mudancas, envio.Tipo == TipoDeEnvio.Nada ? null : versao), JsonSerializerOptions.Web);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, contexto.RequestAborted);
                quadro++;
                await Task.Delay(200, contexto.RequestAborted);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
        finally { relogio.Sair(); }
    }
}
