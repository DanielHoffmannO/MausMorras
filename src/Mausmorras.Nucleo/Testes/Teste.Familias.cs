using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Casamentos, rivalidades e linhagens.</summary>
    [Prova(80, "familias")]
    private static void ProvarFamilias(Mundo m)
    {
        var xp = m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000);
        var casou = false; var brigou = false;
        for (var i = 0; i < 300 && !(casou && brigou); i++)
        {
            m.CuidarDasFamiliasParaTeste();
            casou |= m.Cronica.Any(c => c.Contains("se casaram"));
            brigou |= m.Cronica.Any(c => c.Contains("são rivais"));
        }
        if (!casou) throw new Exception("família: ninguém se casou");
        if (!brigou) throw new Exception("família: nenhuma rivalidade");
        foreach (var h in m.Habitantes.Where(h => h.ConjugeId != 0))
            if (m.Parente(h.ConjugeId) is not { } c || c.ConjugeId != h.Id || c.Feminino == h.Feminino) throw new Exception("família: casamento sem volta");
        foreach (var h in m.Habitantes.Where(h => h.RivalId != 0))
            if (m.Parente(h.RivalId) is not { } r || r.RivalId != h.Id || r.Id == h.ConjugeId) throw new Exception("família: rivalidade sem volta");
        // o efeito só vale para rival que está na vila: põe os rivais na vila e dá alguns dias para a experiência subir
        foreach (var r in m.Habitantes.Where(h => h.RivalId != 0)) { r.Andar = 0; r.Expedicao = false; if (r.Vida <= 0) r.Vida = 1; }
        xp = m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000);
        for (var i = 0; i < 5; i++) m.CuidarDasFamiliasParaTeste();
        if (m.Habitantes.Sum(h => h.Experiencia + h.Nivel * 1000) <= xp) throw new Exception("família: a rivalidade não teve efeito");

        var (mae, pai, filho) = m.CasarEDarFilho();
        if (filho.MaeId != mae.Id || filho.PaiId != pai.Id) throw new Exception("família: filho sem pais");
        var viva = m.Habitantes.Count(h => h.ConjugeId != 0);
        m.Habitantes.Remove(pai);
        m.CuidarDasFamiliasParaTeste();
        if (mae.ConjugeId != 0 && mae.ConjugeId == pai.Id) throw new Exception("família: viúva continua casada");
        Console.WriteLine($"famílias ok · {viva} pessoas casadas · {m.Habitantes.Count(h => h.RivalId != 0)} rivais");
    }
}
