using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>O que vai pela rede: uma fotografia do mundo, do ponto de vista de um andar.</summary>
static class Quadro
{
    public static object De(Mundo mundo, int andar, bool comMapa, int velocidade)
    {
        var a = mundo.Andares[andar];
        return new
        {
            andar,
            largura = Mundo.Largura,
            altura = Mundo.Altura,
            mapa = comMapa ? Mapa(a) : null,
            velocidade,
            dia = mundo.Dia,
            noite = mundo.Noite,
            estacao = mundo.Estacao.ToString(),
            era = mundo.Era,
            arena = mundo.TemArena,
            mercado = mundo.TemMercado,
            vivos = mundo.Habitantes.Count,
            criancas = mundo.Habitantes.Count(h => h.Crianca),
            guerreiras = mundo.Habitantes.Count(h => h.Oficio == Oficio.Guerreira),
            expedicao = mundo.Habitantes.Count(h => h.Expedicao),
            comida = mundo.Comida,
            madeira = mundo.Madeira,
            tesouro = mundo.Tesouro,
            casas = mundo.Casas,
            lavouras = mundo.Lavouras,
            torres = mundo.Torres,
            mortes = mundo.Mortes,
            abates = mundo.Abates,
            invasoes = mundo.Invasoes,
            invasores = mundo.Monstros[0].Count,
            dragoes = mundo.DragoesAbatidos,
            andares = Enumerable.Range(0, Mundo.Profundidade).Select(n => new
            {
                gente = mundo.Habitantes.Count(h => h.Andar == n),
                explorado = 100 * mundo.Andares[n].TotalExplorado / mundo.Andares[n].TotalCaminhavel
            }).ToArray(),
            habitantes = mundo.Habitantes.Select(h => new
            {
                h.Id, nome = h.NomeCompleto, oficio = (int)h.Oficio, h.Crianca, h.Expedicao, h.Andar,
                x = h.Posicao.X, y = h.Posicao.Y,
                h.Nivel, h.Vida, h.VidaMaxima, h.Arma, h.Armadura, fome = (int)h.Fome, h.Acao
            }).ToArray(),
            monstros = mundo.Monstros[andar]
                .Where(m => a.Mapa.FoiExplorada(m.Posicao.X, m.Posicao.Y))
                .Select(m => new[] { m.Posicao.X, m.Posicao.Y, (int)m.Especie }).ToArray(),
            cronica = mundo.Cronica.Reverse().ToArray()
        };
    }

    // um byte por célula; 255 = ainda não explorada
    private static string Mapa(Andar andar)
    {
        var celulas = new byte[Mundo.Largura * Mundo.Altura];
        for (var y = 0; y < Mundo.Altura; y++)
            for (var x = 0; x < Mundo.Largura; x++)
                celulas[y * Mundo.Largura + x] = andar.Mapa.FoiExplorada(x, y) ? (byte)andar.Mapa[x, y] : (byte)255;
        return Convert.ToBase64String(celulas);
    }
}
