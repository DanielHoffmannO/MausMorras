using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Monstros grandes da mata: o corpo ocupa um quadrado de células (âncora no canto superior esquerdo).</summary>
public sealed partial class Mundo
{
    /// <summary>O quadrado inteiro cabe no mapa e só pisa em chão livre?</summary>
    internal bool Cabe(Andar andar, Posicao p, int lado)
    {
        for (var dx = 0; dx < lado; dx++)
            for (var dy = 0; dy < lado; dy++)
                if (!andar.Mapa.EhCaminhavel(p.X + dx, p.Y + dy)) return false;
        return true;
    }

    /// <summary>
    /// Dá ao monstro o corpo da espécie (só na mata). Se não cabe onde está, procura o lugar mais perto onde caiba;
    /// se não achar, fica pequeno (1x1) em vez de ficar preso ou fora do mapa. Sem sorteio: o save carrega igual.
    /// </summary>
    internal void Encorpar(Monstro m, int andarIndice)
    {
        m.Lado = andarIndice == 0 ? Monstro.LadoDaEspecie(m.Especie) : 1;
        m.Preso = 0;
        if (m.Lado == 1 || Cabe(Andares[andarIndice], m.Posicao, m.Lado)) return;
        if (!AcharLugarParaCorpo(m, andarIndice, 8)) m.Lado = 1;
    }

    private bool AcharLugarParaCorpo(Monstro m, int andarIndice, int alcance)
    {
        var andar = Andares[andarIndice];
        for (var raio = 1; raio <= alcance; raio++)
            for (var dy = -raio; dy <= raio; dy++)
                for (var dx = -raio; dx <= raio; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != raio) continue;
                    var p = m.Posicao + new Posicao(dx, dy);
                    if (!Cabe(andar, p, m.Lado)) continue;
                    if (andarIndice == 0 && !m.Invasor && m.EhSelvagem && PerigoDaVila(p + new Posicao(m.Lado / 2, m.Lado / 2))) continue;
                    m.Posicao = p;
                    return true;
                }
        return false;
    }

    /// <summary>Um passo de monstro grande: persegue pela borda do corpo e tenta os outros lados se o caminho estiver fechado.</summary>
    private void AndarGrande(Monstro m, Habitante? presa, int distancia, int n, Andar andar)
    {
        var tentativas = new List<Posicao>(5);
        var centro = new Posicao(m.Lado / 2, m.Lado / 2);
        if (distancia <= m.Faro)
        {
            int dx = presa!.Posicao.X < m.Posicao.X ? -1 : presa.Posicao.X >= m.Posicao.X + m.Lado ? 1 : 0;
            int dy = presa.Posicao.Y < m.Posicao.Y ? -1 : presa.Posicao.Y >= m.Posicao.Y + m.Lado ? 1 : 0;
            var primeiro = dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy);
            tentativas.Add(m.Posicao + primeiro);
            if (dx != 0 && dy != 0) tentativas.Add(m.Posicao + (primeiro.X == 0 ? new Posicao(dx, 0) : new Posicao(0, dy)));
        }
        else if (m.Invasor && andar.Passo(Alvo.Subir, m.Posicao, _random) is { } passo) tentativas.Add(passo);

        // vagar ou desviar: os quatro lados, começando por um sorteado
        var diretos = tentativas.Count;
        var inicio = _random.Next(Lados.Length);
        for (var i = 0; i < Lados.Length; i++) tentativas.Add(m.Posicao + Lados[(inicio + i) % Lados.Length]);

        for (var i = 0; i < tentativas.Count; i++)
        {
            var destino = tentativas[i];
            // os da mata não chegam perto da vila por conta própria (perseguir uma presa pode)
            if (i >= diretos && n == 0 && m.EhSelvagem && !m.Invasor && PerigoDaVila(destino + centro)) continue;
            if (!Cabe(andar, destino, m.Lado)) continue;
            m.Posicao = destino;
            m.Preso = 0;
            return;
        }
        // entalado (casa nova, árvore, rio): depois de um tempo, muda pro lugar livre mais perto
        if (++m.Preso >= 12 && AcharLugarParaCorpo(m, n, 6)) m.Preso = 0;
    }
}
