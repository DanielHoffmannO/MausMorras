namespace Mausmorras.Web.Simulacao;

/// <summary>A vila repõe os ofícios que estão em falta, em vez de deixar a sorte decidir quem sobra.</summary>
public sealed partial class Mundo
{
    private const int TrocasPorDia = 4;

    private static readonly (Oficio Oficio, double Parte)[] Divisao =
    {
        (Oficio.Guerreira, 0.28), (Oficio.Explorador, 0.36), (Oficio.Lenhador, 0.12), (Oficio.Coletor, 0.12), (Oficio.Pescador, 0.12)
    };

    private void RedistribuirOficios()
    {
        var adultos = Habitantes.Where(h => !h.Crianca).ToList();
        var recrutas = 0;
        for (var i = 0; i < TrocasPorDia; i++)
        {
            // quanto cada ofício passa (+) ou falta (-) em relação ao ideal
            var sobra = Divisao.ToDictionary(d => d.Oficio, d => adultos.Count(h => h.Oficio == d.Oficio) - d.Parte * adultos.Count);
            var falta = sobra.MinBy(s => s.Value);
            if (falta.Value > -3) break;

            // só mulheres viram guerreiras, e a mais experiente se apresenta primeiro
            var voluntario = adultos
                .Where(h => sobra[h.Oficio] > 0 && !h.Expedicao && !h.EscolhidoPeloJogador && (falta.Key != Oficio.Guerreira || h.Feminino))
                .OrderByDescending(h => sobra[h.Oficio]).ThenByDescending(h => h.Nivel)
                .FirstOrDefault();
            if (voluntario is null) break;

            TrocarOficio(voluntario, falta.Key);
            if (falta.Key == Oficio.Guerreira) recrutas++;
        }
        if (recrutas >= 3 && Dia % DiasPorEstacao == 0) Anotar($"A vila arma {recrutas} novas guerreiras.");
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
