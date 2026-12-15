namespace Mausmorras.Nucleo.Simulacao;

/// <summary>A capitã da guarda (escolhida pelo jogador) e a conversa com as pessoas da vila.</summary>
public sealed partial class Mundo
{
    /// <summary>Id da capitã, ou null. Se ela morrer, a função fica vaga.</summary>
    public int? CapitaId { get; private set; }

    public Habitante? Capita => CapitaId is { } id ? Habitantes.FirstOrDefault(h => h.Id == id) : null;

    /// <summary>Com a capitã marchando junto, a expedição inteira luta melhor.</summary>
    private bool CapitaLidera => Capita is { Expedicao: true };

    public void DesignarCapita(int id)
    {
        var h = Adulto(id);
        if (h is null) return;
        if (h.Oficio != Oficio.Guerreira) { Anotar($"(você) {h.Nome} não é guerreira: só uma guerreira pode ser capitã.", Em(h)); return; }
        if (CapitaId == h.Id) { CapitaId = null; Anotar($"(você) {h.NomeCompleto} deixa o posto de capitã da guarda."); return; }
        CapitaId = h.Id;
        Anotar($"(você) {h.NomeCompleto} é a nova capitã da guarda: lidera as expedições e as faz lutar melhor.", Em(h));
    }

    private static readonly string[] FalasDeAnimo =
    {
        "\"Enquanto a vila estiver de pé, a gente aguenta.\"", "\"Já vi coisa pior e voltei pra contar.\"", "\"Se for pra lutar, que seja do nosso jeito.\""
    };

    /// <summary>Uma conversa por dia com cada pessoa: ela se anima, ganha um pouco de experiência e alivia a fome.</summary>
    public void Conversar(int id)
    {
        var h = Adulto(id);
        if (h is null) return;
        if (h.UltimaConversa == Dia) { Anotar($"(você) {h.Nome} já falou com você hoje.", Em(h)); return; }
        h.UltimaConversa = Dia;

        var fala = h.Fome > 60 ? "\"Está difícil encher a barriga ultimamente.\""
            : h.Vida < h.VidaMaxima / 2 ? "\"Ainda estou ferida, mas sigo em frente.\""
            : CapitaId == h.Id ? "\"A guarda está pronta. Mande, que eu vou na frente.\""
            : h.Titulo is not null ? $"\"Fui {h.Titulo} e não esqueço: a vila vale cada golpe.\""
            : FalasDeAnimo[_random.Next(FalasDeAnimo.Length)];
        h.Fome = Math.Max(0, h.Fome - 10);
        GanharExperiencia(h, Math.Max(1, h.Nivel / 2));
        Anotar($"(você) {h.NomeCompleto}: {fala}", Em(h));
    }
}
