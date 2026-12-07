using System.Diagnostics;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>Roda a simulação sem tela, pra conferir equilíbrio e desempenho (docker build --target teste).</summary>
static class Teste
{
    public static void Rodar(int ciclos)
    {
        var mundo = new Mundo(1);
        ProvarComandos(mundo);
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
            var selvagens = mundo.Monstros[0].Count(m => m.EhSelvagem);
            Console.WriteLine(
                $"dia {mundo.Dia,3} {mundo.Estacao,-9} vivos {mundo.Habitantes.Count,3} (crianças {mundo.Habitantes.Count(h => h.Crianca),2}, guerreiras {mundo.Habitantes.Count(h => h.Oficio == Oficio.Guerreira),2}) " +
                $"mortes {mundo.Mortes,4} nasc {mundo.Nascimentos,3} comida {mundo.Comida,5} madeira {mundo.Madeira,5} tesouro {mundo.Tesouro,6} " +
                $"casas {mundo.Casas,3} era {mundo.Era,-12} arena {(mundo.TemArena ? 's' : 'n')} mercado {(mundo.TemMercado ? 's' : 'n')} exped {mundo.Habitantes.Count(h => h.Expedicao)} explorado {explorado}% invasões {mundo.Invasoes,2} chefes {mundo.ChefesAbatidos} dragão {(mundo.TemDragaoVivo ? "vivo" : "morto")} mata {selvagens} " +
                $"nívelMáx {mundo.Habitantes.Max(h => h.Nivel),2} parados {parados,3} {relogio.Elapsed.TotalMilliseconds / i:0.0}ms/ciclo");
        }
    }

    /// <summary>Exercita os comandos do jogador pra pegar exceções antes de ir pro ar.</summary>
    private static void ProvarComandos(Mundo mundo)
    {
        for (var i = 0; i < 50; i++) mundo.Avancar();

        var h = mundo.Habitantes.First(x => !x.Crianca && x.Andar == 0);
        mundo.Ordenar(h.Id, new Mausmorras.Nucleo.Mapa.Posicao(h.Posicao.X + 12, h.Posicao.Y));
        mundo.MudarOficio(h.Id, Oficio.Pescador);
        foreach (var poder in new[] { "madeira", "comida", "tesouro", "cura", "bencao", "imigrantes", "monstros", "desabamento", "dragao", "invasao" })
            mundo.InvocarPoder(poder);

        var praca = mundo.Andares[0].Chegada;
        foreach (var tipo in new[] { "casa", "lavoura", "torre" })
            mundo.ConstruirEm(tipo, new Mausmorras.Nucleo.Mapa.Posicao(praca.X + 25, praca.Y + 20));
        for (var i = 0; i < 100; i++) mundo.Avancar();

        var dados = mundo.Salvar();
        var carregado = Mundo.Carregar(dados, 2);
        if (!carregado.Salvar().AsSpan().SequenceEqual(dados)) throw new InvalidOperationException("o save não volta igual");
        for (var i = 0; i < 300; i++) carregado.Avancar();
        Console.WriteLine($"save ok · {dados.Length / 1024} KB · {carregado.Habitantes.Count} habitantes depois de carregar");

        Console.WriteLine("comandos ok · " + string.Join(" | ", mundo.Cronica.Reverse().Take(6)));
    }
}
