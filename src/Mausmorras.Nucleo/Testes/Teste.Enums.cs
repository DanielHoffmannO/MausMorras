using System.Text.RegularExpressions;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Os números dos enums são o contrato com o save e com o cliente: sem número repetido (dois módulos disputando o mesmo),
    /// e todo tipo de célula e toda espécie tem a sua linha em wwwroot/js/dados/*.js, sem linha repetida ou sobrando.
    /// </summary>
    [Prova(5, "enums")]
    private static void ProvarEnums()
    {
        void SemRepetido<T>(string nome) where T : struct, Enum
        {
            var repetidos = Enum.GetValues<T>().GroupBy(v => Convert.ToInt32(v)).Where(g => g.Count() > 1).ToList();
            if (repetidos.Count > 0) throw new Exception($"enums: {nome} com número repetido: " + string.Join("; ", repetidos.Select(g => $"{g.Key} = {string.Join("/", g)}")));
        }
        SemRepetido<Especie>("Especie");
        SemRepetido<TipoDeCelula>("TipoDeCelula");
        SemRepetido<Alvo>("Alvo");
        if (Enum.GetValues<TipoDeCelula>().Any(c => (int)c is < 0 or >= 255)) throw new Exception("enums: célula fora de 0..254 (255 é 'não explorada')");
        if (Enum.GetValues<Especie>().Any(e => (int)e >= Quadro.VarianteAlfa)) throw new Exception("enums: espécie colide com os ids de variante (100+)");

        var pasta = Path.Combine(AppContext.BaseDirectory, "wwwroot", "js", "dados");
        if (!Directory.Exists(pasta)) { Console.WriteLine("enums ok · números únicos (dados do cliente não conferidos: pasta " + pasta + " não existe)"); return; }
        var texto = string.Concat(Directory.GetFiles(pasta, "*.js").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllText));
        List<int> Ids(string funcao) => Regex.Matches(texto, @"^\s*" + funcao + @"\((\d+),", RegexOptions.Multiline).Select(m => int.Parse(m.Groups[1].Value)).ToList();
        var celulas = Ids("celula");
        var monstros = Ids("monstro");
        foreach (var (nome, ids) in new[] { ("celula", celulas), ("monstro", monstros) })
        {
            var dobrados = ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (dobrados.Count > 0) throw new Exception($"enums: dados do cliente com {nome}() repetido: " + string.Join(", ", dobrados));
        }
        var semCelula = Enum.GetValues<TipoDeCelula>().Where(c => !celulas.Contains((int)c)).ToList();
        if (semCelula.Count > 0) throw new Exception("enums: célula sem linha em js/dados: " + string.Join(", ", semCelula));
        var semMonstro = Enum.GetValues<Especie>().Where(e => !monstros.Contains((int)e)).ToList();
        if (semMonstro.Count > 0) throw new Exception("enums: espécie sem linha em js/dados: " + string.Join(", ", semMonstro));
        var sobra = celulas.Where(i => !Enum.IsDefined(typeof(TipoDeCelula), i)).Concat(monstros.Where(i => i != Quadro.VarianteAlfa && !Enum.IsDefined(typeof(Especie), i))).ToList();
        if (sobra.Count > 0) throw new Exception("enums: linha em js/dados sem enum: " + string.Join(", ", sobra));
        Console.WriteLine($"enums ok · {celulas.Count} células e {monstros.Count} monstros no cliente, números únicos");
    }
}
