using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Mausmorras.Web.Simulacao;

if (args.Contains("--teste"))
{
    var teste = new Mundo(1);
    var relogio = Stopwatch.StartNew();
    for (var i = 1; i <= 6000; i++)
    {
        teste.Avancar();
        if (i % 1000 == 0)
            Console.WriteLine($"ciclo {i}: vivos {teste.Habitantes.Count} mortes {teste.Mortes} abates {teste.Abates} " +
                $"comida {teste.Comida} casas {teste.Casas} tesouro {teste.Tesouro} nivelMax {teste.Habitantes.Max(h => h.Nivel)} " +
                "explorado " + string.Join("/", teste.Andares.Skip(1).Select(a => $"{100 * a.TotalExplorado / a.TotalCaminhavel}%")) +
                $" ms/ciclo {relogio.Elapsed.TotalMilliseconds / i:0.00}");
    }
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Relogio>();
builder.Services.AddHostedService(s => s.GetRequiredService<Relogio>());
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets();

app.Map("/ws", async (HttpContext contexto, Relogio relogio) =>
{
    if (!contexto.WebSockets.IsWebSocketRequest) { contexto.Response.StatusCode = 400; return; }
    using var socket = await contexto.WebSockets.AcceptWebSocketAsync();
    var visao = new Visao();
    var leitura = visao.Ouvir(socket, relogio, contexto.RequestAborted);
    try
    {
        var quadro = 0;
        while (socket.State == WebSocketState.Open && !leitura.IsCompleted)
        {
            // o mapa é pesado: vai ao trocar de andar e depois a cada ~2s; o resto vai em todo quadro
            var comMapa = visao.PedirMapa() || quadro % 10 == 0;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(relogio.Fotografar(visao.Andar, comMapa), JsonSerializerOptions.Web);
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, contexto.RequestAborted);
            quadro++;
            await Task.Delay(200, contexto.RequestAborted);
        }
    }
    catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
});

app.Run();

sealed class Visao
{
    private volatile int _andar;
    private volatile bool _mapaPendente = true;

    public int Andar => _andar;

    public bool PedirMapa()
    {
        var pendente = _mapaPendente;
        _mapaPendente = false;
        return pendente;
    }

    public async Task Ouvir(WebSocket socket, Relogio relogio, CancellationToken cancelar)
    {
        var buffer = new byte[256];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var r = await socket.ReceiveAsync(buffer, cancelar);
                if (r.MessageType == WebSocketMessageType.Close) return;
                using var json = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, r.Count));
                if (json.RootElement.TryGetProperty("andar", out var a) && a.TryGetInt32(out var n))
                {
                    _andar = Math.Clamp(n, 0, Mundo.Profundidade - 1);
                    _mapaPendente = true;
                }
                if (json.RootElement.TryGetProperty("velocidade", out var v) && v.TryGetInt32(out var velocidade))
                    relogio.Velocidade = Math.Clamp(velocidade, 0, 20);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or JsonException) { }
    }
}

sealed class Relogio : BackgroundService
{
    private readonly object _trava = new();
    private readonly Mundo _mundo = new(Environment.TickCount);

    /// <summary>Multiplicador de 5 ciclos por segundo; 0 pausa.</summary>
    public volatile int Velocidade = 1;

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        while (await timer.WaitForNextTickAsync(parar))
            for (var i = 0; i < Velocidade; i++)
                lock (_trava) _mundo.Avancar();
    }

    public object Fotografar(int andar, bool comMapa)
    {
        lock (_trava)
        {
            var a = _mundo.Andares[andar];
            string? mapa = null;
            if (comMapa)
            {
                var celulas = new byte[Mundo.Largura * Mundo.Altura];
                for (var y = 0; y < Mundo.Altura; y++)
                    for (var x = 0; x < Mundo.Largura; x++)
                        celulas[y * Mundo.Largura + x] = a.Mapa.FoiExplorada(x, y) ? (byte)a.Mapa[x, y] : (byte)255;
                mapa = Convert.ToBase64String(celulas);
            }

            return new
            {
                andar,
                largura = Mundo.Largura,
                altura = Mundo.Altura,
                mapa,
                ciclo = _mundo.Ciclo,
                velocidade = Velocidade,
                vivos = _mundo.Habitantes.Count,
                comida = _mundo.Comida,
                madeira = _mundo.Madeira,
                tesouro = _mundo.Tesouro,
                casas = _mundo.Casas,
                mortes = _mundo.Mortes,
                abates = _mundo.Abates,
                andares = Enumerable.Range(0, Mundo.Profundidade).Select(n => new
                {
                    gente = _mundo.Habitantes.Count(h => h.Andar == n),
                    explorado = 100 * _mundo.Andares[n].TotalExplorado / _mundo.Andares[n].TotalCaminhavel
                }).ToArray(),
                habitantes = _mundo.Habitantes.Select(h => new
                {
                    h.Id, h.Nome, oficio = (int)h.Oficio, h.Andar, x = h.Posicao.X, y = h.Posicao.Y,
                    h.Nivel, h.Vida, h.VidaMaxima, fome = (int)h.Fome, h.Ouro, h.Acao
                }).ToArray(),
                monstros = _mundo.Monstros[andar]
                    .Where(m => a.Mapa.FoiExplorada(m.Posicao.X, m.Posicao.Y))
                    .Select(m => new[] { m.Posicao.X, m.Posicao.Y }).ToArray(),
                cronica = _mundo.Cronica.Reverse().ToArray()
            };
        }
    }
}
