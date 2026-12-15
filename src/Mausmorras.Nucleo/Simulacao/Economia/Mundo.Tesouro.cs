namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// A economia do tesouro: de onde o dinheiro vem e pra onde vai a cada dia, uma reserva mínima que o gasto
/// automático nunca toca e um teto diário pra forja, festa e casas de pedra. O que o jogador manda gastar
/// (pesquisa, apoio, fúria, obras, decretos) continua podendo usar tudo.
/// </summary>
public sealed partial class Mundo
{
    public enum Fonte { Outros, Caravanas, Saque, Minerio, Forja, Festa, Casas, Obras }

    private static readonly string[] NomesDasFontes = { "outros", "caravanas", "saque", "minério", "forja", "festa", "casas", "obras" };
    private const int ReservaBase = 150;

    private int _tesouro;
    private Fonte _fonte;
    private readonly int[] _entrou = new int[8], _saiu = new int[8];
    /// <summary>O total que entrou ontem, anteontem e há três dias.</summary>
    private readonly int[] _entrouAntes = new int[3];

    public int Tesouro { get => _tesouro; private set { Registrar(value - _tesouro); _tesouro = value; } }

    private void Registrar(int delta)
    {
        if (delta > 0) _entrou[(int)_fonte] += delta; else _saiu[(int)_fonte] -= delta;
    }

    private void Ganhar(Fonte fonte, int quanto) { var antes = _fonte; _fonte = fonte; Tesouro += quanto; _fonte = antes; }
    private void Gastar(Fonte fonte, int quanto) { var antes = _fonte; _fonte = fonte; Tesouro -= quanto; _fonte = antes; }

    public int EntrouHoje => _entrou.Sum();
    public int SaiuHoje => _saiu.Sum();
    public int SaiuHojeEm(Fonte fonte) => _saiu[(int)fonte];

    /// <summary>Uma linha pra tela: "+X / −Y (forja A, festa B…)", só com o que saiu.</summary>
    public string TesouroHoje
    {
        get
        {
            var saidas = Enumerable.Range(1, 7).Where(i => _saiu[i] > 0).Select(i => $"{NomesDasFontes[i]} {_saiu[i]}").ToList();
            if (_saiu[0] > 0) saidas.Add($"outros {_saiu[0]}");
            var texto = $"+{EntrouHoje} / −{SaiuHoje}";
            return saidas.Count == 0 ? texto : $"{texto} ({string.Join(", ", saidas)})";
        }
    }

    /// <summary>O que o gasto automático nunca toca: cresce com a população e soma a reserva da obra grande da vez.</summary>
    public int ReservaMinima => ReservaBase + Habitantes.Count * 5;
    public int ReservaAutomatica => ReservaMinima + Reserva;

    /// <summary>Quanto a forja e as casas de pedra juntas podem gastar no dia: um pouco mais que o mínimo e uma parte do que entrou.</summary>
    private int VerbaDoDia => 80 + Math.Max(EntrouHoje, _entrouAntes[0]) * 30 / 100 + Excedente / 8;

    /// <summary>O que passa da reserva: quando o cofre enche demais, o teto afrouxa pra a vila não ficar rica e parada.</summary>
    private int Excedente => Math.Max(0, Tesouro - ReservaAutomatica);
    private int GastoAutomaticoHoje => _saiu[(int)Fonte.Forja] + _saiu[(int)Fonte.Casas];

    private bool PodeGastarAuto(int preco, Fonte fonte)
    {
        if (Tesouro - preco < ReservaAutomatica) return false;
        var teto = fonte == Fonte.Casas ? VerbaDoDia / 3 : VerbaDoDia;
        var jaGasto = fonte == Fonte.Casas ? _saiu[(int)Fonte.Casas] : GastoAutomaticoHoje;
        return jaGasto + preco <= teto;
    }

    /// <summary>A festa é rara e cara: pode custar até metade do que entrou nos últimos quatro dias, mais uma fatia do excedente.</summary>
    private bool PodeFestejar(int custo) =>
        Tesouro - custo >= ReservaAutomatica && custo <= (EntrouHoje + _entrouAntes.Sum()) / 2 + 100 + Excedente / 4;

    /// <summary>Fecha o dia: guarda o total que entrou e zera os números de hoje.</summary>
    private (int Entrou, int Saiu) FecharFluxoDoDia()
    {
        var total = (EntrouHoje, SaiuHoje);
        _entrouAntes[2] = _entrouAntes[1]; _entrouAntes[1] = _entrouAntes[0]; _entrouAntes[0] = EntrouHoje;
        Array.Clear(_entrou); Array.Clear(_saiu);
        return total;
    }

    private int[] GravarFluxo() => _entrou.Concat(_saiu).Concat(_entrouAntes).ToArray();

    private void RestaurarFluxo(int[]? f)
    {
        Array.Clear(_entrou); Array.Clear(_saiu); Array.Clear(_entrouAntes);
        if (f is not { Length: 19 }) return;
        Array.Copy(f, 0, _entrou, 0, 8); Array.Copy(f, 8, _saiu, 0, 8); Array.Copy(f, 16, _entrouAntes, 0, 3);
    }
}
