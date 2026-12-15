namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Decretos: uma regra da vila por vez, com um ganho e um preço.</summary>
public sealed partial class Mundo
{
    public static readonly string[] Decretos = { "Nenhum", "Racionamento", "Jornada dupla" };
    public static readonly string[] DescricaoDosDecretos =
    {
        "Tudo normal.",
        "Come-se 30% menos, mas as guerreiras lutam mais fracas.",
        "Quem colhe e corta traz 50% mais, mas a fome vem 40% mais rápido."
    };

    public int Decreto { get; private set; }

    public void Decretar(int decreto)
    {
        if (decreto < 0 || decreto >= Decretos.Length || decreto == Decreto) return;
        Decreto = decreto;
        Anotar(decreto == 0 ? "(você) O decreto é revogado." : $"(você) Decreto: {Decretos[decreto].ToLower()}.");
    }

    private double FatorDeFome => Decreto switch { 1 => 0.7, 2 => 1.4, _ => 1 };
    private int CargaRendida(int carga) => Decreto == 2 ? carga * 3 / 2 : carga;
}
