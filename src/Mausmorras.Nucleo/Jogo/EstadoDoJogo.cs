using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Itens;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

public sealed partial class EstadoDoJogo
{
    private static readonly Posicao[] Direcoes = { Direcao.Norte, Direcao.Sul, Direcao.Leste, Direcao.Oeste };

    private readonly List<string> _mensagens = new();
    private readonly List<string> _conversas = new();
    private Dictionary<Posicao, Item> _itensNoChao = new();
    private readonly List<Item> _bau = new();
    private MapaDaMasmorra? _mapaDaVila;
    private IReadOnlyList<Sala> _salasDaVila = Array.Empty<Sala>();
    private Posicao _ultimaDirecao = Direcao.Sul;
    private int _turno;
    private bool _vilaTotalmenteExplorada;
    private bool _existeCasaNaVila;
    private bool _primeiroAbrigoConstruido;
    private int _numeroDeCasas; // quantas casas ja foram construidas -- usado pra decidir se falta gente sem casa (ver NumeroDeCasasAlvo)
    private readonly List<(Posicao Posicao, int TurnoDeExpiracao)> _fogueirasAtivas = new();
    private readonly Dictionary<Posicao, int> _proximaColheitaDisponivel = new();
    private int _largura;
    private int _altura;
    private Random _random = new();
    private List<Personagem> _personagens = new();
    private int _indiceSelecionado;
    private List<Bicho> _bichos = new();
    private List<Monstro> _monstros = new();

    public MapaDaMasmorra Mapa { get; private set; } = null!;
    public IReadOnlyList<Sala> Salas { get; private set; } = Array.Empty<Sala>();
    public Personagem Personagem => _personagens[_indiceSelecionado];
    public IReadOnlyList<Personagem> Personagens => _personagens;
    public int IndiceSelecionado => _indiceSelecionado;
    public int Madeira { get; private set; }
    public int Ouro { get; private set; }

    public IEnumerable<Personagem> PersonagensNoLocalAtual =>
        LocalAtual == TipoDeLocal.Vila ? _personagens.Where(EstaNaVila) : new[] { Personagem };
    public IReadOnlyList<Bicho> BichosNoLocalAtual => LocalAtual == TipoDeLocal.Vila ? _bichos : Array.Empty<Bicho>();
    public IReadOnlyList<Monstro> MonstrosNoLocalAtual => LocalAtual == TipoDeLocal.Masmorra ? _monstros : Array.Empty<Monstro>();
    public int Andar { get; private set; } = 1;
    public TipoDeLocal LocalAtual => Andar == 0 ? TipoDeLocal.Vila : TipoDeLocal.Masmorra;
    public IReadOnlySet<Posicao> CelulasVisiveis { get; private set; } = new HashSet<Posicao>();
    public bool TodosVisiveis { get; private set; }
    public IReadOnlyList<string> Mensagens => _mensagens;
    public IReadOnlyList<string> Conversas => _conversas;
    public IReadOnlyList<Item> Bau => _bau;
    public bool Morto => Personagem.Vida <= 0;

    // nenhum adulto nem crianca sobrevive em lugar nenhum (nem em expedicao) -- sem chance de
    // recuperacao. computado (nao um campo salvo) pra sempre refletir o estado atual de _personagens
    public bool JogoEncerrado => Morto && !_personagens.Any(p => p.Vida > 0);

    // nenhum adulto vivo, mas ainda ha crianca(s) que podem crescer e virar controlaveis (ver
    // AtualizarCrescimento) -- diferente de JogoEncerrado, ainda e recuperavel: basta manter o Modo
    // Observador rodando ate alguma completar TurnosParaCrescer
    public bool SoRestamCriancas => Morto && !JogoEncerrado && !_personagens.Any(p => p.Vida > 0 && !p.EhCrianca);
    public int PopulacaoTotal => _personagens.Count; // inclui falecidos -- historico da colonia inteira, nao so quem sobrou
    public int Turno => _turno;
    public bool EhDia => (_turno / TurnosPorMetadeDoDia) % 2 == 0;
    public int Dia => _turno / (TurnosPorMetadeDoDia * 2) + 1;
    public ModoDeJogo Modo { get; private set; } = ModoDeJogo.Jogando;

