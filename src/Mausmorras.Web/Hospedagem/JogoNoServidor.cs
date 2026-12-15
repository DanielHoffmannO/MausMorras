using Mausmorras.Nucleo.Rede;

namespace Mausmorras.Web.Hospedagem;

static class JogoNoServidor
{
    /// <summary>Registra o jogo: o arquivo de save (com o log do servidor), o <see cref="Relogio"/> e o serviço que dá corda nele.</summary>
    public static IServiceCollection AddJogo(this IServiceCollection servicos)
    {
        servicos.AddSingleton(s =>
        {
            var log = s.GetRequiredService<ILogger<Arquivo>>();
            return new Arquivo((texto, erro) => { if (erro is null) log.LogInformation("{Texto}", texto); else log.LogError(erro, "{Texto}", texto); });
        });
        servicos.AddSingleton<Relogio>();
        servicos.AddHostedService<RelogioHospedado>();
        return servicos;
    }
}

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
