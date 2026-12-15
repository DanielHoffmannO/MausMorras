using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Compara o mapa antigo (600x400) com o atual: tempo de gerar, memória, custo de um ciclo, tamanho do save e da mensagem de rede.
    /// Os números saem no log do build; nada aqui reprova, só mede (o que reprova fica em ProvarMundoMaior).
    /// </summary>
    private static void MedirTamanho()
    {
        const int Ciclos = 1500;
        foreach (var (largura, altura) in new[] { (Mundo.LarguraAntiga, Mundo.AlturaAntiga), (Mundo.LarguraPadrao, Mundo.AlturaPadrao) })
        {
            GC.Collect();
            var base0 = GC.GetTotalMemory(true);
            var cronometro = Stopwatch.StartNew();
            var m = new Mundo(11, largura, altura);
            var gerar = cronometro.ElapsedMilliseconds;
            var memoriaGerada = (GC.GetTotalMemory(true) - base0) / (1024 * 1024);

            var perfilAntes = (long[])Mundo.Perfil.Clone();
            Array.Clear(Andar.TicksPorAlvo); Array.Clear(Andar.ChamadasPorAlvo);
            Mundo.TicksDeRota = 0; Mundo.ChamadasDeRota = 0;
            var tempos = new double[Ciclos];
            for (var i = 0; i < Ciclos; i++)
            {
                cronometro.Restart();
                m.Avancar();
                tempos[i] = cronometro.Elapsed.TotalMilliseconds;
            }
            var memoriaDepois = (GC.GetTotalMemory(true) - base0) / (1024 * 1024);
            var nomesDaFase = new[] { "campos", "tempo", "caravanas", "gente", "monstros", "reabastecer", "evoluir", "resto" };
            Console.WriteLine($"MEDIDA {largura}x{altura} · ms por ciclo em cada fase: " + string.Join(" ", nomesDaFase.Select((n, i) => $"{n} {(Mundo.Perfil[i] - perfilAntes[i]) * 1000.0 / Stopwatch.Frequency / Ciclos:0.00}")));
            Console.WriteLine($"MEDIDA {largura}x{altura} · campos de distância (total em ms/chamadas): " + string.Join(" ", Enum.GetValues<Alvo>().Where(a => Andar.ChamadasPorAlvo[(int)a] > 0).Select(a => $"{a} {Andar.TicksPorAlvo[(int)a] * 1000 / Stopwatch.Frequency}/{Andar.ChamadasPorAlvo[(int)a]}")) + $" · rotas {Mundo.TicksDeRota * 1000 / Stopwatch.Frequency} ms/{Mundo.ChamadasDeRota}");
            var media = tempos.Average();
            Array.Sort(tempos);

            cronometro.Restart();
            var dados = m.Salvar();
            var tSalvar = cronometro.ElapsedMilliseconds;
            long gz;
            cronometro.Restart();
            using (var saida = new MemoryStream())
            {
                using (var compactado = new System.IO.Compression.GZipStream(saida, System.IO.Compression.CompressionLevel.Fastest, true)) compactado.Write(dados);
                gz = saida.Length;
            }
            var tGz = cronometro.ElapsedMilliseconds;
            cronometro.Restart();
            var carregado = Mundo.Carregar(dados, 2);
            var tCarregar = cronometro.ElapsedMilliseconds;

            // rede: o mapa inteiro (ao abrir ou trocar de andar) e um quadro comum, em JSON, e quanto sobra depois de comprimir
            cronometro.Restart();
            var celulas = Quadro.Celulas(m, 0);
            var tCelulas = cronometro.Elapsed.TotalMilliseconds;
            long Comprimido(byte[] bytes)
            {
                using var saida = new MemoryStream();
                using (var d = new System.IO.Compression.DeflateStream(saida, System.IO.Compression.CompressionLevel.Fastest, true)) d.Write(bytes);
                return saida.Length;
            }
            cronometro.Restart();
            var comMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, celulas, 1, true), System.Text.Json.JsonSerializerOptions.Web);
            var tQuadro = cronometro.ElapsedMilliseconds;
            var semMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, null, 1, false), System.Text.Json.JsonSerializerOptions.Web);
            var gzMapa = Comprimido(comMapa);

            Console.WriteLine($"MEDIDA {largura}x{altura} · gerar {gerar} ms · memória do mundo {memoriaGerada} MB (depois de {Ciclos} ciclos {memoriaDepois} MB) · ciclo médio {media:0.00} ms, p99 {tempos[(int)(Ciclos * 0.99)]:0.0} ms, pior {tempos[^1]:0.0} ms");
            Console.WriteLine($"MEDIDA {largura}x{altura} · save {dados.Length / 1024} KB cru, {gz / 1024} KB compactado (salvar {tSalvar} ms + gzip {tGz} ms, carregar {tCarregar} ms) · rede: mapa inteiro {comMapa.Length / 1024} KB em JSON, {gzMapa / 1024} KB comprimido (montar células {tCelulas:0.0} ms, quadro {tQuadro} ms) · quadro comum {semMapa.Length / 1024} KB · habitantes {carregado.Habitantes.Count}");
        }
        GC.Collect();
        Console.WriteLine($"MEDIDA processo: {Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024)} MB de memória residente");
    }
}
