using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Píer na margem do rio ou do lago, com um barco de pesca amarrado na ponta: pesca bem mais que o pescador a pé.</summary>
public sealed partial class Mundo
{
    private const int PrecoDoPier = 60, MaximoDePieres = 4, PescadoresPorPier = 10;

    private readonly List<Posicao> _pieres = new();

    /// <summary>Quantos píeres (cada um com um barco) existem na vila.</summary>
    public int Pieres => _pieres.Count;

    /// <summary>Calcula o que já existe no mapa; chamado ao carregar um save.</summary>
    private void ReconhecerBarcos()
    {
        _pieres.Clear();
        var mapa = Andares[0].Mapa;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Barco) _pieres.Add(new Posicao(x, y));
    }

    private static bool EhMargem(TipoDeCelula t) => t is TipoDeCelula.Grama or TipoDeCelula.Areia or TipoDeCelula.Terra or TipoDeCelula.Flor;

    /// <summary>
    /// Procura onde um píer cabe perto de <paramref name="p"/>: uma margem de terra e quatro células de água em linha
    /// (três de tábua e uma pro barco). Devolve a primeira célula de água e a direção em que o píer avança.
    /// </summary>
    private (Posicao Agua, Posicao Direcao)? AcharPier(Posicao p)
    {
        var mapa = Andares[0].Mapa;
        foreach (var d in Lados)
        {
            var agua = mapa[p.X, p.Y] == TipoDeCelula.Agua ? p : p + d;
            if (!EhMargem(mapa[agua.X - d.X, agua.Y - d.Y])) continue;
            if (Enumerable.Range(0, 4).All(i => mapa[agua.X + d.X * i, agua.Y + d.Y * i] == TipoDeCelula.Agua)) return (agua, d);
        }
        return null;
    }

    private bool ConstruirPier(Posicao p, bool jogador)
    {
        var quem = jogador ? "(você) " : "++ ";
        if (Pieres >= MaximoDePieres) { if (jogador) Anotar($"(você) A vila já tem {MaximoDePieres} píeres."); return false; }
        if (Madeira < PrecoDoPier) { if (jogador) Anotar($"(você) Falta madeira: o píer com barco custa {PrecoDoPier}."); return false; }
        if (AcharPier(p) is not var (agua, d)) { if (jogador) Anotar("(você) Não dá pra construir um píer ali: precisa de uma margem com água livre à frente."); return false; }

        var mapa = Andares[0].Mapa;
        for (var i = 0; i < 3; i++) mapa[agua.X + d.X * i, agua.Y + d.Y * i] = TipoDeCelula.Pier;
        var barco = new Posicao(agua.X + d.X * 3, agua.Y + d.Y * 3);
        mapa[barco.X, barco.Y] = TipoDeCelula.Barco;
        _pieres.Add(barco);
        Andares[0].Reconstruir();
        Madeira -= PrecoDoPier;
        Anotar(jogador ? "(você) Um píer com barco de pesca é construído na margem." : "++ A vila ergue um píer com barco de pesca: pescar fica mais farto.", Em(0, agua));
        return true;
    }

    /// <summary>Uma vez por dia: com pescadores e madeira de sobra, a vila ergue o próprio píer na margem mais perto da praça.</summary>
    private void ErguerPierDaVila()
    {
        if (Pieres >= MaximoDePieres || Madeira < PrecoDoPier + 120) return;
        if (Habitantes.Count(h => h.Oficio == Oficio.Pescador) < 6 + PescadoresPorPier * Pieres) return;

        var mapa = Andares[0].Mapa;
        var praca = Andares[0].Chegada;
        Posicao? melhor = null;
        var menor = int.MaxValue;
        for (var x = praca.X - 90; x <= praca.X + 90; x++)
            for (var y = praca.Y - 60; y <= praca.Y + 60; y++)
            {
                if (mapa[x, y] != TipoDeCelula.Agua) continue;
                var p = new Posicao(x, y);
                var d = Distancia(p, praca);
                if (d >= menor || _pieres.Any(b => Distancia(b, p) < 12) || AcharPier(p) is null) continue;
                (melhor, menor) = (p, d);
            }
        if (melhor is { } onde) ConstruirPier(onde, jogador: false);
    }

    /// <summary>Quem pesca de barco: uma parte fixa dos pescadores, que cresce com o número de píeres (até todos).</summary>
    private bool PodeUsarBarco(Habitante h) => Pieres > 0 && h.Andar == 0 && h.Id % 100 < Pieres * 34;

    /// <summary>Um ponto da margem onde dá pra construir um píer; serve ao teste.</summary>
    public Posicao? MargemParaPier()
    {
        var mapa = Andares[0].Mapa;
        var praca = Andares[0].Chegada;
        return Enumerable.Range(praca.X - 90, 181).SelectMany(x => Enumerable.Range(praca.Y - 60, 121).Select(y => new Posicao(x, y)))
            .Where(p => mapa[p.X, p.Y] == TipoDeCelula.Agua && AcharPier(p) is not null)
            .OrderBy(p => Distancia(p, praca)).Select(p => (Posicao?)p).FirstOrDefault();
    }
}
