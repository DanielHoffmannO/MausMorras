using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Nomes, nascimentos e crianças que crescem.</summary>
public sealed partial class Mundo
{
    private const int CiclosAteCrescer = 1800;

    private static readonly string[] NomesFemininos =
    {
        "Ana", "Camila", "Elisa", "Gabi", "Iara", "Karina", "Marina", "Olívia", "Quitéria", "Sofia", "Úrsula", "Wanda",
        "Brígida", "Dandara", "Freya", "Joana", "Luna", "Valquíria"
    };
    private static readonly string[] NomesMasculinos =
    {
        "Bento", "Davi", "Fábio", "Heitor", "João", "Lucas", "Nuno", "Pedro", "Rafa", "Tiago", "Vitor", "Zeca"
    };
    private static readonly string[] Sobrenomes = { "Pedra", "do Vale", "Ferreiro", "da Mata", "Corvo", "Lume", "Rocha", "Brisa" };

    public int LimiteDePopulacao => Math.Min(330, Populacao + Math.Max(0, Casas - 60) + CasasDePedra / 2);

    private Habitante NovoHabitante(bool crianca, string? sobrenome = null)
    {
        var id = ++_proximoId;
        var oficio = (id % 10) switch
        {
            0 => Oficio.Lenhador,
            1 => Oficio.Coletor,
            2 => Oficio.Pescador,
            3 or 4 or 5 => Oficio.Guerreira,
            _ => Oficio.Explorador
        };
        var feminino = oficio == Oficio.Guerreira || _random.Next(2) == 0;
        var nomes = feminino ? NomesFemininos : NomesMasculinos;
        var praca = Andares[0].Chegada;

        return new Habitante
        {
            Id = id,
            Nome = nomes[_random.Next(nomes.Length)],
            Sobrenome = sobrenome ?? Sobrenomes[_random.Next(Sobrenomes.Length)],
            Feminino = feminino,
            Oficio = oficio,
            Crianca = crianca,
            NascidoEm = Ciclo,
            Posicao = new Posicao(praca.X + _random.Next(-8, 9), praca.Y + _random.Next(-4, 5)),
            Fome = _random.Next(40)
        };
    }

    /// <summary>Uma criança nasce quando há comida, casas e gente adulta pra criá-la.</summary>
    private void Procriar()
    {
        if (Habitantes.Count >= LimiteDePopulacao || Comida < 60 || Casas * 5 < Habitantes.Count || HumorAdiaFilho()) return;

        var maes = Habitantes.Where(h => h.Feminino && !h.Crianca && h.Andar == 0 && h.Vida > h.VidaMaxima / 2).ToList();
        if (maes.Count == 0) return;
        var mae = maes[_random.Next(maes.Count)];

        Comida -= 20;
        Nascimentos++;
        var filho = NovoHabitante(crianca: true, mae.Sobrenome);
        filho.Posicao = mae.Posicao;
        Habitantes.Add(filho);
        RegistrarFilho(mae, filho);
        if (Nascimentos % 10 == 0) Anotar($"{mae.NomeCompleto} tem um filho: {filho.Nome}. Já são {Nascimentos} nascimentos.", Em(mae));
    }

    private void Crescer(Habitante h)
    {
        h.Crianca = false;
        h.Vida = h.VidaMaxima;
        // o ofício vem do que a vila mais precisa
        h.Oficio = h.Feminino && _random.Next(3) == 0 ? Oficio.Guerreira : _random.Next(6) switch
        {
            0 => Oficio.Lenhador,
            1 => Oficio.Coletor,
            2 => Oficio.Pescador,
            _ => Oficio.Explorador
        };
        if (Nascimentos % 25 == 0) Anotar($"{h.NomeCompleto} cresceu e virou {NomeDoOficio(h)}.", Em(h));
    }

    private static string NomeDoOficio(Habitante h) => h.Oficio switch
    {
        Oficio.Explorador => h.Feminino ? "exploradora" : "explorador",
        Oficio.Lenhador => h.Feminino ? "lenhadora" : "lenhador",
        Oficio.Coletor => h.Feminino ? "coletora" : "coletor",
        Oficio.Pescador => h.Feminino ? "pescadora" : "pescador",
        Oficio.Minerador => h.Feminino ? "mineradora" : "minerador",
        Oficio.Bardo => h.Feminino ? "bardesa" : "bardo",
        Oficio.Escritor => h.Feminino ? "escritora" : "escritor",
        _ => "guerreira"
    };
}
