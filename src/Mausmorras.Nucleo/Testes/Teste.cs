using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

/// <summary>
/// Marca uma prova: método estático de <see cref="Teste"/> sem parâmetros ou com um <see cref="Mundo"/> (o mundo compartilhado).
/// As provas rodam em ordem crescente de <paramref name="Ordem"/> (empate: pelo nome). Acrescentar uma prova = um arquivo novo
/// Testes/Teste.Assunto.cs; nenhum arquivo compartilhado muda. Faixas de ordem: ver ARQUITETURA.md.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
sealed class ProvaAttribute(int ordem, string nome) : Attribute
{
    public int Ordem { get; } = ordem;
    public string Nome { get; } = nome;
}

/// <summary>Roda a simulação sem tela, pra conferir equilíbrio e desempenho (docker build --target teste).</summary>
static partial class Teste
{
    /// <summary>Acha todas as provas marcadas com [Prova] e roda em ordem; a primeira que falhar derruba o teste com a exceção original.</summary>
    private static void RodarProvas(Mundo mundo)
    {
        var provas = typeof(Teste).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(m => (Metodo: m, Marca: m.GetCustomAttribute<ProvaAttribute>()))
            .Where(p => p.Marca is not null)
            .OrderBy(p => p.Marca!.Ordem).ThenBy(p => p.Marca!.Nome, StringComparer.Ordinal)
            .ToList();
        var repetidas = provas.GroupBy(p => (p.Marca!.Ordem, p.Marca.Nome)).FirstOrDefault(g => g.Count() > 1);
        if (repetidas is not null) throw new InvalidOperationException($"prova repetida: {repetidas.Key.Ordem} {repetidas.Key.Nome}");
        foreach (var (metodo, marca) in provas)
        {
            var parametros = metodo.GetParameters();
            object?[] argumentos = parametros.Length == 0 ? [] : parametros is [{ ParameterType: var t }] && t == typeof(Mundo) ? [mundo] : throw new InvalidOperationException($"prova {marca!.Nome}: assinatura não aceita");
            try { metodo.Invoke(null, argumentos); }
            catch (TargetInvocationException e) when (e.InnerException is not null) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
        }
        Console.WriteLine($"provas ok · {provas.Count} provas descobertas: " + string.Join(", ", provas.Select(p => p.Marca!.Nome)));
    }

    public static void Rodar(int ciclos)
    {
        if (FerramentasDeSave(ciclos) || MedirMundoGrande()) return;
        MedirTamanho();
        if (ciclos <= 0) return; // "--teste 0": só as medidas
        var mundo = new Mundo(1);
        RodarProvas(mundo);
        var relogio = Stopwatch.StartNew();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Console.WriteLine("perfil ms: " + string.Join(" ", new[] { "campos", "tempo", "caravanas", "gente", "monstros", "reabastecer", "evoluir", "resto" }.Select((n, i) => $"{n} {Mundo.Perfil[i] * 1000 / Stopwatch.Frequency}")));
        var antes = new Dictionary<int, (int, Posicao)>();

        for (var i = 1; i <= ciclos; i++)
        {
            var amostra = i % 1000 == 0;
            if (amostra) antes = mundo.Habitantes.ToDictionary(h => h.Id, h => (h.Andar, h.Posicao));
            mundo.Avancar();
            if (!amostra) continue;

            Imprimir(mundo, antes, relogio.Elapsed.TotalMilliseconds / i);
        }
    }

    private static void Imprimir(Mundo mundo, Dictionary<int, (int, Posicao)> antes, double msPorCiclo)
    {
        var gente = mundo.Habitantes;
        var parados = gente.Count(h => antes.TryGetValue(h.Id, out var a) && a == (h.Andar, h.Posicao));
        var explorado = string.Join("/", mundo.Andares.Skip(1).Select(a => $"{100 * a.TotalExplorado / a.TotalCaminhavel}"));
        Console.WriteLine(string.Join(" ",
            $"dia {mundo.Dia,3} {mundo.Estacao,-9}",
            $"vivos {gente.Count,3} (crianças {gente.Count(h => h.Crianca),2}, guerreiras {gente.Count(h => h.Oficio == Oficio.Guerreira),2})",
            $"mortes {mundo.Mortes,4} nasc {mundo.Nascimentos,3}",
            $"comida {mundo.Comida,5} madeira {mundo.Madeira,5} tesouro {mundo.Tesouro,6}",
            $"casas {mundo.Casas,3} era {mundo.Era,-12} arena {(mundo.TemArena ? 's' : 'n')} mercado {(mundo.TemMercado ? 's' : 'n')}",
            $"exped {gente.Count(h => h.Expedicao)} explorado {explorado}%",
            $"invasões {mundo.Invasoes,2} chefes {mundo.ChefesAbatidos} dragão {(mundo.TemDragaoVivo ? "vivo" : "morto")} mata {mundo.Monstros[0].Count(m => m.EhSelvagem)}",
            $"nívelMáx {gente.Max(h => h.Nivel),2} parados {parados,3} {msPorCiclo:0.0}ms/ciclo"));
    }
}
