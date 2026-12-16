using System.IO.Compression;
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

    /// <summary>
    /// Conta as células de bioma da vila (do tipo <paramref name="aPartirDe"/> em diante, sem os veios) e quantas caem em cima da vila
    /// (e das cidades, se <paramref name="comCidades"/>): um bioma não pode cobrir a praça.
    /// </summary>
    public static (Dictionary<TipoDeCelula, int> Cont, int Perto) ContarBioma(Mundo mundo, TipoDeCelula aPartirDe, bool comCidades)
    {
        var vila = mundo.Andares[0];
        var mapa = vila.Mapa;
        var cont = new Dictionary<TipoDeCelula, int>();
        var perto = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var c = mapa[x, y];
                if (c < aPartirDe || c == TipoDeCelula.Veio) continue;
                cont[c] = cont.GetValueOrDefault(c) + 1;
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1 || comCidades && mundo.Cidades.Any(k => ((x - k.X) / 38.0) * ((x - k.X) / 38.0) + ((y - k.Y) / 27.0) * ((y - k.Y) / 27.0) < 1)) perto++;
            }
        return (cont, perto);
    }

    /// <summary>Confere (olhando uma célula a cada <paramref name="passoX"/> x <paramref name="passoY"/>) que os obstáculos de bioma <paramref name="tipos"/> não deixam passar.</summary>
    public static void ConferirQueBloqueia(MapaDaMasmorra mapa, string prova, int passoX, int passoY, params TipoDeCelula[] tipos)
    {
        foreach (var t in tipos)
            for (var x = 0; x < mapa.Largura; x += passoX)
                for (var y = 0; y < mapa.Altura; y += passoY)
                    if (mapa[x, y] == t && mapa.EhCaminhavel(x, y)) throw new Exception($"{prova}: {t} deveria bloquear");
    }

    /// <summary>Todas as posições do mapa, coluna por coluna (a mesma ordem dos laços de x e y).</summary>
    public static IEnumerable<Posicao> Posicoes(this MapaDaMasmorra mapa) =>
        Enumerable.Range(0, mapa.Largura).SelectMany(x => Enumerable.Range(0, mapa.Altura).Select(y => new Posicao(x, y)));

    /// <summary>Lê um fluxo gzip inteiro (o arquivo do save) e devolve os bytes crus.</summary>
    public static byte[] Descomprimir(Stream gz)
    {
        using var origem = new GZipStream(gz, CompressionMode.Decompress);
        using var memoria = new MemoryStream();
        origem.CopyTo(memoria);
        return memoria.ToArray();
    }

    /// <summary>Quanto o save ocupa depois de comprimido do jeito que o Relogio grava (gzip rápido).</summary>
    public static long TamanhoComprimido(byte[] dados)
    {
        using var saida = new MemoryStream();
        using (var z = new GZipStream(saida, CompressionLevel.Fastest, true)) z.Write(dados);
        return saida.Length;
    }

    /// <summary>Carrega um mundo de um save em JSON (o inverso de <see cref="SalvoComoJson"/>).</summary>
    public static Mundo CarregarJson(JsonNode save, int semente) => Mundo.Carregar(Encoding.UTF8.GetBytes(save.ToJsonString()), semente);
}
