using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    // O save de referência é um mundo pequeno gravado ANTES da refatoração dos saves por módulo (formato antigo).
    // Ele fica em Testes/referencia/ e entra no programa como recurso; todo save futuro tem de continuar carregando ele.
    private const string Referencia = "referencia-formato-antigo.json.gz";

    /// <summary>
    /// Ferramentas de linha de comando, só pra quem mantém o teste. Devolve true se fez algo (e o teste normal não deve rodar).
    /// MM_GERAR_REFERENCIA=pasta: grava ali um mundo pequeno como save de referência.
    /// MM_CARREGAR_SAVE=arquivo.json.gz: carrega um save real (ex.: cópia do volume) e roda alguns ciclos.
    /// </summary>
    private static bool FerramentasDeSave(int ciclos)
    {
        if (Environment.GetEnvironmentVariable("MM_GERAR_REFERENCIA") is { Length: > 0 } pasta)
        {
            var mundo = new Mundo(31, 400, 280);
            for (var i = 0; i < 3000; i++) mundo.Avancar();
            var cru = mundo.Salvar();
            using (var arquivo = new GZipStream(File.Create(Path.Combine(pasta, Referencia)), CompressionLevel.SmallestSize)) arquivo.Write(cru);
            Console.WriteLine($"referência gravada · dia {mundo.Dia} · {mundo.Habitantes.Count} habitantes · {cru.Length / 1024} KB crus");
            return true;
        }
        if (Environment.GetEnvironmentVariable("MM_CARREGAR_SAVE") is { Length: > 0 } caminho)
        {
            using var origem = new GZipStream(File.OpenRead(caminho), CompressionMode.Decompress);
            using var memoria = new MemoryStream();
            origem.CopyTo(memoria);
            var cru = memoria.ToArray();
            var mundo = Mundo.Carregar(cru, 5);
            Console.WriteLine($"save real carregado · dia {mundo.Dia} · {mundo.Habitantes.Count} habitantes · {mundo.Andares.Count} andares · {mundo.Cidades.Count} cidades");
            var antes = (mundo.Habitantes.Count, mundo.Comida, mundo.Madeira, mundo.Tesouro, mundo.Abates, mundo.EventosFeitos, mundo.MagosDerrubados, mundo.CorrupcaoEspalhada);
            for (var i = 0; i < Math.Max(ciclos, 1); i++) mundo.Avancar();
            var salvo = mundo.Salvar();
            var de_novo = Mundo.Carregar(salvo, 6);
            if (!de_novo.Salvar().AsSpan().SequenceEqual(salvo)) throw new InvalidOperationException("save real: o save não volta igual");
            Console.WriteLine($"save real ok · {ciclos} ciclos · antes (gente, comida, madeira, tesouro, abates, eventos, magos, corrupção) {antes} · depois dia {mundo.Dia}, {mundo.Habitantes.Count} habitantes");
            return true;
        }
        return false;
    }

    /// <summary>O save de referência (formato antigo, de antes dos módulos) carrega com os mesmos números, roda e volta igual.</summary>
    [Prova(300, "referencia")]
    private static void ProvarReferencia()
    {
        using var recurso = typeof(Teste).Assembly.GetManifestResourceStream(Referencia) ?? throw new Exception("referência: recurso " + Referencia + " não está no programa");
        using var origem = new GZipStream(recurso, CompressionMode.Decompress);
        using var memoria = new MemoryStream();
        origem.CopyTo(memoria);
        var cru = memoria.ToArray();

        using var json = JsonDocument.Parse(cru);
        var raiz = json.RootElement;
        var mundo = Mundo.Carregar(cru, 7);
        if (mundo.Ciclo != raiz.GetProperty("Ciclo").GetInt64()) throw new Exception("referência: ciclo diferente");
        if (mundo.Habitantes.Count != raiz.GetProperty("Habitantes").GetArrayLength()) throw new Exception("referência: habitantes diferentes");
        if (mundo.Comida != raiz.GetProperty("Comida").GetInt32() || mundo.Tesouro != raiz.GetProperty("Tesouro").GetInt32()) throw new Exception("referência: recursos diferentes");
        if (mundo.Andares.Count != raiz.GetProperty("Andares").GetArrayLength()) throw new Exception("referência: andares diferentes");
        if (mundo.Cronica.Count != raiz.GetProperty("Cronica").GetArrayLength()) throw new Exception("referência: crônica diferente");

        for (var i = 0; i < 600; i++) mundo.Avancar();
        var salvo = mundo.Salvar();
        if (!Mundo.Carregar(salvo, 8).Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("referência: o save depois de rodar não volta igual");
        Console.WriteLine($"referência ok · save antigo de {cru.Length / 1024} KB carregou, rodou 600 ciclos e voltou igual · dia {mundo.Dia}, {mundo.Habitantes.Count} habitantes");
    }
}
