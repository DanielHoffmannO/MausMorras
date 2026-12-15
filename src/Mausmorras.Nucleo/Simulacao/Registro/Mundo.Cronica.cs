using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Onde algo aconteceu, pra tela poder levar até lá.</summary>
public sealed record Lugar(int Andar, int X, int Y);

/// <summary>A memória da vila: as últimas notícias e, quando faz sentido, o lugar de cada uma.</summary>
public sealed partial class Mundo
{
    private const int MaximoDaCronica = 40;

    // chaveado pela própria linha da crônica
    private readonly Dictionary<string, Lugar> _ondeFoi = new();
    private Lugar? _ultimaObra;

    public Queue<string> Cronica { get; } = new();

    public Lugar? OndeFoi(string linha) => _ondeFoi.GetValueOrDefault(linha);

    private static Lugar Em(Habitante h) => new(h.Andar, h.Posicao.X, h.Posicao.Y);

    private static Lugar Em(int andar, Posicao p) => new(andar, p.X, p.Y);

    private Lugar Praca => Em(0, Andares[0].Chegada);

    private Lugar? OndeEstaODragao() =>
        Monstros[_andarDoDragao].FirstOrDefault(m => m.Especie == Especie.Dragao) is { } d ? Em(_andarDoDragao, d.Posicao) : null;

    private void Anotar(string texto, Lugar? onde = null)
    {
        var linha = $"[dia {Dia}] {texto}";
        Cronica.Enqueue(linha);
        if (onde is not null) _ondeFoi[linha] = onde;
        while (Cronica.Count > MaximoDaCronica)
        {
            var velha = Cronica.Dequeue();
            if (!Cronica.Contains(velha)) _ondeFoi.Remove(velha);
        }
    }
}
