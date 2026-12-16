using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Geracao;

internal static class ConectividadeDeMapa
{
    public static void GarantirAlcancavel(MapaDaMasmorra mapa, Posicao origem, IEnumerable<Posicao> destinosObrigatorios, Random random, int larguraCorredor)
    {
        var alcancaveis = CalcularAlcancaveis(mapa, origem);

        foreach (var destino in destinosObrigatorios)
        {
            if (alcancaveis.Contains(destino))
                continue;

            EscavarCorredor(mapa, destino, origem, random, larguraCorredor, permitirEscombros: false);
            alcancaveis = CalcularAlcancaveis(mapa, origem);
        }
    }

    public static HashSet<Posicao> CalcularAlcancaveis(MapaDaMasmorra mapa, Posicao origem)
    {
        var visitado = new HashSet<Posicao> { origem };
        var fila = new Queue<Posicao>();
        fila.Enqueue(origem);

        while (fila.Count > 0)
        {
            var p = fila.Dequeue();
            foreach (var lado in Posicao.Lados)
            {
                var vizinho = p + lado;
                if (visitado.Contains(vizinho) || !mapa.EhCaminhavel(vizinho))
                    continue;

                visitado.Add(vizinho);
                fila.Enqueue(vizinho);
            }
        }

        return visitado;
    }

    public static void EscavarCorredor(MapaDaMasmorra mapa, Posicao de, Posicao para, Random random, int largura, bool permitirEscombros = true)
    {
        if (random.Next(2) == 0)
        {
            Escavar(mapa, horizontal: true, de.X, para.X, de.Y, largura, random, permitirEscombros);
            Escavar(mapa, horizontal: false, de.Y, para.Y, para.X, largura, random, permitirEscombros);
        }
        else
        {
            Escavar(mapa, horizontal: false, de.Y, para.Y, de.X, largura, random, permitirEscombros);
            Escavar(mapa, horizontal: true, de.X, para.X, para.Y, largura, random, permitirEscombros);
        }
    }

    /// <summary>Um trecho reto do corredor, de <paramref name="a1"/> a <paramref name="a2"/> ao longo do eixo (x se horizontal) e centrado em <paramref name="fixo"/> no outro.</summary>
    private static void Escavar(MapaDaMasmorra mapa, bool horizontal, int a1, int a2, int fixo, int largura, Random random, bool permitirEscombros)
    {
        var metade = largura / 2;
        for (var a = Math.Min(a1, a2); a <= Math.Max(a1, a2); a++)
            for (var lado = -metade; lado < largura - metade; lado++)
            {
                var celula = EscolherCelulaDoCorredor(lado, random, permitirEscombros);
                if (horizontal) mapa[a, fixo + lado] = celula; else mapa[fixo + lado, a] = celula;
            }
    }

    private static TipoDeCelula EscolherCelulaDoCorredor(int offsetLateral, Random random, bool permitirEscombros)
    {
        // a linha central do corredor (offset 0) nunca vira obstáculo, garantindo que o mapa continue sempre conectado
        if (!permitirEscombros || offsetLateral == 0 || random.NextDouble() > 0.18)
            return TipoDeCelula.Chao;

        return random.NextDouble() < 0.5 ? TipoDeCelula.Entulho : TipoDeCelula.Pedra;
    }
}
