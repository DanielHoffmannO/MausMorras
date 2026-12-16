using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Grava o mundo inteiro e o traz de volta, pra ele sobreviver a um reinício do servidor.</summary>
public sealed partial class Mundo
{
    // subir quando o formato mudar de um jeito que um save antigo não sirva mais
    private const int VersaoDoSave = 2;

    private sealed record AndarSalvo(
        string Nome, int Profundidade, int Masmorra, Posicao Chegada, int? Pai, Posicao NoPai,
        List<Escada> Descidas, List<Posicao> Covil, bool NoCaminhoDoCovil, byte[] Celulas, byte[] Explorado,
        int? Largura = null, int? Altura = null); // sem tamanho = save do mapa antigo (600x400)

    private sealed record Escada(Posicao Posicao, int Andar);

    // Os campos acima de Extras são o formato antigo e ficam como estão (save antigo precisa carregar). Os de eventos, corrupção e magos
    // agora vão em Extras e este record só os lê quando o save é antigo.
    private sealed record Salvo(
        int Versao, long Ciclo, int ProximoId, int Comida, int Madeira, int Tesouro, int Mortes, int Abates,
        int Nascimentos, int Invasoes, int ChefesAbatidos, int AndarDoDragao,
        int Casas, int Lavouras, int Torres, bool Enfermaria, bool Ferraria, bool Taverna, bool Templo,
        bool Muralha, bool Arena, bool Mercado,
        List<Posicao> PosicoesDasTorres, List<Posicao> ObraDaMuralha, List<bool> Acampamentos, int[] Pisadas,
        List<AndarSalvo> Andares, List<Habitante> Habitantes, List<List<Monstro>> Monstros, List<string> Cronica,
        Dictionary<string, Lugar>? OndeFoi = null, List<Heroi>? Memoria = null,
        List<Cidade>? Cidades = null, int? Foco = null, int? Decreto = null, int? Capita = null,
        List<Posicao>? Reforcadas = null, List<Presa>? Presas = null, List<Brejeiro>? Brejeiros = null,
        int? FestaTipo = null, long? FestaAte = null, int? FestasFeitas = null, int? PesquisasProntas = null, int? PesquisaAtual = null, long? PesquisaPronta = null,
        Guerra? Guerra = null, Missao? Missao = null, int? GuerrasVividas = null, int? MissoesCumpridas = null,
        List<ResumoDoDia>? Historia = null,
        Dictionary<int, List<string>>? Feitos = null, int? Livros = null, List<int>? LivrosDe = null,
        int? MagosDerrubados = null, int? ZumbisLevantados = null, int[]? Fluxo = null,
        List<Posicao>? TesourosDeBioma = null, int? CorrupcaoEspalhada = null,
        int? EventoTipo = null, long? EventoInicio = null, long? EventoAte = null, int? EventoOnda = null, int? EventoAbates = null,
        long? EventoUltimoFim = null, int? EventoUltimoTipo = null, int? EventosFeitos = null,
        // a partir daqui NÃO se acrescenta campo: módulo novo guarda o estado em Extras (ver Mundo.Extras.cs e docs/ARQUITETURA.md)
        Dictionary<string, JsonElement>? Extras = null);

    /// <summary>O save inteiro, tudo de uma vez (testes e ferramentas). O jogo ao vivo usa <see cref="TirarInstantaneo"/> (Mundo.SalvarSemTravar.cs).</summary>
    public byte[] Salvar() => JsonSerializer.SerializeToUtf8Bytes(Montar(Andares.Select(Gravar).ToList(), _pisadas));

    private Salvo Montar(List<AndarSalvo> andares, int[] pisadas) => new Salvo(
        VersaoDoSave, Ciclo, _proximoId, Comida, Madeira, Tesouro, Mortes, Abates,
        Nascimentos, Invasoes, ChefesAbatidos, _andarDoDragao,
        Casas, Lavouras, Torres, TemEnfermaria, TemFerraria, TemTaverna, TemTemplo,
        TemMuralha, TemArena, TemMercado,
        PosicoesDasTorres, _obraDaMuralha.ToList(), _temAcampamento, pisadas,
        andares, Habitantes, Monstros, Cronica.ToList(), _ondeFoi, Memoria, Cidades, Foco, Decreto, CapitaId, Reforcadas.ToList(), Presas, Brejeiros,
        FestaTipo, FestaAte, FestasFeitas, PesquisasProntas, PesquisaAtual, PesquisaPronta,
        GuerraAtual, MissaoAtual, GuerrasVividas, MissoesCumpridas,
        Historia,
        GravarFeitos(), Livros, _livrosDe.OrderBy(i => i).ToList(),
        null, null, GravarFluxo(), _tesourosDeBioma.ToList(), null,
        null, null, null, null, null, null, null, null,
        GravarExtras());

    /// <exception cref="InvalidDataException">O arquivo não é um save desta versão.</exception>
    public static Mundo Carregar(byte[] dados, int semente)
    {
        var s = JsonSerializer.Deserialize<Salvo>(dados);
        if (s is null || s.Versao != VersaoDoSave) throw new InvalidDataException("save de outra versão");
        return new Mundo(s, semente);
    }

