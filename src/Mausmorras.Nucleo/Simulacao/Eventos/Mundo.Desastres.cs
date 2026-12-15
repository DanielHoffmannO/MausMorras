namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que dá serventia aos estoques: a lenha do inverno e as surpresas de cada estação.</summary>
public sealed partial class Mundo
{
    /// <summary>No inverno a vila queima lenha todo dia; sem ela, o frio fere quem está na superfície.</summary>
    private void AtravessarInverno()
    {
        if (Estacao != Estacao.Inverno) return;
        var lenha = Habitantes.Count / 2;
        if (Madeira >= lenha) { Madeira -= lenha; return; }

        Madeira = 0;
        foreach (var h in Habitantes.Where(h => h.Andar == 0)) Ferir(h, Pesquisado(1) ? 0.1 : 0.2, "de frio");
        Anotar("!! Falta lenha: a vila passa frio.");
    }

    /// <summary>No meio de cada estação, às vezes acontece alguma coisa.</summary>
    private void SortearAcontecimento()
    {
        if (Dia % DiasPorEstacao != 5) return;
        switch (_random.Next(6))
        {
            case 0:
                var doentes = Habitantes.Where(_ => _random.Next(4) == 0).ToList();
                foreach (var h in doentes) Ferir(h, (TemEnfermaria ? 0.5 : 0.8) * (Pesquisado(1) ? 0.5 : 1), "da peste");
                Anotar($"!! PESTE: {doentes.Count} adoecem{(TemEnfermaria ? "; a enfermaria faz o que pode" : "")}.");
                break;
            case 1:
                Madeira /= 3;
                Comida /= 2;
                Anotar("!! INCÊNDIO no armazém: vão-se boa parte da lenha e da comida.");
                break;
            case 2:
                Comida += 600;
                Anotar("** Safra farta: os celeiros transbordam. **");
                break;
        }
    }

    private static void Ferir(Habitante h, double parte, string como)
    {
        h.Vida -= (int)(h.VidaMaxima * parte);
        h.Ferimento = como;
    }
}
