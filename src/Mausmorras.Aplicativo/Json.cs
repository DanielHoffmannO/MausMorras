using System.Text.Json;

namespace Mausmorras.Aplicativo;

/// <summary>Leitura tolerante do quadro (o mesmo JSON do navegador): campo que falta vira valor padrão.</summary>
static class J
{
    public static JsonElement? Campo(this JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind != JsonValueKind.Null ? v : null;

    public static int Int(this JsonElement e, string nome, int padrao = 0) => e.Campo(nome) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out var n) ? n : padrao;
    public static string Texto(this JsonElement e, string nome, string padrao = "") => e.Campo(nome) is { ValueKind: JsonValueKind.String } v ? v.GetString() ?? padrao : padrao;
    public static bool Bool(this JsonElement e, string nome) => e.Campo(nome) is { ValueKind: JsonValueKind.True };
    public static IEnumerable<JsonElement> Lista(this JsonElement e, string nome) => e.Campo(nome) is { ValueKind: JsonValueKind.Array } v ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
    public static int Item(this JsonElement e, int i, int padrao = 0) => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > i && e[i].TryGetInt32(out var n) ? n : padrao;
    /// <summary>Campo de um módulo (o navegador espalha <c>extras</c> no estado).</summary>
    public static JsonElement? Extra(this JsonElement e, string nome) => e.Campo(nome) ?? e.Campo("extras")?.Campo(nome);
}
