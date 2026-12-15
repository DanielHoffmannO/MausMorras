namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Um resumo por dia, para o gráfico "A história da vila".</summary>
public sealed record ResumoDoDia(long Dia, int Gente, int Comida, int Madeira, int Tesouro, int Entrou = 0, int Saiu = 0, int Humor = 0);

public sealed partial class Mundo
{
    public const int DiasDeHistoria = 120;

    public List<ResumoDoDia> Historia { get; } = new();

    private void GuardarResumoDoDia()
    {
        if (Historia.Count > 0 && Historia[^1].Dia >= Dia) return;
        var (entrou, saiu) = FecharFluxoDoDia();
        Historia.Add(new ResumoDoDia(Dia, Habitantes.Count, Comida, Madeira, Tesouro, entrou, saiu, (int)Math.Round(HumorDaVila)));
        if (Historia.Count > DiasDeHistoria) Historia.RemoveRange(0, Historia.Count - DiasDeHistoria);
    }

    /// <summary>Só para o teste: passa dias sem simular, só guardando o resumo de cada um.</summary>
    internal void PassarDiasParaTeste(int dias)
    {
        for (var i = 0; i < dias; i++) { Ciclo += CiclosPorDia; GuardarResumoDoDia(); }
    }
}
