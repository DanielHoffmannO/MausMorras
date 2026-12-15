using System.Text.Json;
using Mausmorras.Nucleo.Rede;
using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Aplicativo;

/// <summary>
/// Provas do cliente de terminal (<c>dotnet Mausmorras.Aplicativo.dll --teste</c>), sem terminal de verdade: monta o mundo em processo,
/// desenha a tela numa grade em memória e confere o texto. Imprime a tela de 120x40 no fim para olhar.
/// </summary>
static class Provas
{
    private static void Confere(bool ok, string msg) { if (!ok) throw new Exception("terminal: " + msg); }

    public static int Rodar()
    {
        try
        {
            var pasta = Path.Combine(Path.GetTempPath(), "mm-terminal-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("MAUSMORRAS_DADOS", pasta);

            var dados = Dados.Carregar();
            Confere(dados.Celulas.Count > 50 && dados.Celulas[5].Letra == ',' && dados.Monstros.Count > 8, $"dados do navegador mal lidos ({dados.Celulas.Count} células)");
            Confere(dados.Oficios.Count >= 8 && dados.Obras.Any(o => o.Tipo == "casa") && !dados.Obras.Any(o => o.Tipo == "grupo"), "ofícios/obras mal lidos");
            Console.WriteLine($"dados ok · {dados.Celulas.Count} células, {dados.Monstros.Count} monstros, {dados.Oficios.Count} ofícios, {dados.Obras.Count} obras");

            var relogio = new Relogio(new Arquivo());
            var fonte = new FonteLocal(relogio);
            var ui = new Interface(fonte, dados);
            var tela = new Tela(120, 40);

            // aquece um pouco o mundo (as pessoas saem de casa e a crônica enche)
            var mundoPronto = false;
            fonte.Tirar();
            relogio.Velocidade = 1;
            for (var i = 0; i < 40 && !mundoPronto; i++) { relogio.Passo(30); fonte.Tirar(); mundoPronto = fonte.Atual!.Quadro.Lista("cronica").Any(); }

            string Foto() { fonte.Tirar(); ui.Desenhar(tela); return tela.ParaTexto(); }
            var q = fonte.Atual!.Quadro;
            var texto = Foto();
            Confere(texto.Contains($"dia {q.Int("dia")}"), "o dia não aparece");
            Confere(texto.Contains($"comida {q.Int("comida")}"), "a comida não aparece");
            Confere(texto.Contains($"madeira {q.Int("madeira")}") && texto.Contains($"tesouro {q.Int("tesouro")}") && texto.Contains($"gente {q.Int("vivos")}"), "recursos não aparecem");
            Confere(texto.Contains('@'), "ninguém no mapa");
            Confere(texto.Contains("Esc sai"), "faltou a linha de teclas");
            Confere(texto.Split('\n').Length <= 41, "tela maior que o terminal");

            // painéis por teclado
            ui.Tecla(ConsoleKey.C, 'c');
            var construir = Foto();
            Confere(construir.Contains("Construir em") && construir.Contains("Casa"), "menu de construir não abriu");
            ui.Tecla(ConsoleKey.Escape, '\e');
            Confere(!ui.JanelaAberta, "Esc não fechou o menu");

            ui.Tecla(ConsoleKey.P, 'p');
            Confere(Foto().Contains("Pesquisas"), "painel de pesquisas não abriu");
            ui.Tecla(ConsoleKey.Escape, '\e');
            ui.Tecla(ConsoleKey.D, 'd');
            Confere(Foto().Contains("Decis"), "painel de decisões não abriu");
            ui.Tecla(ConsoleKey.Escape, '\e');
            ui.Tecla(ConsoleKey.Enter, '\r');
            Confere(Foto().Contains("Ordens"), "menu de ordens não abriu");
            var ordens = tela.ParaTexto();
            ui.Tecla(ConsoleKey.Escape, '\e');

            // o cursor anda e a tela diz onde ele está
            var (x0, y0) = ui.Cursor;
            ui.Tecla(ConsoleKey.RightArrow, '\0'); ui.Tecla(ConsoleKey.DownArrow, '\0', shift: true);
            Confere(ui.Cursor == (x0 + 1, y0 + 8), "o cursor não andou");
            Confere(Foto().Contains($"({x0 + 1},{y0 + 8})"), "a tela não mostra o cursor");

            // velocidade e pausa chegam ao mesmo relógio do servidor
            ui.Tecla(ConsoleKey.D3, '3'); Confere(relogio.Velocidade == 10, "tecla 3 não mudou a velocidade");
            ui.Tecla(ConsoleKey.Spacebar, ' '); Confere(relogio.Velocidade == 0, "espaço não pausou");
            ui.Tecla(ConsoleKey.D1, '1'); Confere(relogio.Velocidade == 1, "tecla 1 não mudou a velocidade");

            // uma ordem vira o MESMO comando do navegador: construir casa no cursor responde na crônica (com ou sem madeira)
            ui.Tecla(ConsoleKey.C, 'c'); ui.Tecla(ConsoleKey.D1, '1');
            Foto();
            var recente = fonte.Atual!.Quadro.Lista("cronica").FirstOrDefault().Texto("texto");
            var construiu = fonte.Atual.Quadro.Int("casas") > q.Int("casas");
            Confere(recente.Contains("(você)") || construiu, $"o comando de construir não chegou ao mundo (cronica: {recente}; janela {ui.JanelaAberta}; cursor {ui.Cursor})");

            // trocar de andar
            if (fonte.Atual.Quadro.Lista("andares").Count() > 1)
            {
                ui.Tecla(ConsoleKey.Tab, '\t');
                Confere(fonte.AndarPedido == 1, "Tab não pediu o outro andar");
                Confere(Foto().Contains("Caverna"), "a tela não mostra a caverna");
                Foto(); ui.Tecla(ConsoleKey.Tab, '\t');
                for (var i = 0; i < 20 && fonte.AndarPedido != 0; i++) { Foto(); ui.Tecla(ConsoleKey.Tab, '\t'); }
                Confere(fonte.AndarPedido == 0, "Tab não volta à vila");
                Foto();
            }

            // ANSI: pinta tudo uma vez e depois só o que mudou
            var cheio = tela.ParaAnsi(null);
            Confere(cheio.Contains("\e[38;2;") && tela.ParaAnsi(tela.Copia()).Length < cheio.Length / 10, "saída ANSI estranha");

            Console.WriteLine("terminal ok · telas conferidas · comandos chegam ao mundo");
            Console.WriteLine("---- tela 120x40 ----");
            Console.Write(texto);
            Console.WriteLine("---- menu de ordens ----");
            Console.Write(ordens);
            try { Directory.Delete(pasta, true); } catch (IOException) { }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FALHOU: " + ex);
            return 1;
        }
    }
}