    public EstadoDoJogo(int largura, int altura, int? seed = null)
    {
        _largura = largura;
        _altura = altura;
        _random = seed.HasValue ? new Random(seed.Value) : new Random();

        var spawn = PrepararVila();

        // vida maxima nunca pode empatar entre dois fundadores: como a fome sobe igual pra todo
        // mundo, um empate faria os dois morrerem no mesmo turno, sem ninguem vivo pra
        // TransferirControleAoMorrer passar o controle adiante. tentativa limitada (mesmo padrao de
        // TentarNascerBicho): se NumeroDeFundadores algum dia superar a quantidade de valores
        // distintos possiveis no intervalo, aceita um empate em vez de travar buscando o impossivel
        var vidasMaximasUsadas = new List<int>();
        for (var i = 0; i < NumeroDeFundadores; i++)
        {
            var vidaMaxima = VidaMaximaAleatoria();
            for (var tentativa = 0; tentativa < 20 && vidasMaximasUsadas.Contains(vidaMaxima); tentativa++)
                vidaMaxima = VidaMaximaAleatoria();
            vidasMaximasUsadas.Add(vidaMaxima);

            _personagens.Add(new Personagem(new Posicao(spawn.X + i, spawn.Y), vidaMaxima) { Traco = TracoAleatorio(), Nome = EscolherNome() });
        }
        _indiceSelecionado = 0;

        for (var i = 0; i < PopulacaoAlvoDeBichos; i++)
            TentarNascerBicho();

        AdicionarMensagem("Você acorda na vila.");
        AtualizarVisibilidade();
    }

    private EstadoDoJogo()
    {
    }
    private int VidaMaximaAleatoria() => _random.Next(VidaMaximaMinimaFundador, VidaMaximaMaximaFundador + 1);

    public bool SelecionarProximoPersonagem()
    {
        if (LocalAtual != TipoDeLocal.Vila)
            return false;

        if (_personagens.Count(p => p.Vida > 0 && !p.EhCrianca && EstaNaVila(p)) <= 1)
            return false;

        var indice = _indiceSelecionado;
        do
        {
            indice = (indice + 1) % _personagens.Count;
        } while (_personagens[indice].Vida <= 0 || _personagens[indice].EhCrianca || !EstaNaVila(_personagens[indice]));

        _indiceSelecionado = indice;
        AdicionarMensagem("Você assume o controle de outra pessoa.");
        AtualizarVisibilidade();
        return true;
    }

    public void AlternarModo() =>
        Modo = Modo == ModoDeJogo.Jogando ? ModoDeJogo.Observador : ModoDeJogo.Jogando;

    public void AvancarTurno()
    {
        var eraDia = EhDia;
        _turno++;

        if (LocalAtual == TipoDeLocal.Vila && eraDia != EhDia)
        {
            AdicionarMensagem(EhDia ? "O dia amanhece sobre a vila." : "A noite cai sobre a vila.");
            if (EhDia)
            {
                RegenerarArvores();
                for (var i = 0; i < TentativasDeNascimentoDeBichoPorDia; i++)
                    TentarNascerBicho();
            }
        }

        TentarConverterOuroEmMadeiraSeNecessario();
        PensarPersonagensAutonomos();
        ResolverExpedicoesAutonomas();
        TentarNascerCrianca();
        AtualizarCrescimento();
        // a caca precisa ser checada ANTES do bicho se mover: se checasse depois, um bicho que
        // acabou de ser pisado por um personagem poderia escapar no mesmo turno so por ter
        // sorteado um passo pra longe antes da checagem rodar
        VerificarCacaEncontros();
        MoverBichos();
        MoverMonstros();
        AtualizarNecessidade(p => p.Fome, (p, v) => p.Fome = v, FomeMaxima, FomePorTurno, DanoPorFomeMaxima, "está faminta", "morreu de fome", "fome");
        // criancas ficam de fora do rastreamento de sono (ver AtualizarNecessidade) -- elas nao tem
        // como chegar sozinhas na cama, entao contariam apenas como uma exaustao inevitavel
        AtualizarNecessidade(p => p.Sono, (p, v) => p.Sono = v, SonoMaximo, SonoPorTurno, DanoPorSonoMaximo, "está com sono", "morreu de exaustão", "sono", AlivioDoSono, SonoMinimoAoDescansar, ignorarCriancas: true);
        AtualizarTemperatura();
        AtualizarFogueiras();
        AtualizarRegeneracao();
        AtualizarCuraDeAversao();
        TransferirControleAoMorrer();
        AtualizarVisibilidade();
    }

