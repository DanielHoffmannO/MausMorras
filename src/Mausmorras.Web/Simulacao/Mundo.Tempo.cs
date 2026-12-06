namespace Mausmorras.Web.Simulacao;

/// <summary>Dia e noite, estações e o ritmo de vida da vila.</summary>
public sealed partial class Mundo
{
    public const int CiclosPorDia = 600, InicioDaNoite = 400, DiasPorEstacao = 8;

    public long Dia => Ciclo / CiclosPorDia + 1;
    public bool Noite => Ciclo % CiclosPorDia >= InicioDaNoite;
    public Estacao Estacao => (Estacao)(Ciclo / CiclosPorDia / DiasPorEstacao % 4);

    private double FomePorCiclo => (TemTemplo ? 0.09 : 0.12) * (Estacao == Estacao.Inverno ? 1.35 : 1);

    /// <summary>Chance de uma colheita render num ciclo: o inverno é magro, o verão farto.</summary>
    private int SorteioDaColheita => Estacao switch { Estacao.Inverno => 6, Estacao.Verao => 2, _ => 3 };

    private void AvancarTempo()
    {
        if (Ciclo % CiclosPorDia == InicioDaNoite && Dia % 2 == 0) Invadir();
        if (Ciclo % 350 == 0) Desabar();
        if (Ciclo % CiclosPorDia == 0) AnunciarDia();
        if (Ciclo % 90 == 0) Procriar();
        if (Ciclo % 600 == 300) ConvocarExpedicao();
        if (Ciclo % 900 == 0) ReceberCaravana();
    }

    private void AnunciarDia()
    {
        if (Dia % DiasPorEstacao == 1 && Dia > 1) Anotar($"Estação nova: {Estacao}.");
    }
}
