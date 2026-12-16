using System.Text;
using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Testes;

/// <summary>Atalhos que as provas repetiam: avançar N ciclos e ir e voltar do save em JSON (para editar o save como um save antigo).</summary>
static class Ajudas
{
    /// <summary>Avança <paramref name="ciclos"/> ciclos seguidos.</summary>
    public static void Avancar(this Mundo mundo, int ciclos)
    {
        for (var i = 0; i < ciclos; i++) mundo.Avancar();
    }

    /// <summary>Um save já gravado (bytes) como objeto JSON editável.</summary>
    public static JsonObject SalvoComoJson(byte[] salvo) => JsonNode.Parse(salvo)!.AsObject();

    /// <summary>O save do mundo como objeto JSON editável.</summary>
    public static JsonObject SalvoComoJson(Mundo mundo) => SalvoComoJson(mundo.Salvar());

    /// <summary>
    /// Faz o save parecer de antes de uma masmorra existir: tira os últimos <paramref name="andares"/> andares (com monstros e acampamentos)
    /// e apaga da vila as descidas e as entradas nas <paramref name="bocas"/> (as células viram grama).
    /// </summary>
    public static void TirarMasmorraDoSave(JsonObject save, int andares, params Posicao[] bocas)
    {
        foreach (var chave in new[] { "Andares", "Monstros", "Acampamentos" })
            for (var k = 0; k < andares; k++) save[chave]!.AsArray().RemoveAt(save[chave]!.AsArray().Count - 1);
        var vila = save["Andares"]![0]!;
        var descidas = vila["Descidas"]!.AsArray();
        foreach (var boca in bocas)
            for (var k = descidas.Count - 1; k >= 0; k--)
                if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == boca.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == boca.Y) descidas.RemoveAt(k);
        var celulas = Convert.FromBase64String(vila["Celulas"]!.GetValue<string>());
        foreach (var boca in bocas) celulas[boca.Y * Mundo.LarguraPadrao + boca.X] = (byte)TipoDeCelula.Grama;
        vila["Celulas"] = Convert.ToBase64String(celulas);
    }

    /// <summary>Carrega um mundo de um save em JSON (o inverso de <see cref="SalvoComoJson"/>).</summary>
    public static Mundo CarregarJson(JsonNode save, int semente) => Mundo.Carregar(Encoding.UTF8.GetBytes(save.ToJsonString()), semente);
}
