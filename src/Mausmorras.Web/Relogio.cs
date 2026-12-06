using System.Text.Json;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Dá corda no mundo e tira fotografias dele pros navegadores.</summary>
sealed class Relogio : BackgroundService
{
    private readonly object _trava = new();
    private readonly Mundo _mundo = new(Environment.TickCount);

    /// <summary>Multiplicador de cerca de 7 ciclos por segundo; 0 pausa.</summary>
    public volatile int Velocidade = 1;

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
        while (await timer.WaitForNextTickAsync(parar))
            for (var i = 0; i < Velocidade; i++)
                lock (_trava) _mundo.Avancar();
    }

    /// <summary>Executa um comando do jogador, vindo do navegador.</summary>
    public void Executar(JsonElement comando)
    {
        if (!comando.TryGetProperty("cmd", out var nome)) return;

        int Inteiro(string campo) => comando.TryGetProperty(campo, out var v) && v.TryGetInt32(out var n) ? n : -1;
        string Texto(string campo) => comando.TryGetProperty(campo, out var v) ? v.GetString() ?? "" : "";

        lock (_trava)
            switch (nome.GetString())
            {
                case "poder": _mundo.InvocarPoder(Texto("nome")); break;
                case "ordem": _mundo.Ordenar(Inteiro("id"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "construir": _mundo.ConstruirEm(Texto("tipo"), new Posicao(Inteiro("x"), Inteiro("y"))); break;
                case "oficio" when Enum.IsDefined(typeof(Oficio), Inteiro("oficio")):
                    _mundo.MudarOficio(Inteiro("id"), (Oficio)Inteiro("oficio"));
                    break;
            }
    }

    public object Fotografar(int andar, bool comMapa)
    {
        lock (_trava) return Quadro.De(_mundo, andar, comMapa, Velocidade);
    }
}
