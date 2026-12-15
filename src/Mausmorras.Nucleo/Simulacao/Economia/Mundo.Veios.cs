using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// A jazida visível: em volta de cada mina aberta há até <see cref="VeiosPorMina"/> células de veio (rocha com minério).
/// Conforme o minério acaba os veios somem, de fora para dentro e em passos de 10%, e viram rocha nua; ao zerar, sobra
/// só terra e um resto de entulho. Nada é guardado no save: tudo deriva de restante/inicial e das células do mapa.
/// </summary>
public sealed partial class Mundo
{
    internal const int VeiosPorMina = 10, RaioDoVeio = 2;

    /// <summary>As células que a jazida pode ocupar, da mais perto da mina (some por último) para a mais longe (some primeiro).
    /// Só entra o que hoje é pedra ou veio: o que é de outra coisa (casa, árvore, estrada) nunca é tocado.</summary>
    private List<Posicao> CelulasDoVeio(MapaDaMasmorra mapa, Deposito d)
    {
        var lista = new List<(Posicao P, int Dist, int Sorte)>();
        for (var x = d.X - RaioDoVeio; x <= d.X + RaioDoVeio; x++)
            for (var y = d.Y - RaioDoVeio; y <= d.Y + RaioDoVeio; y++)
            {
                if (x == d.X && y == d.Y) continue;
                if (x < 1 || y < 1 || x >= mapa.Largura - 1 || y >= mapa.Altura - 1) continue;
                if (mapa[x, y] is not (TipoDeCelula.Pedra or TipoDeCelula.Veio)) continue;
                lista.Add((new Posicao(x, y), Math.Max(Math.Abs(x - d.X), Math.Abs(y - d.Y)), SementeFixa(x, y)));
            }
        return lista.OrderBy(c => c.Dist).ThenBy(c => c.Sorte).ThenBy(c => c.P.X).ThenBy(c => c.P.Y).Take(VeiosPorMina).Select(c => c.P).ToList();
    }

    /// <summary>Quantos veios a mina deve ter agora: passos de 10% do que resta (100% = todos, 50% = metade, 10% = um, zerada = nenhum).</summary>
    internal static int VeiosQueDevemSobrar(int restante, int inicial, int capacidade)
    {
        if (restante <= 0 || inicial <= 0) return 0;
        var passo = Math.Min(10, (int)Math.Ceiling(10.0 * restante / inicial));
        return (capacidade * passo + 9) / 10;
    }

    /// <summary>Põe os veios da mina no estado certo para o que resta dela. Só escreve na célula que mudou (a rede só manda mudança).</summary>
    internal void AjustarVeios(Deposito d)
    {
        var mapa = Andares[0].Mapa;
        var celulas = CelulasDoVeio(mapa, d);
        var ficam = VeiosQueDevemSobrar(d.Restante, d.Inicial, celulas.Count);
        for (var i = 0; i < celulas.Count; i++)
            mapa[celulas[i].X, celulas[i].Y] = i < ficam ? TipoDeCelula.Veio : TipoDeCelula.Pedra;
    }

    /// <summary>Mina esgotada: os veios que sobraram viram rocha nua, com um resto de entulho espalhado.</summary>
    private void DesfazerVeios(Deposito d)
    {
        var mapa = Andares[0].Mapa;
        foreach (var p in CelulasDoVeio(mapa, d))
            mapa[p.X, p.Y] = SementeFixa(p.X, p.Y) % 4 == 0 ? TipoDeCelula.Entulho : TipoDeCelula.Pedra;
    }

    private void AjustarTodosOsVeios()
    {
        foreach (var d in _depositos.Where(d => d.Estado == EstadoDeDeposito.Aberto)) AjustarVeios(d);
    }
}