    private void TransferirControleAoMorrer()
    {
        if (Personagem.Vida > 0)
            return;

        var indiceVivo = _personagens.FindIndex(p => p.Vida > 0 && !p.EhCrianca && EstaNaVila(p));
        if (indiceVivo < 0)
            return; // ninguém vivo — fim de jogo fica pra outra fase

        if (LocalAtual != TipoDeLocal.Vila)
        {
            PrepararVila(); // troca Mapa/Salas/Andar pra vila; quem sobrou ja esta la, nao reatribui Posicao
            AdicionarMensagem("Seu controle retorna à vila.");
        }

        _indiceSelecionado = indiceVivo;
    }

    // o selecionado so tem posicao valida no mapa da vila se estiver de fato la;
    // se estiver na masmorra (possivel entrar em Observador de la dentro), as coordenadas
    // dele nao correspondem ao mapa da vila mesmo que numericamente coincidam com algo de la.
    // quem esta em expedicao autonoma tambem nao esta na vila, mesmo sem ser o selecionado
    private bool EstaNaVila(Personagem p) =>
        !p.EstaEmExpedicao && (!ReferenceEquals(p, Personagem) || LocalAtual == TipoDeLocal.Vila);
    private static bool EstaAdjacente(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) <= 1;
    private static int DistanciaAte(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private void AtualizarVisibilidade()
    {
        if (LocalAtual == TipoDeLocal.Vila && EhDia)
        {
            TodosVisiveis = true;

            // a exploração é permanente: só precisamos marcar o mapa inteiro uma única vez,
            // não a cada passo — daí em diante isso vira um no-op O(1).
            if (!_vilaTotalmenteExplorada)
            {
                for (var x = 0; x < Mapa.Largura; x++)
                    for (var y = 0; y < Mapa.Altura; y++)
                        Mapa.MarcarExplorada(x, y);

                _vilaTotalmenteExplorada = true;
            }

            return;
        }

        TodosVisiveis = false;
        var raio = LocalAtual == TipoDeLocal.Vila ? RaioDeVisaoNoiteNaVila : RaioDeVisao;

        var visiveis = new HashSet<Posicao>();
        if (Modo == ModoDeJogo.Observador)
        {
            // um personagem morto nao enxerga nada -- so os vivos contribuem area visivel
            foreach (var p in PersonagensNoLocalAtual.Where(p => p.Vida > 0))
                visiveis.UnionWith(CampoDeVisao.Calcular(Mapa, p.Posicao, raio));
        }
        else
        {
            visiveis.UnionWith(CampoDeVisao.Calcular(Mapa, Personagem.Posicao, raio));
        }

        if (LocalAtual == TipoDeLocal.Vila)
            foreach (var fogueira in _fogueirasAtivas)
                visiveis.UnionWith(CampoDeVisao.Calcular(Mapa, fogueira.Posicao, RaioDeVisaoDaFogueira));

        CelulasVisiveis = visiveis;

        foreach (var celula in CelulasVisiveis)
            Mapa.MarcarExplorada(celula.X, celula.Y);
    }
}
