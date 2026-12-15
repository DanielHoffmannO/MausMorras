using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Cidade em bioma especial usa o chão do bioma (sem clarão de grama); cidade na floresta continua com grama.</summary>
    [Prova(420, "cidades-biomas")]
    private static void ProvarCidadesBiomas(Mundo mundo)
    {
        var mapa = mundo.Andares[0].Mapa;
        static bool DeBioma(TipoDeCelula c) => c >= TipoDeCelula.Duna && c <= TipoDeCelula.FlorBrilhante;
        var noBioma = 0; var naFloresta = 0;
        foreach (var cidade in mundo.Cidades)
        {
            // anel logo fora da zona da cidade: diz em que bioma ela está
            int anel = 0, doBioma = 0;
            for (var x = -46; x <= 46; x++)
                for (var y = -33; y <= 33; y++)
                {
                    double e = (x / 42.0) * (x / 42.0) + (y / 30.0) * (y / 30.0);
                    if (e < 0.9 || e > 1.1) continue;
                    int px = cidade.X + x, py = cidade.Y + y;
                    if (px < 0 || py < 0 || px >= mapa.Largura || py >= mapa.Altura) continue;
                    anel++;
                    if (DeBioma(mapa[px, py])) doBioma++;
                }
            // a clareira: quanto é grama e quanto é chão de bioma
            int grama = 0, biomaDentro = 0, total = 0;
            for (var x = -22; x <= 22; x++)
                for (var y = -14; y <= 14; y++)
                {
                    if (x * x * 14 * 14 + y * y * 22 * 22 > 22 * 22 * 14 * 14) continue;
                    var c = mapa[cidade.X + x, cidade.Y + y];
                    total++;
                    if (c == TipoDeCelula.Grama) grama++;
                    if (DeBioma(c)) biomaDentro++;
                }
            var fracaoAnel = anel == 0 ? 0 : doBioma / (double)anel;
            if (fracaoAnel >= 0.7)
            {
                noBioma++;
                if (grama > total * 0.12) throw new Exception($"cidades-biomas: {cidade.Nome} está em bioma mas tem {grama} de {total} células de grama na clareira");
                if (biomaDentro < total * 0.5) throw new Exception($"cidades-biomas: {cidade.Nome} está em bioma mas só {biomaDentro} de {total} células são chão do bioma");
            }
            else if (fracaoAnel < 0.05)
            {
                naFloresta++;
                if (grama < total * 0.2) throw new Exception($"cidades-biomas: {cidade.Nome} na floresta perdeu a grama ({grama} de {total})");
            }
            // a cidade continua cidade: tem casas e dá pra andar da fogueira até a vila
            if (!mapa.EhCaminhavel(cidade.X + 1, cidade.Y)) throw new Exception($"cidades-biomas: {cidade.Nome} ficou trancada no centro");
        }
        Console.WriteLine($"cidades-biomas ok · {noBioma} cidade(s) em bioma sem clarão, {naFloresta} na floresta com grama, {mundo.Cidades.Count} no total");
    }
}
