using System.Reflection;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

/// <summary>
/// Marca um método de Quadro.Assunto.cs que entrega um campo extra do quadro: <c>static object? Nome(Mundo mundo, int andar, bool completo)</c>.
/// O campo chega ao navegador como <c>estado.&lt;nome&gt;</c> (rede.js espalha o <c>extras</c> no estado). Módulo novo = arquivo novo.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
sealed class CampoDoQuadroAttribute(string nome) : Attribute
{
    public string Nome { get; } = nome;
}

static partial class Quadro
{
    private static readonly Lazy<(string Nome, Func<Mundo, int, bool, object?> Ler)[]> _campos = new(() =>
        typeof(Quadro).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(m => (Metodo: m, Marca: m.GetCustomAttribute<CampoDoQuadroAttribute>()))
            .Where(p => p.Marca is not null)
            .OrderBy(p => p.Marca!.Nome, StringComparer.Ordinal)
            .Select(p => (p.Marca!.Nome, p.Metodo.CreateDelegate<Func<Mundo, int, bool, object?>>()))
            .ToArray());

    internal static IEnumerable<string> NomesDosCampos => _campos.Value.Select(c => c.Nome);

    private static Dictionary<string, object?> Extras(Mundo mundo, int andar, bool completo)
    {
        var extras = new Dictionary<string, object?>();
        foreach (var (nome, ler) in _campos.Value) extras[nome] = ler(mundo, andar, completo);
        return extras;
    }
}
