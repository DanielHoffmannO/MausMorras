namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Tempo que muda: chuva, neve e tempestade, de acordo com a estação. Não é guardado no save: ao carregar, o céu se sorteia de novo.</summary>
public sealed partial class Mundo
{
    public static readonly string[] Climas = { "limpo", "chuva", "neve", "tempestade" };

    public int Clima { get; private set; }

    private void MudarOClima()
    {
        var sorteio = _random.Next(100);
        var novo = Estacao switch
        {
            Estacao.Inverno => sorteio < 45 ? 2 : sorteio < 55 ? 3 : 0,
            Estacao.Outono => sorteio < 35 ? 1 : sorteio < 45 ? 3 : 0,
            Estacao.Primavera => sorteio < 45 ? 1 : sorteio < 50 ? 3 : 0,
            _ => sorteio < 20 ? 1 : sorteio < 28 ? 3 : 0
        };
        if (novo == Clima) return;
        Clima = novo;
        if (novo == 3) Anotar("!! Uma tempestade cobre o céu da vila.", Praca);
        else if (novo == 2) Anotar("Começa a nevar.", Praca);
        else if (novo == 1) Anotar("Chove na vila: as lavouras agradecem.", Praca);
    }

    private double FatorDeClima => Clima switch { 2 => 1.15, 3 => 1.1, _ => 1 };
}
