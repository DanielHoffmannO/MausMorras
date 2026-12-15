using System.Diagnostics;
using System.IO.Compression;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Ferramenta de medição de UM tamanho de mundo, por variável de ambiente: MM_MEDIR_MUNDO=LARGURAxALTURA[,aquecimento].
    /// Gera, aquece (deixa a população crescer), mede 1500 ciclos, salva, carrega e monta o mapa da rede. Só imprime linhas MUNDO ...
    /// </summary>
    private static bool MedirMundoGrande()
    {
        if (Environment.GetEnvironmentVariable("MM_MEDIR_MUNDO") is not { Length: > 0 } pedido) return false;
        var partes = pedido.Split(',');
        var tamanho = partes[0].Split('x');
        int largura = int.Parse(tamanho[0]), altura = int.Parse(tamanho[1]);
        var aquecer = partes.Length > 1 ? int.Parse(partes[1]) : 3000;
        const int Ciclos = 1500;
        var processo = Process.GetCurrentProcess();
        string Rotulo() => $"MUNDO {largura}x{altura}";
        long Mb(long b) => b / (1024 * 1024);
        void Residente(string quando) { processo.Refresh(); Console.WriteLine($"{Rotulo()} · {quando}: residente {Mb(processo.WorkingSet64)} MB, pico {Mb(processo.PeakWorkingSet64)} MB, gerenciada {Mb(GC.GetTotalMemory(false))} MB"); }

        var cron = Stopwatch.StartNew();
        var m = new Mundo(11, largura, altura);
        var gerar = cron.ElapsedMilliseconds;
        GC.Collect();
        Console.WriteLine($"{Rotulo()} · gerar {gerar} ms · gerenciada {Mb(GC.GetTotalMemory(true))} MB · habitantes {m.Habitantes.Count}");
        Residente("depois de gerar");

        cron.Restart();
        for (var i = 0; i < aquecer; i++) m.Avancar();
        Console.WriteLine($"{Rotulo()} · aquecimento {aquecer} ciclos em {cron.ElapsedMilliseconds} ms · dia {m.Dia} · habitantes {m.Habitantes.Count}");

        var tempos = new double[Ciclos];
        for (var i = 0; i < Ciclos; i++) { cron.Restart(); m.Avancar(); tempos[i] = cron.Elapsed.TotalMilliseconds; }
        var media = tempos.Average();
        Array.Sort(tempos);
        GC.Collect();
        Console.WriteLine($"{Rotulo()} · {Ciclos} ciclos: médio {media:0.00} ms, p99 {tempos[(int)(Ciclos * 0.99)]:0.0} ms, pior {tempos[^1]:0.0} ms · habitantes {m.Habitantes.Count} · gerenciada {Mb(GC.GetTotalMemory(true))} MB");
        Residente("depois dos ciclos");

        cron.Restart();
        var dados = m.Salvar();
        var tSalvar = cron.ElapsedMilliseconds;
        cron.Restart();
        long gz;
        using (var saida = new MemoryStream())
        {
            using (var c = new GZipStream(saida, CompressionLevel.Fastest, true)) c.Write(dados);
            gz = saida.Length;
        }
        var tGz = cron.ElapsedMilliseconds;
        cron.Restart();
        var carregado = Mundo.Carregar(dados, 2);
        var tCarregar = cron.ElapsedMilliseconds;
        Console.WriteLine($"{Rotulo()} · save {dados.Length / 1024} KB cru, {gz / 1024} KB gz · salvar {tSalvar} ms, gzip {tGz} ms, carregar {tCarregar} ms · habitantes {carregado.Habitantes.Count}");
        Residente("depois de salvar e carregar");

        cron.Restart();
        var celulas = Quadro.Celulas(m, 0);
        var tCelulas = cron.ElapsedMilliseconds;
        cron.Restart();
        var comMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, celulas, 1, true), System.Text.Json.JsonSerializerOptions.Web);
        var tQuadro = cron.ElapsedMilliseconds;
        long gzMapa;
        using (var saida = new MemoryStream())
        {
            using (var d = new DeflateStream(saida, CompressionLevel.Fastest, true)) d.Write(comMapa);
            gzMapa = saida.Length;
        }
        var semMapa = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Quadro.De(m, 0, null, 1, false), System.Text.Json.JsonSerializerOptions.Web);
        Console.WriteLine($"{Rotulo()} · rede: mapa inteiro {comMapa.Length / 1024} KB cru, {gzMapa / 1024} KB comprimido (células {tCelulas} ms, quadro {tQuadro} ms) · quadro comum {semMapa.Length / 1024} KB");
        Residente("fim");
        return true;
    }
}
