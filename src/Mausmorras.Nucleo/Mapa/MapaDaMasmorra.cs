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
            or TipoDeCelula.Arena or TipoDeCelula.Mercado or TipoDeCelula.Biblioteca or TipoDeCelula.Estatua or TipoDeCelula.Castelo or TipoDeCelula.CasaDePedra or TipoDeCelula.Mina or TipoDeCelula.Mangue or TipoDeCelula.Barco or TipoDeCelula.Geleira or TipoDeCelula.Basalto or TipoDeCelula.Cacto or TipoDeCelula.MataDensa or TipoDeCelula.CogumeloGigante or TipoDeCelula.Pinheiro or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos or TipoDeCelula.CristalSagrado or TipoDeCelula.Veio => false,
        _ => true
    };

    private int _versao;

    /// <summary>Sobe a cada mudança de célula ou de exploração. Quem manda o mapa pela rede compara com a última versão que mandou e só confere célula a célula quando mudou.</summary>
    public int Versao => Volatile.Read(ref _versao);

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
            var i = y * Largura + x;
            if (_celulas[i] == value) return; // nada mudou: a versão não sobe
            _celulas[i] = value;
            _passavel[i] = TabelaDeLivres[(int)value] ? (byte)1 : (byte)0;
            _versao++;
        }
    }

    /// <summary>Quantas células são do tipo <paramref name="tipo"/>.</summary>
    public int Contar(TipoDeCelula tipo)
    {
        var total = 0;
        for (var x = 0; x < Largura; x++)
            for (var y = 0; y < Altura; y++)
                if (this[x, y] == tipo) total++;
        return total;
    }

    public bool DentroDosLimites(int x, int y) => x >= 0 && x < Largura && y >= 0 && y < Altura;

    public bool EhCaminhavel(int x, int y) => DentroDosLimites(x, y) && _passavel[y * Largura + x] != 0;

    public bool EhCaminhavel(Posicao p) => EhCaminhavel(p.X, p.Y);

    public bool EhOpaca(int x, int y) => !DentroDosLimites(x, y) || this[x, y] is TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada or TipoDeCelula.Casa or TipoDeCelula.CasaDePedra;

    public bool FoiExplorada(int x, int y) => DentroDosLimites(x, y) && _explorada[y * Largura + x];

    public void MarcarExplorada(int x, int y)
    {
        if (!DentroDosLimites(x, y)) return;
        var i = y * Largura + x;
        if (_explorada[i]) return;
        _explorada[i] = true;
        _versao++;
    }

    /// <summary>Copia o mapa pro save: um byte por célula e um byte (0 ou 1) de explorada, cada um com o tamanho Largura * Altura.</summary>
    public void CopiarParaSalvar(byte[] celulas, byte[] explorado)
    {
        for (var i = 0; i < _celulas.Length; i++)
        {
            celulas[i] = (byte)_celulas[i];
            explorado[i] = _explorada[i] ? (byte)1 : (byte)0;
        }
    }

    /// <summary>Copia o mapa como a rede o vê: o tipo da célula, ou 255 se ainda não foi explorada.</summary>
    public void CopiarParaRede(byte[] destino)
    {
        for (var i = 0; i < _celulas.Length; i++)
            destino[i] = _explorada[i] ? (byte)_celulas[i] : (byte)255;
    }
}
