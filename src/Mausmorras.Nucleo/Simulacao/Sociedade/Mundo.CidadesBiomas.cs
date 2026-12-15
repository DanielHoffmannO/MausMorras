using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Cidade em cima de bioma: em vez da clareira de grama, o chão da cidade (e do anel em volta) é o do bioma onde ela está.
/// Só vale para mundo novo (o bioma é pintado depois que as cidades nascem). A borda é a mesma do bioma: irregular, sem círculo perfeito.
/// </summary>
public sealed partial class Mundo
{
    /// <summary>A cidade cuja zona (elipse de 38 por 27, a mesma que antes protegia a clareira) contém a célula.</summary>
    private Cidade? CidadeNaZona(int x, int y)
    {
        foreach (var c in Cidades)
        {
            double dx = (x - c.X) / 38.0, dy = (y - c.Y) / 27.0;
            if (dx * dx + dy * dy < 1) return c;
        }
        return null;
    }

    /// <summary>
    /// O que o bioma põe numa célula da zona de uma cidade: sempre chão do bioma. Árvore/enfeite do bioma só fora da clareira
    /// (e ralo, pra não fechar a cidade); dentro dela fica chão limpo.
    /// </summary>
    private static TipoDeCelula CelulaDeCidadeNoBioma(Bioma b, Cidade c, int x, int y, int sal)
    {
        var celula = CelulaDoBioma(b, x, y, sal);
        if (!ObstaculoDoBioma(b, celula)) return celula;
        double dx = (x - c.X) / 26.0, dy = (y - c.Y) / 17.0;
        var dentro = dx * dx + dy * dy <= 1;
        return !dentro && SementeFixa(x, y) % 3 == 0 ? celula : ChaoLimpoDoBioma(celula);
    }

    /// <summary>O chão que fica no lugar do obstáculo do bioma (derrubado, limpo).</summary>
    private static TipoDeCelula ChaoLimpoDoBioma(TipoDeCelula c) => c switch
    {
        TipoDeCelula.Cacto => TipoDeCelula.Duna,
        TipoDeCelula.MataDensa => TipoDeCelula.Cipo,
        TipoDeCelula.CogumeloGigante => TipoDeCelula.Micelio,
        TipoDeCelula.Pinheiro => TipoDeCelula.Tundra,
        TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos => TipoDeCelula.TerraCorrompida,
        TipoDeCelula.CristalSagrado => TipoDeCelula.ChaoSagrado,
        _ => c
    };

    /// <summary>Chão e obstáculo de bioma (menos o oásis): uma cidade em bioma constrói em cima.</summary>
    private static bool ChaoDeBioma(TipoDeCelula c) => c >= TipoDeCelula.Duna && c <= TipoDeCelula.FlorBrilhante && c != TipoDeCelula.Oasis;
}
