using System.Net.WebSockets;
using System.Text.Json;
using Mausmorras.Web;

// "dotnet Mausmorras.Web.dll --teste [ciclos]" roda a simulação sem tela e imprime um resumo
if (args.Contains("--teste"))
{
    var posicao = Array.IndexOf(args, "--teste") + 1;
    Teste.Rodar(posicao < args.Length && int.TryParse(args[posicao], out var ciclos) ? ciclos : 12000);
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Arquivo>();
builder.Services.AddSingleton<Relogio>();
builder.Services.AddHostedService(s => s.GetRequiredService<Relogio>());
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
// derruba quem sumiu sem se despedir (notebook fechado, Wi-Fi caído), senão contaria como plateia
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30), KeepAliveTimeout = TimeSpan.FromSeconds(30) });

app.Map("/ws", async (HttpContext contexto, Relogio relogio) =>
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
            // o mapa é pesado: vai ao trocar de andar e depois só quando algo nele mudou (conferido a cada ~2s);
            // os detalhes de cada pessoa vão uma vez por segundo, e nos outros quadros só as posições
            var forcar = visao.PedirMapa();
            byte[]? celulas = null;
            int[]? mudancas = null;
            if (forcar || quadro % 10 == 0)
            {
                var atual = relogio.Celulas(visao.Andar);
                var antes = visao.UltimoMapa;
                if (forcar || antes is null || antes.Length != atual.Length) { celulas = atual; visao.UltimoMapa = atual; }
                else if (!atual.AsSpan().SequenceEqual(antes))
                {
                    // poucas células mudam por vez (portas, lavouras): manda só elas
                    var lista = new List<int>();
                    for (var i = 0; i < atual.Length && lista.Count <= 8000; i++)
                        if (atual[i] != antes[i]) { lista.Add(i); lista.Add(atual[i]); }
                    if (lista.Count <= 8000) mudancas = lista.ToArray(); else celulas = atual;
                    visao.UltimoMapa = atual;
                }
            }
            var completo = forcar || celulas is not null || quadro % 5 == 0;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(relogio.Fotografar(visao.Andar, celulas, completo, mudancas), JsonSerializerOptions.Web);
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, contexto.RequestAborted);
            quadro++;
            await Task.Delay(200, contexto.RequestAborted);
        }
    }
    catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
    finally { relogio.Sair(); }
});

app.Run();
