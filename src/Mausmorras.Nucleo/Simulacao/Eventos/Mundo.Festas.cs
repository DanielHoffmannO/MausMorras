namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Festas das estações (uma decisão por estação) e pesquisas que a vila faz com custo e prazo.</summary>
public sealed partial class Mundo
{
    public const int DiaDaFesta = 4, DiasDeFesta = 4;

    /// <summary>Estação da última festa feita (-1 = nenhuma) e até quando ela faz efeito.</summary>
    public int FestaTipo { get; private set; } = -1;
    public long FestaAte { get; private set; }
    public int FestasFeitas { get; private set; }

    public bool EmFesta => FestaTipo >= 0 && Ciclo < FestaAte;

    public static readonly string[] NomesDasFestas = { "Festa do Plantio", "Torneio de Verão", "Festa da Colheita", "Feira do Inverno" };

    // ---- pesquisas ----
    public sealed record Pesquisa(string Nome, string Efeito, int Madeira, int Tesouro, int Dias);

    private static readonly Pesquisa[] PesquisasBase =
    {
        new("Arados de ferro", "As colheitas rendem mais vezes.", 100, 200, 2),
        new("Medicina", "Peste e frio ferem bem menos, e quem está ferido sara mais depressa.", 0, 300, 3),
        new("Silos", "A fome vem 15% mais devagar.", 300, 100, 3),
    };

    /// <summary>Bits das pesquisas prontas. Só uma anda por vez.</summary>
    public int PesquisasProntas { get; private set; }
    public int PesquisaAtual { get; private set; } = -1;
    public long PesquisaPronta { get; private set; }

    public bool Pesquisado(int n) => n >= 0 && n < 3 ? (PesquisasProntas & (1 << n)) != 0 : PesquisaNovaPronta(n);

    private bool BonusDeFesta(Estacao e) => EmFesta && FestaTipo == (int)e;
    private double FatorDePesquisaNaFome => (Pesquisado(2) ? 0.85 : 1) * (BonusDeFesta(Estacao.Inverno) ? 0.8 : 1);
    private int BonusDeColheita => (Pesquisado(0) ? 1 : 0) + (BonusDeFesta(Estacao.Primavera) ? 1 : 0);

    private void CuidarDasFestas()
    {
        if (PesquisaAtual >= 0 && Ciclo >= PesquisaPronta)
        {
            ConcluirPesquisa(PesquisaAtual);
            PesquisaAtual = -1;
        }
        if (Dia % DiasPorEstacao == DiaDaFesta && DecisaoPendente is null) ProporFesta();
        if (Pesquisado(1) && Dia % 2 == 0)
            foreach (var h in Habitantes.Where(h => h.Vida < h.VidaMaxima && h.Andar == 0)) h.Vida = Math.Min(h.VidaMaxima, h.Vida + h.VidaMaxima / 4);
    }

    /// <summary>Propõe a festa da estação atual; público para o teste.</summary>
    public void ProporFesta()
    {
        var e = Estacao;
        var (custo, texto, aceitar, peso) = e switch
        {
            Estacao.Primavera => ("100 de comida", "Sementes benzidas e dança entre as lavouras: a colheita rende mais por alguns dias.", "Festejar o plantio", Custa(0, 100, "colheita maior por alguns dias", 0)),
            Estacao.Verao => ("150 de tesouro", "As guerreiras medem forças diante da vila; todas aprendem com a disputa e o cofre ganha apostas.", "Fazer o torneio", Custa(150, 0, "guerreiras aprendem e as apostas rendem tesouro", 0)),
            Estacao.Outono => ("200 de comida", "Mesas postas na praça: ninguém passa fome e os visitantes deixam tesouro.", "Fazer a colheita festiva", Custa(0, 200, "ninguém com fome e tesouro dos visitantes", 0)),
            _ => ("150 de tesouro", "Mercadores armam barracas e trazem mantimentos; as fogueiras seguram a fome por dias.", "Abrir a feira", Custa(150, 0, "+300 de comida e menos fome por dias", 0))
        };
        Propor(NomesDasFestas[(int)e], $"{texto} Custa {custo}.", aceitar, "Poupar", new PesoDaDecisao(peso, OpcaoPeso.Nada("a festa não acontece")), sim =>
        {
            if (!sim) { Anotar($"{NomesDasFestas[(int)e]} não acontece este ano."); return; }
            Festejar(e);
        });
    }

    private void Festejar(Estacao e)
    {
        switch (e)
        {
            case Estacao.Primavera:
                if (Comida < 100) { Anotar("Falta comida pra festa do plantio."); return; }
                Comida -= 100;
                Anotar("** Festa do Plantio: a vila dança entre as lavouras; a colheita rende mais. **", Praca);
                break;
            case Estacao.Verao:
                if (Tesouro < 150) { Anotar("Falta tesouro pro torneio."); return; }
                Tesouro -= 150;
                foreach (var h in Habitantes.Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca)) GanharExperiencia(h, h.Nivel * 3);
                Tesouro += Habitantes.Count * 3;
                Anotar("** Torneio de Verão: as guerreiras aprendem na disputa e as apostas enchem o cofre. **", Praca);
                break;
            case Estacao.Outono:
                if (Comida < 200) { Anotar("Falta comida pra festa da colheita."); return; }
                Comida -= 200;
                foreach (var h in Habitantes) h.Fome = 0;
                Tesouro += Habitantes.Count * 5;
                Anotar("** Festa da Colheita: mesas fartas na praça, e os visitantes deixam tesouro. **", Praca);
                break;
            default:
                if (Tesouro < 150) { Anotar("Falta tesouro pra abrir a feira."); return; }
                Tesouro -= 150;
                Comida += 300;
                Anotar("** Feira do Inverno: mercadores trazem 300 de comida e as fogueiras seguram a fome. **", Praca);
                break;
        }
        FestaTipo = (int)e;
        FestaAte = Ciclo + DiasDeFesta * CiclosPorDia;
        FestasFeitas++;
        AnimarComFesta();
    }

    /// <summary>O jogador paga e a vila passa a pesquisar. Só uma por vez, e cada uma só uma vez.</summary>
    public void Pesquisar(int n)
    {
        if (n < 0 || n >= Pesquisas.Length || Pesquisado(n) || PesquisaAtual >= 0) return;
        if (FaltaParaPesquisar(n) is { } falta) { Anotar($"(você) {falta}"); return; }
        var p = Pesquisas[n];
        if (Tesouro < p.Tesouro || Madeira < p.Madeira) { Anotar($"(você) Falta material para pesquisar {p.Nome.ToLower()}."); return; }
        Tesouro -= p.Tesouro;
        Madeira -= p.Madeira;
        PesquisaAtual = n;
        PesquisaPronta = Ciclo + p.Dias * CiclosPorDia;
        Anotar($"(você) A vila começa a pesquisar {p.Nome.ToLower()} ({p.Dias} dias).");
    }

    private void RestaurarFestas(int? tipo, long? ate, int? feitas, int? prontas, int? atual, long? quando)
    {
        FestaTipo = tipo ?? -1; FestaAte = ate ?? 0; FestasFeitas = feitas ?? 0;
        PesquisasProntas = prontas ?? 0; PesquisaAtual = atual ?? -1; PesquisaPronta = quando ?? 0;
    }
}
