using System.Reflection;
using System.Text.RegularExpressions;

namespace Mausmorras.Aplicativo;

/// <summary>Símbolo e cores das células, monstros, ofícios e obras: lidos dos MESMOS arquivos js do navegador (embutidos no programa).</summary>
sealed partial class Dados
{
    public readonly record struct Simbolo(char Letra, int Cor, string Nome, int Fundo = -1, int Mini = -1);

    public Dictionary<int, Simbolo> Celulas { get; } = new();
    public Dictionary<int, Simbolo> Monstros { get; } = new();
    public List<(string Nome, int Cor)> Oficios { get; } = new();
    public List<(char Letra, int Cor, string Nome)> Presas { get; } = new();
    /// <summary>As obras do menu "construir": rótulo (com o preço) e o tipo do comando.</summary>
    public List<(string Rotulo, string Tipo)> Obras { get; } = new();
    /// <summary>O que cada construção faz (por número da célula), para o menu de ordens.</summary>
    public Dictionary<int, string> Construcoes { get; } = new();
    /// <summary>As construções que a ordem "demolir" derruba (número da célula): o que se lê no aviso e quanta madeira volta.</summary>
    public Dictionary<int, (string Nome, int Madeira)> Demolivel { get; } = new();

    public static Dados Carregar()
    {
        var d = new Dados();
        var asm = typeof(Dados).Assembly;
        foreach (var nome in asm.GetManifestResourceNames().Where(n => n.StartsWith("dados/")).OrderBy(n => n, StringComparer.Ordinal))
            d.LerModulo(Ler(asm, nome));
        d.LerBase(Ler(asm, "dados.js"));
        return d;
    }

    private static string Ler(Assembly asm, string nome)
    {
        using var s = asm.GetManifestResourceStream(nome) ?? throw new InvalidOperationException("dados: falta " + nome);
        return new StreamReader(s).ReadToEnd();
    }

    public static int Cor(string hex) => Convert.ToInt32(hex.TrimStart('#'), 16);
    private static string Desfazer(string s) => s.Replace("\\\"", "\"").Replace("\\\\", "\\");

    [GeneratedRegex("""^celula\((\d+),\s*"((?:\\.|[^"\\])+)",\s*"(#[0-9a-fA-F]{6})",\s*"([^"]*)"(?:,\s*\{(.*)\})?\);""", RegexOptions.Multiline)]
    private static partial Regex Celula();
    [GeneratedRegex("""^monstro\((\d+),\s*"((?:\\.|[^"\\])+)",\s*"(#[0-9a-fA-F]{6})",\s*"([^"]*)"\);""", RegexOptions.Multiline)]
    private static partial Regex Monstro();

    private void LerModulo(string js)
    {
        foreach (Match m in Celula().Matches(js))
        {
            var extra = m.Groups[5].Value;
            int Campo(string nome) => Regex.Match(extra, nome + @":\s*""(#[0-9a-fA-F]{6})""") is { Success: true } c ? Cor(c.Groups[1].Value) : -1;
            Celulas[int.Parse(m.Groups[1].Value)] = new Simbolo(Desfazer(m.Groups[2].Value)[0], Cor(m.Groups[3].Value), m.Groups[4].Value, Campo("fundo"), Campo("mini"));
        }
        foreach (Match m in Monstro().Matches(js))
            Monstros[int.Parse(m.Groups[1].Value)] = new Simbolo(Desfazer(m.Groups[2].Value)[0], Cor(m.Groups[3].Value), m.Groups[4].Value);
    }

    private void LerBase(string js)
    {
        HashSet<string>? lotes = null;
        if (Regex.Match(js, @"const CONSTRUCOES = \{(.*?)\};", RegexOptions.Singleline) is { Success: true } construcoes)
            foreach (Match m in Regex.Matches(construcoes.Groups[1].Value, @"(\d+):'([^']*)'")) Construcoes[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value;
        var nomesDemolivel = new Dictionary<int, string>();
        foreach (var linha in js.Split('\n'))
        {
            if (linha.StartsWith("const OFICIOS"))
                foreach (Match m in Regex.Matches(linha, @"\['([^']+)','(#[0-9a-fA-F]{6})'\]")) Oficios.Add((m.Groups[1].Value, Cor(m.Groups[2].Value)));
            else if (linha.StartsWith("const PRESAS"))
                foreach (Match m in Regex.Matches(linha, @"\['(.)','(#[0-9a-fA-F]{6})','([^']+)'")) Presas.Add((m.Groups[1].Value[0], Cor(m.Groups[2].Value), m.Groups[3].Value));
            else if (linha.StartsWith("const MODOS"))
                foreach (Match m in Regex.Matches(linha, @"\['([^']+)','([a-z]+)'\]")) Obras.Add((m.Groups[1].Value, m.Groups[2].Value));
            else if (linha.StartsWith("const DEMOLIVEL"))
                foreach (Match m in Regex.Matches(linha, @"(\d+):'([^']+)'")) nomesDemolivel[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value;
            else if (linha.StartsWith("const PRECO_DEMOLIR"))
                foreach (Match m in Regex.Matches(linha, @"(\d+):(\d+)")) Demolivel[int.Parse(m.Groups[1].Value)] = (nomesDemolivel[int.Parse(m.Groups[1].Value)], int.Parse(m.Groups[2].Value));
            else if (linha.StartsWith("const LOTES"))
                lotes = Regex.Matches(linha, @"(\w+):\[").Select(m => m.Groups[1].Value).ToHashSet();
        }
        // só as obras que têm lote (as outras entradas de MODOS são ferramentas do mouse: selecionar, grupo, ordenar)
        if (lotes is not null) Obras.RemoveAll(o => !lotes.Contains(o.Tipo));
    }

    public string NomeDaCelula(int v) => v == 255 ? "Inexplorado" : Celulas.TryGetValue(v, out var s) ? s.Nome : "Chão";
}
