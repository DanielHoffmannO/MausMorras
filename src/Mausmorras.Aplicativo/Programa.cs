using System.Text;
using Mausmorras.Aplicativo;
using Mausmorras.Nucleo.Rede;
using Mausmorras.Nucleo.Simulacao;

// Mausmorras no terminal: o MESMO jogo do navegador, desenhado em texto.
//   dotnet run --project src/Mausmorras.Aplicativo                      o mundo roda neste processo (save em ~/.mausmorras)
//   dotnet run --project src/Mausmorras.Aplicativo -- --servidor ws://host:7690/ws   joga no servidor web (o mundo no ar)
//   dotnet Mausmorras.Aplicativo.dll --teste                              provas do cliente, sem terminal
if (args.Contains("--teste")) return Provas.Rodar();

var servidor = args.SkipWhile(a => a != "--servidor").Skip(1).FirstOrDefault() ?? Environment.GetEnvironmentVariable("MAUSMORRAS_SERVIDOR");
if (Console.IsOutputRedirected || Console.IsInputRedirected)
{
    Console.Error.WriteLine("Mausmorras precisa de um terminal de verdade (entrada e saída não podem ser redirecionadas).");
    return 1;
}

var dados = Dados.Carregar();
using var parar = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; parar.Cancel(); };

Fonte fonte;
Relogio? relogio = null;
Task? laco = null;
FonteLocal? local = null;
if (servidor is { Length: > 0 })
{
    var remota = new FonteRemota(new Uri(servidor));
    try { await remota.Conectar(); }
    catch (Exception ex) { Console.Error.WriteLine($"Não consegui conectar em {servidor}: {ex.Message}"); return 1; }
    fonte = remota;
}
else
{
    // o save do terminal fica na pasta do usuário, a menos que MAUSMORRAS_DADOS diga outra
    if (Environment.GetEnvironmentVariable("MAUSMORRAS_DADOS") is null)
        Environment.SetEnvironmentVariable("MAUSMORRAS_DADOS", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".mausmorras"));
    relogio = new Relogio(new Arquivo());
    local = new FonteLocal(relogio);
    fonte = local;
    laco = relogio.Rodar(parar.Token);
    _ = Task.Run(async () => { while (!parar.IsCancellationRequested) { local.Tirar(); await Task.Delay(150); } });
}

var interface_ = new Interface(fonte, dados);
Console.OutputEncoding = Encoding.UTF8;
Console.Write("\e[?1049h\e[?25l\e[2J");
Tela? anterior = null;
try
{
    var proximo = DateTime.UtcNow;
    while (!interface_.Sair && !parar.IsCancellationRequested && fonte is not FonteRemota { Erro: not null })
    {
        while (Console.KeyAvailable)
        {
            var k = Console.ReadKey(true);
            interface_.Tecla(k.Key, k.KeyChar, (k.Modifiers & ConsoleModifiers.Shift) != 0);
            proximo = DateTime.UtcNow;
        }
        if (DateTime.UtcNow >= proximo)
        {
            var tela = new Tela(Math.Max(60, Console.WindowWidth), Math.Max(24, Console.WindowHeight));
            interface_.Desenhar(tela);
            Console.Write(tela.ParaAnsi(anterior));
            anterior = tela;
            proximo = DateTime.UtcNow.AddMilliseconds(120);
        }
        await Task.Delay(15);
    }
}
finally
{
    Console.Write("\e[0m\e[?25h\e[?1049l");
}

parar.Cancel();
if (laco is not null) { try { await laco; } catch (OperationCanceledException) { } await relogio!.Encerrar(); }
if (fonte is FonteRemota r) { if (r.Erro is { } e) Console.Error.WriteLine("Conexão encerrada: " + e); r.Dispose(); }
return 0;
