using System.IO.Compression;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

/// <summary>O mapa de um andar numa versão: as células como a rede as vê e, só quando alguém pede, essas células comprimidas (feitas uma vez e guardadas).</summary>
sealed class MapaPronto(int epoca, int versao, byte[] celulas)
{
    private byte[]? _comprimido;

    public int Epoca { get; } = epoca;
    public int Versao { get; } = versao;
    public byte[] Celulas { get; } = celulas;

    /// <summary>Formato "deflate" com cabeçalho zlib: o navegador abre com DecompressionStream('deflate').</summary>
    public byte[] Comprimido()
    {
        lock (this)
        {
            if (_comprimido is not null) return _comprimido;
            using var saida = new MemoryStream();
            using (var z = new ZLibStream(saida, CompressionLevel.Optimal, true)) z.Write(Celulas);
            return _comprimido = saida.ToArray();
        }
    }

    /// <summary>A mensagem binária do mapa inteiro: andar, época e versão (três inteiros de 4 bytes) e depois as células comprimidas.</summary>
    public byte[] Mensagem(int andar)
    {
        var dados = Comprimido();
        var mensagem = new byte[12 + dados.Length];
        BitConverter.TryWriteBytes(mensagem.AsSpan(0, 4), andar);
        BitConverter.TryWriteBytes(mensagem.AsSpan(4, 4), Epoca);
        BitConverter.TryWriteBytes(mensagem.AsSpan(8, 4), Versao);
        dados.CopyTo(mensagem, 12);
        return mensagem;
    }
}

/// <summary>Guarda o último <see cref="MapaPronto"/> de cada andar enquanto o mapa não mudou: vários navegadores (ou o mesmo, voltando) não refazem nem recomprimem.</summary>
sealed class CacheDoMapa
{
    private readonly Dictionary<int, MapaPronto> _porAndar = new();

    /// <summary>Chamar com o mundo parado (dentro da trava).</summary>
    public MapaPronto Obter(Mundo mundo, int andar)
    {
        var a = mundo.Andares[Math.Clamp(andar, 0, mundo.Andares.Count - 1)];
        var versao = a.Mapa.Versao;
        if (_porAndar.TryGetValue(andar, out var guardado) && guardado.Epoca == mundo.Epoca && guardado.Versao == versao) return guardado;
        var pronto = new MapaPronto(mundo.Epoca, versao, Quadro.Celulas(a));
        _porAndar[andar] = pronto;
        return pronto;
    }

    /// <summary>Quem a versão atual é, sem montar nada. Chamar com o mundo parado.</summary>
    public static (int Epoca, int Versao) VersaoDe(Mundo mundo, int andar) =>
        (mundo.Epoca, mundo.Andares[Math.Clamp(andar, 0, mundo.Andares.Count - 1)].Mapa.Versao);
}

enum TipoDeEnvio { Nada, Completo, Mudancas }

/// <summary>O que mandar do mapa neste quadro: nada, o mapa inteiro, ou só os pares índice/valor das células que mudaram.</summary>
readonly record struct EnvioDoMapa(TipoDeEnvio Tipo, MapaPronto? Mapa = null, int[]? Mudancas = null);

static class Mapas
{
    /// <summary>Quantas células mudadas ainda compensam mandar como lista (acima disso o mapa inteiro comprimido sai mais barato).</summary>
    public const int LimiteDeCelulas = 40000;

    /// <summary>Pares índice/valor do que mudou de <paramref name="antes"/> para <paramref name="atual"/>; <c>null</c> se mudou mais que o limite.</summary>
    public static int[]? Diferencas(byte[] antes, byte[] atual, int limite = LimiteDeCelulas)
    {
        var lista = new List<int>();
        for (var i = 0; i < atual.Length; i++)
            if (atual[i] != antes[i])
            {
                if (lista.Count / 2 >= limite) return null;
                lista.Add(i); lista.Add(atual[i]);
            }
        return lista.ToArray();
    }
}
