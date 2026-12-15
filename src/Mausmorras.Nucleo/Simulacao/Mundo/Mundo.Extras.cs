using System.Reflection;
using System.Text.Json;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Marca os dois métodos de um módulo que guarda estado no save sem mexer no record <c>Salvo</c>:
/// um <c>object Gravar...()</c> (devolve um record pequeno só do módulo) e um <c>void Carregar...(JsonElement? dados, Salvo legado)</c>.
/// O nome do módulo é a chave no dicionário <c>Extras</c> do save. Os dois métodos de um módulo usam o mesmo nome.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
sealed class ModuloSalvoAttribute(string nome) : Attribute
{
    public string Nome { get; } = nome;
}

/// <summary>Ponto de extensão do save: cada módulo grava e lê os próprios dados por nome, num arquivo próprio (Mundo.Assunto.cs).</summary>
public sealed partial class Mundo
{
    private static readonly Lazy<(string Nome, MethodInfo? Gravar, MethodInfo? Carregar)[]> _modulosSalvos = new(() =>
        typeof(Mundo).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(m => (Metodo: m, Marca: m.GetCustomAttribute<ModuloSalvoAttribute>()))
            .Where(p => p.Marca is not null)
            .GroupBy(p => p.Marca!.Nome, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key,
                g.Select(p => p.Metodo).SingleOrDefault(m => m.ReturnType != typeof(void)),
                g.Select(p => p.Metodo).SingleOrDefault(m => m.ReturnType == typeof(void))))
            .ToArray());

    /// <summary>Nomes dos módulos que gravam no <c>Extras</c> (os testes conferem que cada um tem os dois métodos).</summary>
    internal static IEnumerable<(string Nome, bool Completo)> ModulosSalvos =>
        _modulosSalvos.Value.Select(m => (m.Nome, m.Gravar is not null && m.Carregar is not null));

    private Dictionary<string, JsonElement> GravarExtras()
    {
        var extras = new Dictionary<string, JsonElement>(); // em ordem de nome: o save sai sempre igual
        foreach (var (nome, gravar, _) in _modulosSalvos.Value)
            if (gravar is not null) extras[nome] = JsonSerializer.SerializeToElement(gravar.Invoke(this, null), gravar.ReturnType);
        return extras;
    }

    /// <summary>Chama o Carregar de cada módulo; save sem o módulo (formato antigo) entrega <c>null</c> e o módulo lê o <paramref name="legado"/>.</summary>
    private void CarregarExtras(Salvo legado)
    {
        foreach (var (nome, _, carregar) in _modulosSalvos.Value)
        {
            if (carregar is null) continue;
            JsonElement? dados = legado.Extras is { } e && e.TryGetValue(nome, out var valor) ? valor : null;
            carregar.Invoke(this, [dados, legado]);
        }
    }

    /// <summary>Lê os dados de um módulo; <c>null</c> se o save não tem (save antigo).</summary>
    private static T? LerExtra<T>(JsonElement? dados) where T : class => dados is { } d ? d.Deserialize<T>() : null;
}
