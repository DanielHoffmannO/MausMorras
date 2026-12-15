namespace Mausmorras.Nucleo.Simulacao;

/// <summary>As pessoas envelhecem, morrem de velhice e deixam as armas pra família.</summary>
public sealed partial class Mundo
{
    private const int CiclosPorAno = CiclosPorDia * 4;
    private const int IdadeDeVelhice = 60;
    // ninguém vive tanto: é gente de um mundo salvo antes de existir velhice
    private const int IdadeImpossivel = 150;

    public int IdadeDe(Habitante h) => h.Crianca
        ? (int)Math.Min(17, (Ciclo - h.NascidoEm) * 18 / CiclosAteCrescer)
        : 18 + (int)((Ciclo - h.NascidoEm) / CiclosPorAno);

    private void Envelhecer()
    {
        foreach (var h in Habitantes.Where(h => !h.Crianca && IdadeDe(h) >= IdadeDeVelhice).ToList())
        {
            // sorteia uma idade de adulto, pra um mundo antigo não morrer inteiro de uma vez
            if (IdadeDe(h) > IdadeImpossivel) h.NascidoEm = Ciclo - _random.Next(IdadeDeVelhice - 18) * (long)CiclosPorAno;
            else if (!h.Expedicao && _random.Next(40) == 0) Falecer(h);
        }
    }

    private void Falecer(Habitante h)
    {
        var herdeiro = Habitantes
            .Where(o => o.Id != h.Id && o.Sobrenome == h.Sobrenome && o.Arma < h.Arma)
            .OrderBy(o => o.Arma).ThenByDescending(o => o.NascidoEm)
            .FirstOrDefault();
        if (herdeiro is not null)
        {
            herdeiro.Arma = h.Arma;
            herdeiro.Armadura = Math.Max(herdeiro.Armadura, h.Armadura);
        }

        DeixarMarca(h);
        Habitantes.Remove(h);
        Mortes++;
        Lembrar(h, "de velhice");
        if (h.Nivel >= NivelDeVeterano)
            Anotar($"† {h.NomeCompleto}, {NomeDoOficio(h)} de nível {h.Nivel}, morre de velhice aos {IdadeDe(h)} anos." +
                   (herdeiro is null ? "" : $" {herdeiro.NomeCompleto} herda as armas."), Em(h));
    }
}
