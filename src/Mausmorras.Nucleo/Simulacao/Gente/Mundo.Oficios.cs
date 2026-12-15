namespace Mausmorras.Nucleo.Simulacao;

/// <summary>A vila repõe os ofícios que estão em falta, em vez de deixar a sorte decidir quem sobra.</summary>
public sealed partial class Mundo
{
    private const int TrocasPorDia = 4;

    /// <summary>Em que a vila põe a sua gente: o jogador escolhe, e a redistribuição diária segue.</summary>
    public static readonly string[] Focos = { "Equilibrado", "Colheita", "Guerra", "Exploração" };

    // por foco: guerreira, explorador, lenhador, coletor, pescador
    private static readonly double[][] PartesDoFoco =
    {
        new[] { 0.28, 0.36, 0.12, 0.12, 0.12 },
        new[] { 0.18, 0.20, 0.20, 0.24, 0.18 },
        new[] { 0.45, 0.25, 0.10, 0.10, 0.10 },
        new[] { 0.25, 0.50, 0.09, 0.08, 0.08 }
    };

    public int Foco { get; private set; }

    private (Oficio Oficio, double Parte)[] Divisao
    {
        get
        {
            var partes = new[] { Oficio.Guerreira, Oficio.Explorador, Oficio.Lenhador, Oficio.Coletor, Oficio.Pescador }
                .Zip(PartesDoFoco[Foco], (oficio, parte) => (oficio, parte)).ToArray();
            // com minas no mapa, uma pequena parte da vila vira minerador (tirada dos exploradores)
            var extras = new List<(Oficio, double)>();
            if (_minas > 0) { partes[1].parte -= PorcaoDeMineradores; extras.Add((Oficio.Minerador, PorcaoDeMineradores)); }
            // com taverna a vila ganha bardos; com biblioteca, escritores (também tirados dos exploradores)
            if (TemTaverna) { partes[1].parte -= PorcaoDeBardos; extras.Add((Oficio.Bardo, PorcaoDeBardos)); }
            if (TemBiblioteca) { partes[1].parte -= PorcaoDeEscritores; extras.Add((Oficio.Escritor, PorcaoDeEscritores)); }
            return partes.Concat(extras).ToArray();
        }
    }

    public void MudarFoco(int foco)
    {
        if (foco < 0 || foco >= Focos.Length || foco == Foco) return;
        Foco = foco;
        Anotar($"(você) A vila muda de foco: {Focos[foco].ToLower()}.");
        // a mudança vale já, não aos poucos
        RedistribuirOficios(30);
    }

    private void RedistribuirOficios(int trocas = TrocasPorDia)
    {
        var adultos = Habitantes.Where(h => !h.Crianca).ToList();
        var recrutas = 0;
        for (var i = 0; i < trocas; i++)
        {
            // quanto cada ofício passa (+) ou falta (-) em relação ao ideal
            var sobra = Divisao.ToDictionary(d => d.Oficio, d => adultos.Count(h => h.Oficio == d.Oficio) - d.Parte * adultos.Count);
            var falta = sobra.MinBy(s => s.Value);
            if (falta.Value > -3) break;

            // só mulheres viram guerreiras, e a mais experiente se apresenta primeiro
            var voluntario = adultos
                .Where(h => sobra.GetValueOrDefault(h.Oficio) > 0 && !h.Expedicao && !h.EscolhidoPeloJogador && (falta.Key != Oficio.Guerreira || h.Feminino))
                .OrderByDescending(h => sobra.GetValueOrDefault(h.Oficio)).ThenByDescending(h => h.Nivel)
                .FirstOrDefault();
            if (voluntario is null) break;

            TrocarOficio(voluntario, falta.Key);
            if (falta.Key == Oficio.Guerreira) recrutas++;
        }
        if (recrutas >= 3 && (Dia % DiasPorEstacao == 0 || trocas > TrocasPorDia)) Anotar($"A vila arma {recrutas} novas guerreiras.");
    }

    private static void TrocarOficio(Habitante h, Oficio oficio)
    {
        h.Oficio = oficio;
        Interromper(h);
        h.Folga = 0;
        h.Carga = 0;
        h.Vida = Math.Min(h.Vida, h.VidaMaxima);
    }
}
