using System.Diagnostics;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Roda a simulação sem tela, pra conferir equilíbrio e desempenho (docker build --target teste).</summary>
static class Teste
{
    public static void Rodar(int ciclos)
    {
        var mundo = new Mundo(1);
        var relogio = Stopwatch.StartNew();
        var antes = new Dictionary<int, (int, Mausmorras.Nucleo.Mapa.Posicao)>();

        for (var i = 1; i <= ciclos; i++)
        {
            var amostra = i % 1000 == 0;
            if (amostra) antes = mundo.Habitantes.ToDictionary(h => h.Id, h => (h.Andar, h.Posicao));
            mundo.Avancar();
            if (!amostra) continue;

            var parados = mundo.Habitantes.Count(h => antes.TryGetValue(h.Id, out var a) && a == (h.Andar, h.Posicao));
            var explorado = string.Join("/", mundo.Andares.Skip(1).Select(a => $"{100 * a.TotalExplorado / a.TotalCaminhavel}"));
            Console.WriteLine(
                $"dia {mundo.Dia,3} {mundo.Estacao,-9} vivos {mundo.Habitantes.Count,3} (crianças {mundo.Habitantes.Count(h => h.Crianca),2}, guerreiras {mundo.Habitantes.Count(h => h.Oficio == Oficio.Guerreira),2}) " +
                $"mortes {mundo.Mortes,4} nasc {mundo.Nascimentos,3} comida {mundo.Comida,5} madeira {mundo.Madeira,5} tesouro {mundo.Tesouro,6} " +
                $"casas {mundo.Casas,3} era {mundo.Era,-12} arena {(mundo.TemArena ? 's' : 'n')} mercado {(mundo.TemMercado ? 's' : 'n')} exped {mundo.Habitantes.Count(h => h.Expedicao)} explorado {explorado}% invasões {mundo.Invasoes,2} dragões {mundo.DragoesAbatidos} " +
                $"nívelMáx {mundo.Habitantes.Max(h => h.Nivel),2} parados {parados,3} {relogio.Elapsed.TotalMilliseconds / i:0.0}ms/ciclo");
        }
    }
}
