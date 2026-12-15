using System.Net.WebSockets;
using System.Text.Json;
using Mausmorras.Nucleo.Rede;
using Mausmorras.Nucleo.Testes;
using Mausmorras.Nucleo.Simulacao;

// "dotnet Mausmorras.Web.dll --teste [ciclos]" roda a simulação sem tela e imprime um resumo
if (args.Contains("--teste"))
{
    var posicao = Array.IndexOf(args, "--teste") + 1;
    Teste.Rodar(posicao < args.Length && int.TryParse(args[posicao], out var ciclos) ? ciclos : 12000);
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(s =>
{
    var log = s.GetRequiredService<ILogger<Arquivo>>();
    return new Arquivo((texto, erro) => { if (erro is null) log.LogInformation("{Texto}", texto); else log.LogError(erro, "{Texto}", texto); });
});
builder.Services.AddSingleton<Relogio>();
builder.Services.AddHostedService<RelogioHospedado>();
var app = builder.Build();

// Dados e legenda por módulo: junta os arquivos de uma pasta numa resposta só (em ordem de nome), pra um módulo novo ser um arquivo novo
// e nunca uma linha em index.html. Cada .js roda isolado: um erro num módulo não derruba os outros.
static IResult Juntar(IWebHostEnvironment env, string pasta, string padrao, string tipo, bool isolar)
{
    var arquivos = env.WebRootFileProvider.GetDirectoryContents(pasta).Where(f => !f.IsDirectory && f.Name.EndsWith(padrao, StringComparison.Ordinal))
        .OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
    var texto = new System.Text.StringBuilder();
    foreach (var f in arquivos)
    {
        using var leitor = new StreamReader(f.CreateReadStream());
        var conteudo = leitor.ReadToEnd();
        if (isolar) texto.Append("try {\n").Append(conteudo).Append($"\n}} catch (e) {{ console.error({System.Text.Json.JsonSerializer.Serialize(f.Name)}, e); }}\n");
        else if (padrao == ".html") texto.Append("<div class=\"leg\" data-arq=\"").Append(f.Name[..^padrao.Length]).Append("\">").Append(conteudo).Append("</div>\n"); // a página separa a legenda em abas por este nome
        else texto.Append(conteudo).Append('\n');
    }
    return Results.Text(texto.ToString(), tipo + "; charset=utf-8");
}
app.MapGet("/dados-modulos.js", (IWebHostEnvironment env, HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Juntar(env, "js/dados", ".js", "text/javascript", true); });
app.MapGet("/legenda.html", (IWebHostEnvironment env, HttpContext c) => { c.Response.Headers.CacheControl = "no-cache"; return Juntar(env, "legenda", ".html", "text/html", false); });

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
});

app.Run();

/// <summary>Liga o <see cref="Relogio"/> (que vive em Mausmorras.Nucleo) ao ciclo de vida do servidor.</summary>
sealed class RelogioHospedado(Relogio relogio) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken parar) => relogio.Rodar(parar);

    public override async Task StopAsync(CancellationToken cancelar)
    {
        await base.StopAsync(cancelar);
        await relogio.Encerrar();
    }
}
