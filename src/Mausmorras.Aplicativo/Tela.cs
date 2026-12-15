using System.Text;

namespace Mausmorras.Aplicativo;

/// <summary>Uma grade de caracteres coloridos em memória. Desenha-se nela e depois se imprime como texto puro (testes) ou como ANSI (terminal).</summary>
sealed class Tela(int largura, int altura)
{
    public const int Padrao = -1;

    public readonly record struct Celula(char Letra, int Frente, int Fundo);

    public int Largura { get; } = largura;
    public int Altura { get; } = altura;
    private readonly Celula[] _celulas = Enumerable.Repeat(new Celula(' ', Padrao, Padrao), largura * altura).ToArray();

    public Celula this[int x, int y] => _celulas[y * Largura + x];

    public void Limpar() => Array.Fill(_celulas, new Celula(' ', Padrao, Padrao));

    public void Por(int x, int y, char letra, int frente = Padrao, int fundo = Padrao)
    {
        if (x < 0 || y < 0 || x >= Largura || y >= Altura) return;
        _celulas[y * Largura + x] = new Celula(letra, frente, fundo);
    }

    /// <summary>Muda só o fundo (para o cursor e a seleção) sem apagar o símbolo.</summary>
    public void Fundo(int x, int y, int fundo)
    {
        if (x < 0 || y < 0 || x >= Largura || y >= Altura) return;
        var c = _celulas[y * Largura + x];
        _celulas[y * Largura + x] = c with { Fundo = fundo };
    }

    /// <summary>Escreve o texto a partir de (x, y), cortando no limite da tela (ou de <paramref name="maximo"/>). Devolve onde parou.</summary>
    public int Texto(int x, int y, string texto, int frente = Padrao, int fundo = Padrao, int maximo = int.MaxValue)
    {
        foreach (var c in texto)
        {
            if (maximo-- <= 0) break;
            Por(x++, y, c, frente, fundo);
        }
        return x;
    }

    /// <summary>Uma moldura com título e o interior limpo.</summary>
    public void Caixa(int x, int y, int largura, int altura, string titulo = "", int borda = 0xc9a876)
    {
        for (var j = 0; j < altura; j++)
            for (var i = 0; i < largura; i++)
            {
                var canto = (i == 0 || i == largura - 1) && (j == 0 || j == altura - 1);
                var letra = canto ? (i == 0 ? (j == 0 ? '┌' : '└') : (j == 0 ? '┐' : '┘')) : j == 0 || j == altura - 1 ? '─' : i == 0 || i == largura - 1 ? '│' : ' ';
                Por(x + i, y + j, letra, borda, 0x15161b);
            }
        if (titulo.Length > 0) Texto(x + 2, y, " " + titulo + " ", 0xffffff, 0x15161b, largura - 4);
    }

    /// <summary>O texto das linhas, sem cores (para provas e para olhar a tela num log).</summary>
    public string ParaTexto()
    {
        var sb = new StringBuilder();
        for (var y = 0; y < Altura; y++)
        {
            var linha = new StringBuilder(Largura);
            for (var x = 0; x < Largura; x++) linha.Append(_celulas[y * Largura + x].Letra);
            sb.Append(linha.ToString().TrimEnd()).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>
    /// ANSI de truecolor. Só reenvia as linhas que mudaram desde <paramref name="anterior"/> (se tiver o mesmo tamanho);
    /// <paramref name="anterior"/> pode ser null para pintar tudo.
    /// </summary>
    public string ParaAnsi(Tela? anterior)
    {
        var sb = new StringBuilder();
        var igual = anterior is not null && anterior.Largura == Largura && anterior.Altura == Altura;
        for (var y = 0; y < Altura; y++)
        {
            if (igual && Enumerable.Range(0, Largura).All(x => this[x, y] == anterior![x, y])) continue;
            sb.Append("\e[").Append(y + 1).Append(";1H");
            int frente = -2, fundo = -2;
            for (var x = 0; x < Largura; x++)
            {
                var c = _celulas[y * Largura + x];
                if (c.Frente != frente)
                {
                    frente = c.Frente;
                    if (frente < 0) sb.Append("\e[39m"); else sb.Append("\e[38;2;").Append(frente >> 16 & 255).Append(';').Append(frente >> 8 & 255).Append(';').Append(frente & 255).Append('m');
                }
                if (c.Fundo != fundo)
                {
                    fundo = c.Fundo;
                    if (fundo < 0) sb.Append("\e[49m"); else sb.Append("\e[48;2;").Append(fundo >> 16 & 255).Append(';').Append(fundo >> 8 & 255).Append(';').Append(fundo & 255).Append('m');
                }
                sb.Append(c.Letra);
            }
        }
        return sb.Append("\e[0m").ToString();
    }

    public Tela Copia()
    {
        var t = new Tela(Largura, Altura);
        Array.Copy(_celulas, t._celulas, _celulas.Length);
        return t;
    }
}
