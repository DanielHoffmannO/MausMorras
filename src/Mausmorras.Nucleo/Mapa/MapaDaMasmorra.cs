namespace Mausmorras.Nucleo.Mapa;

public sealed class MapaDaMasmorra
{
    // vetores planos (y * Largura + x): as buscas varrem o mapa inteiro e assim ficam no cache
    private readonly TipoDeCelula[] _celulas;
    private readonly bool[] _explorada;
    private readonly byte[] _passavel;

    /// <summary>Um byte por célula (y * Largura + x): 1 se dá pra andar. Só leitura: a buscas de caminho usam direto, sem passar pelo switch.</summary>
    public byte[] Passavel => _passavel;

    /// <summary>O tipo de cada célula (y * Largura + x). Só leitura: varreduras grandes usam direto, sem o indexador.</summary>
    public TipoDeCelula[] Celulas => _celulas;

    // tabela pelo valor do tipo, pra o setter não precisar do switch
    private static readonly bool[] TabelaDeLivres = CriarTabela();
    private static bool[] CriarTabela()
    {
        var valores = Enum.GetValues<TipoDeCelula>();
        var tabela = new bool[valores.Max(v => (int)v) + 1];
        foreach (var v in valores) tabela[(int)v] = CalcularLivre(v);
        return tabela;
    }
    private static bool CalcularLivre(TipoDeCelula t) => t switch
    {
        TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada or TipoDeCelula.Pedra or TipoDeCelula.Casa or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.Plantacao
            or TipoDeCelula.Muralha or TipoDeCelula.Torre or TipoDeCelula.Enfermaria or TipoDeCelula.Ferraria or TipoDeCelula.Taverna or TipoDeCelula.Templo
            or TipoDeCelula.Arena or TipoDeCelula.Mercado or TipoDeCelula.Biblioteca or TipoDeCelula.Estatua or TipoDeCelula.Castelo or TipoDeCelula.CasaDePedra or TipoDeCelula.Mina or TipoDeCelula.Mangue or TipoDeCelula.Barco or TipoDeCelula.Geleira or TipoDeCelula.Basalto or TipoDeCelula.Cacto or TipoDeCelula.MataDensa or TipoDeCelula.CogumeloGigante or TipoDeCelula.Pinheiro or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos or TipoDeCelula.CristalSagrado => false,
        _ => true
    };

    public int Largura { get; }
    public int Altura { get; }

    public MapaDaMasmorra(int largura, int altura)
    {
        Largura = largura;
        Altura = altura;
        _celulas = new TipoDeCelula[largura * altura];
        _explorada = new bool[largura * altura];
        _passavel = new byte[largura * altura];
        Array.Fill(_celulas, TipoDeCelula.Parede);
    }

    public TipoDeCelula this[int x, int y]
    {
        get => DentroDosLimites(x, y) ? _celulas[y * Largura + x] : TipoDeCelula.Parede;
        set
        {
            if (!DentroDosLimites(x, y)) return;
            _celulas[y * Largura + x] = value;
            _passavel[y * Largura + x] = TabelaDeLivres[(int)value] ? (byte)1 : (byte)0;
        }
    }

    public bool DentroDosLimites(int x, int y) => x >= 0 && x < Largura && y >= 0 && y < Altura;

    public bool EhCaminhavel(int x, int y) => DentroDosLimites(x, y) && _passavel[y * Largura + x] != 0;

    public bool EhCaminhavel(Posicao p) => EhCaminhavel(p.X, p.Y);

    public bool EhOpaca(int x, int y) => !DentroDosLimites(x, y) || this[x, y] is TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada or TipoDeCelula.Casa or TipoDeCelula.CasaDePedra;

    public bool FoiExplorada(int x, int y) => DentroDosLimites(x, y) && _explorada[y * Largura + x];

    public void MarcarExplorada(int x, int y)
    {
        if (DentroDosLimites(x, y))
            _explorada[y * Largura + x] = true;
    }
}
