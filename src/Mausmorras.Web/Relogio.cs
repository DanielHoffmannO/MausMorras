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

    public object Fotografar(int andar, bool comMapa)
    {
        lock (_trava) return Quadro.De(_mundo, andar, comMapa, Velocidade);
    }
}
