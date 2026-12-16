namespace Mausmorras.Nucleo.Mapa;

public readonly record struct Posicao(int X, int Y)
{
    public static Posicao operator +(Posicao a, Posicao b) => new(a.X + b.X, a.Y + b.Y);

    /// <summary>Os quatro lados de uma célula (direita, esquerda, baixo, cima), nesta ordem.</summary>
    internal static readonly Posicao[] Lados = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    /// <summary>Distância em passos de grade (sem diagonal).</summary>
    public static int Distancia(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
}
