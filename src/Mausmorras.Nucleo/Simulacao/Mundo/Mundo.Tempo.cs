namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Dia e noite, estações e o ritmo de vida da vila.</summary>
public sealed partial class Mundo
{
    public const int CiclosPorDia = 600, InicioDaNoite = 400, DiasPorEstacao = 8;

    public long Dia => Ciclo / CiclosPorDia + 1;
    public bool Noite => Ciclo % CiclosPorDia >= InicioDaNoite;
    public Estacao Estacao => (Estacao)(Ciclo / CiclosPorDia / DiasPorEstacao % 4);

    private double FomePorCiclo => (TemTemplo ? 0.09 : 0.12) * (Estacao == Estacao.Inverno ? 1.35 : 1) * FatorDeFome * FatorDeClima * FatorDePesquisaNaFome;

    /// <summary>Chance de uma colheita render num ciclo: o inverno é magro, o verão farto.</summary>
    private int SorteioDaColheita => Estacao switch { Estacao.Inverno => 6, Estacao.Verao => 2, _ => 3 } - (Clima == 1 ? 1 : 0) - BonusDeColheita;

    private void AvancarTempo()
    {
        if (Ciclo % CiclosPorDia == InicioDaNoite && Dia % 2 == 0) Invadir();
        if (Ciclo % 350 == 0) Desabar();
        if (Ciclo % 300 == 100) MudarOClima();
        if (Ciclo % CiclosPorDia == 0)
        {
            AnunciarDia();
            ContarBaixas();
            DesgastarVila();
            RedistribuirOficios();
            Envelhecer();
            AtravessarInverno();
            SortearAcontecimento();
            ReporTesouroDasRuinas();
            ReporTesouroDosBiomas();
            CrescerCidades();
            MelhorarCasas();
            ErguerPierDaVila();
            CuidarDasFestas();
            SortearEvento();
            CuidarDasFamilias();
            AvancarMoralDoDia();
            GuardarResumoDoDia();
        }
        // vila esvaziada se repõe mais depressa
        if (Ciclo % (Habitantes.Count < LimiteDePopulacao * 3 / 4 ? 40 : 90) == 0) Procriar();
        if (Ciclo % 600 == 300) ConvocarExpedicao();
        if (Ciclo % 600 == 0) AvisarDosChefes();
        if (Ciclo % 900 == 0) ReceberCaravana();
        if (Ciclo % (CiclosPorDia * 4) == InicioDaNoite) Festejar();
        CuidarDasLetras();
        AvancarMoral();
        CuidarDosDepositos();
        AvancarEventos();
    }

    /// <summary>Com o cofre cheio e a taverna de pé, a vila faz festa: todos comem bem e aprendem um com o outro.</summary>
    private void Festejar()
    {
        var custo = Habitantes.Count * 20;
        if (!TemTaverna || !PodeFestejar(custo)) return;

        Gastar(Fonte.Festa, custo);
        foreach (var h in Habitantes)
        {
            h.Fome = 0;
            if (!h.Crianca) GanharExperiencia(h, h.Nivel);
        }
        Anotar("** Festa na praça! A vila come, canta e troca histórias. **", Praca);
        AnimarComFesta();
    }

    private void AnunciarDia()
    {
        if (Dia % DiasPorEstacao == 1 && Dia > 1) Anotar($"Estação nova: {Estacao}.");
    }
}
