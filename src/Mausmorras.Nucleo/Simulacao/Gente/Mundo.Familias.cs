namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Casamentos, rivalidades e linhagens: quem é filho de quem.</summary>
public sealed partial class Mundo
{
    private const int MaximoDeRivalidades = 3;

    // sorteio próprio, pra casamentos e brigas não mexerem na sequência de sorte do resto do mundo
    private readonly Random _sorteioFamilias = new(97);

    public Habitante? Parente(int id) => id == 0 ? null : Habitantes.FirstOrDefault(h => h.Id == id);

    /// <summary>O filho nasce com mãe e, se ela é casada, pai conhecidos.</summary>
    private void RegistrarFilho(Habitante mae, Habitante filho)
    {
        filho.MaeId = mae.Id;
        filho.PaiId = mae.ConjugeId;
    }

    /// <summary>Pais, filhos e irmãos não se casam nem viram rivais no sorteio.</summary>
    private static bool ParentesProximos(Habitante a, Habitante b) =>
        a.MaeId == b.Id || a.PaiId == b.Id || b.MaeId == a.Id || b.PaiId == a.Id
        || (a.MaeId != 0 && a.MaeId == b.MaeId) || (a.PaiId != 0 && a.PaiId == b.PaiId);

    private static bool Disponivel(Habitante h) => !h.Crianca && h.Andar == 0 && !h.Expedicao && h.Vida > 0;

    private void CuidarDasFamilias()
    {
        // viuvez, e fim de rivalidade pela morte de um dos lados
        foreach (var h in Habitantes)
        {
            if (h.ConjugeId != 0 && Parente(h.ConjugeId) is null) h.ConjugeId = 0;
            if (h.RivalId != 0 && (Parente(h.RivalId) is not { } r || r.RivalId != h.Id)) h.RivalId = 0;
        }

        // o efeito da rivalidade: quem tem um rival se esforça mais (um pouco de experiência por dia)
        foreach (var h in Habitantes.ToList())
            if (h.RivalId != 0 && Disponivel(h)) GanharExperiencia(h, 1);

        // as pazes
        foreach (var h in Habitantes.Where(h => h.RivalId > h.Id).ToList())
        {
            if (_sorteioFamilias.Next(12) != 0 || Parente(h.RivalId) is not { } o) continue;
            h.RivalId = 0; o.RivalId = 0;
            Anotar($"{h.NomeCompleto} e {o.NomeCompleto} fizeram as pazes.", Em(h));
        }

        var livres = Habitantes.Where(h => Disponivel(h) && IdadeDe(h) >= 18).ToList();

        // casamento
        if (livres.Count >= 2 && (_sorteioFamilias.Next(4) == 0 ? !HumorAdiaCasamento() : HumorTrazCasamento()))
        {
            var solteiros = livres.Where(h => h.ConjugeId == 0).ToList();
            var a = solteiros.Count == 0 ? null : solteiros[_sorteioFamilias.Next(solteiros.Count)];
            var par = a is null ? null : solteiros.Where(b => b.Id != a.Id && b.Feminino != a.Feminino && !ParentesProximos(a, b)).OrderBy(_ => _sorteioFamilias.Next()).FirstOrDefault();
            if (a is not null && par is not null)
            {
                a.ConjugeId = par.Id; par.ConjugeId = a.Id;
                if (a.RivalId == par.Id) { a.RivalId = 0; par.RivalId = 0; }
                Anotar($"{a.NomeCompleto} e {par.NomeCompleto} se casaram na praça.", Em(a));
            }
        }

        // rivalidade
        if (livres.Count >= 2 && Habitantes.Count(h => h.RivalId != 0) / 2 < RivalidadesPermitidas && (_sorteioFamilias.Next(5) == 0 || HumorTrazRivalidade()))
        {
            var sem = livres.Where(h => h.RivalId == 0).ToList();
            var a = sem.Count == 0 ? null : sem[_sorteioFamilias.Next(sem.Count)];
            var b = a is null ? null : sem.Where(o => o.Id != a.Id && o.ConjugeId != a.Id && !ParentesProximos(a, o)).OrderBy(_ => _sorteioFamilias.Next()).FirstOrDefault();
            if (a is not null && b is not null)
            {
                a.RivalId = b.Id; b.RivalId = a.Id;
                Anotar($"{a.NomeCompleto} e {b.NomeCompleto} brigaram feio e agora são rivais.", Em(a));
            }
        }
    }

    internal void CuidarDasFamiliasParaTeste() => CuidarDasFamilias();

    /// <summary>Só para o teste: força um casamento e um filho do casal.</summary>
    internal (Habitante Mae, Habitante Pai, Habitante Filho) CasarEDarFilho()
    {
        var mae = Habitantes.First(h => Disponivel(h) && h.Feminino);
        var pai = Habitantes.First(h => Disponivel(h) && !h.Feminino && !ParentesProximos(mae, h));
        mae.ConjugeId = pai.Id; pai.ConjugeId = mae.Id;
        var filho = NovoHabitante(crianca: true, mae.Sobrenome);
        Habitantes.Add(filho);
        RegistrarFilho(mae, filho);
        return (mae, pai, filho);
    }
}
