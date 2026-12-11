using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Extensions.Logging.Abstractions;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

static partial class Teste
{
    private static bool Igual(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);

    /// <summary>O instantâneo (tirado dentro da trava) serializado fora dela dá o mesmo save de <c>Salvar()</c>, mesmo com o mundo andando depois.</summary>
    [Prova(410, "salvar-instantaneo")]
    private static void ProvarInstantaneo()
    {
        var m = new Mundo(21, 400, 280);
        for (var i = 0; i < 80; i++) m.Avancar();
        var referencia = m.Salvar();
        var instantaneo = m.TirarInstantaneo();

        // o mundo vivo muda depois do instantâneo: ciclos, mapa e gente
        for (var i = 0; i < 60; i++) m.Avancar();
        var mapa = m.Andares[0].Mapa;
        var antes = mapa[10, 10];
        mapa[10, 10] = antes == TipoDeCelula.Agua ? TipoDeCelula.Grama : TipoDeCelula.Agua;
        m.Habitantes.Clear();
        m.Monstros[0].Clear();
        if (Igual(m.Salvar(), referencia)) throw new Exception("salvar sem travar: o mundo não mudou depois do instantâneo (prova vazia)");

        var fora = instantaneo.Serializar();
        if (!Igual(fora, referencia)) throw new Exception("salvar sem travar: o save feito fora da trava não é igual ao feito dentro");
        if (!Igual(instantaneo.Serializar(), referencia)) throw new Exception("salvar sem travar: serializar duas vezes deu coisas diferentes");

        var carregado = Mundo.Carregar(fora, 3);
        if (!Igual(carregado.Salvar(), fora)) throw new Exception("salvar sem travar: o save feito fora da trava não volta igual ao carregar");
        for (var i = 0; i < 50; i++) carregado.Avancar();
        Console.WriteLine($"salvar sem travar ok · instantâneo igual ao save de dentro ({referencia.Length / 1024} KB) mesmo depois do mundo mudar, carrega e roda");
    }

    /// <summary>O instantâneo nunca vê estado pela metade: com o mundo andando noutra tarefa, cada um sai igual ao save tirado no mesmo instante.</summary>
    [Prova(411, "salvar-sem-estado-pela-metade")]
    private static void ProvarInstantaneoComMundoAndando()
    {
        var m = new Mundo(22, 400, 280);
        for (var i = 0; i < 50; i++) m.Avancar();
        var trava = new object();
        var parar = false;
        Exception? erro = null;
        var laco = new Thread(() =>
        {
            try { while (!Volatile.Read(ref parar)) lock (trava) m.Avancar(); }
            catch (Exception e) { erro = e; }
        });
        var primeiro = m.Ciclo;
        laco.Start();
        try
        {
            for (var n = 0; n < 5; n++)
            {
                Thread.Sleep(30);
                byte[] esperado; Mundo.Instantaneo instantaneo; long ciclo;
                lock (trava) { esperado = m.Salvar(); instantaneo = m.TirarInstantaneo(); ciclo = m.Ciclo; }
                var fora = instantaneo.Serializar(); // o laço segue rodando durante isto
                if (!Igual(fora, esperado)) throw new Exception($"salvar sem travar: o instantâneo do ciclo {ciclo} saiu diferente do save tirado no mesmo instante");
                var c = Mundo.Carregar(fora, 4);
                if (c.Ciclo != ciclo) throw new Exception("salvar sem travar: o instantâneo carregou com ciclo diferente");
                if (!Igual(c.Salvar(), fora)) throw new Exception("salvar sem travar: instantâneo com o mundo andando não volta igual");
            }
        }
        finally { Volatile.Write(ref parar, true); laco.Join(); }
        if (erro is not null) throw new Exception("salvar sem travar: o laço do mundo caiu: " + erro);
        if (m.Ciclo <= primeiro + 5) throw new Exception("salvar sem travar: o mundo quase não andou durante a prova");
        Console.WriteLine($"salvar sem estado pela metade ok · 5 instantâneos com o mundo andando ({m.Ciclo - primeiro} ciclos no meio)");
    }