    private Mundo(Salvo s, int semente)
    {
        _random = new Random(semente);
        Ciclo = s.Ciclo;
        _proximoId = s.ProximoId;
        (Comida, Madeira, Tesouro) = (s.Comida, s.Madeira, s.Tesouro);
        (Mortes, Abates, Nascimentos, Invasoes, ChefesAbatidos) = (s.Mortes, s.Abates, s.Nascimentos, s.Invasoes, s.ChefesAbatidos);
        (Casas, Lavouras, Torres) = (s.Casas, s.Lavouras, s.Torres);
        (TemEnfermaria, TemFerraria, TemTaverna, TemTemplo) = (s.Enfermaria, s.Ferraria, s.Taverna, s.Templo);
        (TemMuralha, TemArena, TemMercado) = (s.Muralha, s.Arena, s.Mercado);
        _andarDoDragao = s.AndarDoDragao;
        PosicoesDasTorres.AddRange(s.PosicoesDasTorres);
        foreach (var p in s.ObraDaMuralha) _obraDaMuralha.Enqueue(p);
        _temAcampamento = s.Acampamentos;
        _pisadas = s.Pisadas;

        // a superfície guarda o tamanho dela; save antigo não guarda e era 600x400
        (LarguraDaVila, AlturaDaVila) = (s.Andares[0].Largura ?? LarguraAntiga, s.Andares[0].Altura ?? AlturaAntiga);
        foreach (var a in s.Andares) Andares.Add(Restaurar(a, Andares.Count));
        Habitantes.AddRange(s.Habitantes);
        Memoria.AddRange(s.Memoria ?? new());
        Cidades.AddRange(s.Cidades ?? new());
        Foco = Math.Clamp(s.Foco ?? 0, 0, Focos.Length - 1);
        Decreto = Math.Clamp(s.Decreto ?? 0, 0, Decretos.Length - 1);
        CapitaId = s.Capita;
        foreach (var p in s.Reforcadas ?? new()) Reforcadas.Add(p);
        RestaurarFestas(s.FestaTipo, s.FestaAte, s.FestasFeitas, s.PesquisasProntas, s.PesquisaAtual, s.PesquisaPronta);
        RestaurarGuerras(s.Guerra, s.Missao, s.GuerrasVividas, s.MissoesCumpridas);
        RestaurarFluxo(s.Fluxo);
        Historia.AddRange((s.Historia ?? new()).TakeLast(DiasDeHistoria));
        ReconhecerObras();
        ReconhecerBarcos();
        ReconhecerFogo();
        Presas.AddRange(s.Presas ?? new());
        _presasPovoadas = s.Presas is not null; // save antigo: a caça nasce no primeiro ciclo
        Brejeiros.AddRange(s.Brejeiros ?? new());
        _brejeirosPovoados = s.Brejeiros is not null; // save antigo: os bichos do pântano nascem no primeiro ciclo
        Monstros.AddRange(s.Monstros);
        foreach (var m in Monstros[0]) Encorpar(m, 0); // o tamanho vem da espécie; save antigo não guarda corpo
        foreach (var g in MasmorrasDeGigante) PrepararMasmorraDeGigante(g, povoar: true); // save antigo: a gruta gelada e o vulcão são abertos ao carregar
        foreach (var linha in s.Cronica) Cronica.Enqueue(linha);
        foreach (var (linha, onde) in s.OndeFoi ?? new()) _ondeFoi[linha] = onde;
        RestaurarLetras(s.Feitos, s.Livros, s.LivrosDe); // save antigo: sem livros

        _tesourosDeBioma.AddRange(s.TesourosDeBioma ?? new()); // save antigo: sem biomas
        CarregarExtras(s); // eventos, corrupção, magos... (save antigo: cada módulo lê os campos antigos do Salvo)
        ReconhecerBiomas();
        AtualizarDescidas();
        DesenharPaisagem();
        AtualizarTesouros();
        for (var n = 0; n < Andares.Count; n++) MarcarMonstros(n);
    }

    private static AndarSalvo Gravar(Andar a)
    {
        int largura = a.Mapa.Largura, altura = a.Mapa.Altura;
        var celulas = new byte[largura * altura];
        var explorado = new byte[largura * altura];
        a.Mapa.CopiarParaSalvar(celulas, explorado);

        return new AndarSalvo(a.Nome, a.Profundidade, a.Masmorra, a.Chegada, a.Pai, a.NoPai,
            a.Descidas.Select(d => new Escada(d.Key, d.Value)).ToList(), a.Covil.ToList(), a.NoCaminhoDoCovil, celulas, explorado, largura, altura);
    }

    private Andar Restaurar(AndarSalvo s, int indice)
    {
        var (largura, altura) = s.Profundidade == 0 ? (LarguraDaVila, AlturaDaVila) : (LarguraDasCavernas, AlturaDasCavernas);
        if (s.Celulas.Length != largura * altura) throw new InvalidDataException("mapa de outro tamanho");

        var mapa = new MapaDaMasmorra(largura, altura);
        for (var x = 0; x < largura; x++)
            for (var y = 0; y < altura; y++)
                mapa[x, y] = (TipoDeCelula)s.Celulas[y * largura + x];

        var andar = new Andar(indice, s.Nome, s.Profundidade, s.Masmorra, mapa, s.Chegada)
        {
            Pai = s.Pai, NoPai = s.NoPai, NoCaminhoDoCovil = s.NoCaminhoDoCovil
        };
        foreach (var d in s.Descidas) andar.Descidas[d.Posicao] = d.Andar;
        andar.Covil.UnionWith(s.Covil);
        for (var x = 0; x < largura; x++)
            for (var y = 0; y < altura; y++)
                if (s.Explorado[y * largura + x] == 1) andar.Revelar(new Posicao(x, y), 0);
        return andar;
    }
}