    /// <summary>A gravação é atômica: quem lê o arquivo durante as trocas sempre vê um save inteiro, não sobra temporário, e um temporário velho não atrapalha.</summary>
    [Prova(412, "salvar-atomico")]
    private static void ProvarGravacaoAtomica()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "mm-atomico-" + Guid.NewGuid().ToString("N"));
        var anterior = Environment.GetEnvironmentVariable("MAUSMORRAS_DADOS");
        Environment.SetEnvironmentVariable("MAUSMORRAS_DADOS", pasta);
        try
        {
            var arquivo = new Arquivo(NullLogger<Arquivo>.Instance);
            var caminho = Path.Combine(pasta, "mundo.json.gz");
            Directory.CreateDirectory(pasta);
            File.WriteAllText(caminho + ".tmp", "lixo de uma queda no meio de um save"); // sobra de uma gravação interrompida

            var a = new Mundo(31, 400, 280); var b = new Mundo(32, 300, 200);
            for (var i = 0; i < 30; i++) { a.Avancar(); b.Avancar(); }
            var da = a.Salvar(); var db = b.Salvar();
            if (da.Length == db.Length) throw new Exception("salvar atômico: os dois saves da prova deviam ter tamanhos diferentes");
            if (!arquivo.Gravar(da)) throw new Exception("salvar atômico: a primeira gravação falhou");

            var lendo = true; var leituras = 0; string? defeito = null;
            var leitor = new Thread(() =>
            {
                while (Volatile.Read(ref lendo))
                {
                    try
                    {
                        using var f = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var z = new GZipStream(f, CompressionMode.Decompress);
                        using var memoria = new MemoryStream();
                        z.CopyTo(memoria);
                        var lido = memoria.ToArray();
                        if (!Igual(lido, da) && !Igual(lido, db)) defeito = "o arquivo tinha um save pela metade";
                        leituras++;
                    }
                    catch (Exception e) { defeito = "ler o arquivo falhou: " + e.Message; }
                }
            });
            leitor.Start();
            for (var i = 0; i < 12; i++)
            {
                var instantaneo = (i % 2 == 0 ? b : a).TirarInstantaneo();
                if (!arquivo.Gravar(instantaneo, TimeSpan.Zero)) throw new Exception("salvar atômico: gravação falhou");
            }
            Volatile.Write(ref lendo, false); leitor.Join();
            if (defeito is not null) throw new Exception("salvar atômico: " + defeito);
            if (leituras < 3) throw new Exception("salvar atômico: o leitor quase não leu (prova vazia)");
            if (File.Exists(caminho + ".tmp")) throw new Exception("salvar atômico: sobrou arquivo temporário");
            var carregado = arquivo.Carregar() ?? throw new Exception("salvar atômico: o arquivo gravado não carrega");
            if (carregado.Ciclo != a.Ciclo) throw new Exception("salvar atômico: o último save não é o último gravado");
            Console.WriteLine($"salvar atômico ok · {leituras} leituras durante 12 trocas, sem temporário sobrando, o último save carrega");
        }
        finally
        {
            Environment.SetEnvironmentVariable("MAUSMORRAS_DADOS", anterior);
            try { Directory.Delete(pasta, true); } catch (IOException) { }
        }
    }

    /// <summary>
    /// Mede o que o save faz com a simulação: um laço roda ciclos na trava e anota o maior tempo que ficou sem andar
    /// (esperando a trava mais o ciclo). Compara o jeito antigo (Salvar inteiro dentro da trava) com o novo (só o instantâneo).
    /// </summary>
    [Prova(413, "salvar-medida")]
    private static void MedirSalvar(Mundo mundo)
    {
        var vivo = Mundo.Carregar(mundo.Salvar(), 5);
        for (var i = 0; i < 100; i++) vivo.Avancar();
        var trava = new object();
        double maximo = 0; var parar = false; Exception? erro = null;
        var laco = new Thread(() =>
        {
            try
            {
                while (!Volatile.Read(ref parar))
                {
                    var t = Stopwatch.GetTimestamp();
                    lock (trava) vivo.Avancar();
                    var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                    lock (trava) { if (ms > maximo) maximo = ms; }
                }
            }
            catch (Exception e) { erro = e; }
        });

        (double ciclo, double pausa, double fora) Fase(int saves, Func<(double Pausa, double Fora)> salvar)
        {
            lock (trava) maximo = 0;
            var pausas = new List<double>(); var foras = new List<double>();
            Thread.Sleep(600);
            for (var n = 0; n < saves; n++)
            {
                var (p, f) = salvar();
                pausas.Add(p); foras.Add(f);
                Thread.Sleep(800);
            }
            if (saves == 0) Thread.Sleep(3000); // sem save: só o laço rodando, pra ter o piso
            double pior; lock (trava) pior = maximo;
            return (pior, pausas.Count == 0 ? 0 : pausas.Max(), foras.Count == 0 ? 0 : foras.Max());
        }

        laco.Start();
        (double ciclo, double pausa, double fora) semSave, antigo, novo;
        try
        {
            semSave = Fase(0, () => (0, 0));

            antigo = Fase(3, () =>
            {
                long t = 0;
                byte[] dados; lock (trava) { t = Stopwatch.GetTimestamp(); dados = vivo.Salvar(); } // o que o Relogio fazia: tudo dentro da trava
                var pausa = Stopwatch.GetElapsedTime(t).TotalMilliseconds; // só o tempo com a trava na mão (sem a espera por ela)
                t = Stopwatch.GetTimestamp();
                using var saida = new MemoryStream();
                using (var z = new GZipStream(saida, CompressionLevel.Fastest, true)) z.Write(dados);
                return (pausa, Stopwatch.GetElapsedTime(t).TotalMilliseconds);
            });
            novo = Fase(3, () =>
            {
                long t = 0;
                Mundo.Instantaneo i; lock (trava) { t = Stopwatch.GetTimestamp(); i = vivo.TirarInstantaneo(); } // o que o Relogio faz agora
                var pausa = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                t = Stopwatch.GetTimestamp();
                var dados = i.Serializar();
                using var saida = new MemoryStream();
                using (var z = new GZipStream(saida, CompressionLevel.Fastest, true)) z.Write(dados);
                return (pausa, Stopwatch.GetElapsedTime(t).TotalMilliseconds);
            });
        }
        finally { Volatile.Write(ref parar, true); laco.Join(); }
        if (erro is not null) throw new Exception("salvar medida: o laço caiu: " + erro);

        Console.WriteLine($"SALVAR medida {vivo.Andares[0].Mapa.Largura}x{vivo.Andares[0].Mapa.Altura} · pior pausa do laço principal (trava + ciclo): sem save {semSave.ciclo:0} ms · save antigo {antigo.ciclo:0} ms · save novo {novo.ciclo:0} ms");
        Console.WriteLine($"SALVAR medida · mundo parado só pelo save: antigo {antigo.pausa:0} ms (dentro da trava) → novo {novo.pausa:0} ms (instantâneo); o resto do novo ({novo.fora:0} ms de montar e comprimir) roda fora da trava");
        var f = Mundo.Instantaneo.UltimasFases;
        Console.WriteLine($"SALVAR medida · dentro do instantâneo (ms): copiar mapas {f[0]:0.0} · passos {f[1]:0.0} · extras dos módulos {f[2]:0.0} · montar e JSON do resto {f[3] + f[2]:0.0}");
        // a medida é ruidosa numa máquina carregada: só reprova se o instantâneo for claramente PIOR (mais que o dobro) que o save inteiro
        if (novo.pausa > antigo.pausa * 2 + 50) throw new Exception($"salvar medida: o instantâneo ({novo.pausa:0} ms) ficou bem mais lento que o save inteiro ({antigo.pausa:0} ms)");
    }
}
