using System.Text.Json;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Salvar sem travar o mundo: dentro da trava só se tira um instantâneo (copia os mapas e o resto já em JSON pequeno);
/// montar o JSON final, comprimir e gravar acontece fora da trava, em outra tarefa. O resultado é byte a byte o mesmo de <see cref="Salvar"/>.
/// </summary>
public sealed partial class Mundo
{
    /// <summary>Uma cópia do estado num instante só. Não aponta para nada do mundo vivo: pode ser serializada enquanto a simulação continua.</summary>
    public sealed class Instantaneo
    {
        private readonly byte[] _resto;
        private readonly List<AndarSalvo> _andares;
        private readonly int[] _pisadas;

        private Instantaneo(byte[] resto, List<AndarSalvo> andares, int[] pisadas) => (_resto, _andares, _pisadas) = (resto, andares, pisadas);

        /// <summary>Só pra medir: ms (andares, passos, extras dos módulos, JSON do resto) do último instantâneo.</summary>
        internal static readonly double[] UltimasFases = new double[4];

        internal static Instantaneo Tirar(Mundo mundo)
        {
            var t = System.Diagnostics.Stopwatch.GetTimestamp();
            double Lap() { var agora = System.Diagnostics.Stopwatch.GetTimestamp(); var ms = (agora - t) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; t = agora; return ms; }
            var andares = mundo.Andares.Select(Gravar).ToList();
            UltimasFases[0] = Lap();
            var pisadas = (int[])mundo._pisadas.Clone();
            UltimasFases[1] = Lap();
            mundo.GravarExtras();
            UltimasFases[2] = Lap();
            var resto = JsonSerializer.SerializeToUtf8Bytes(mundo.Montar(new List<AndarSalvo>(), Array.Empty<int>()));
            UltimasFases[3] = Lap() - UltimasFases[2]; // o JSON inclui de novo os extras
            return new Instantaneo(resto, andares, pisadas);
        }

        /// <summary>O mesmo conteúdo que <see cref="Salvar"/> teria dado no instante do instantâneo.</summary>
        public byte[] Serializar()
        {
            var s = JsonSerializer.Deserialize<Salvo>(_resto)! with { Andares = _andares, Pisadas = _pisadas };
            return JsonSerializer.SerializeToUtf8Bytes(s);
        }
    }

    /// <summary>Chamar com o mundo parado (dentro da trava). Os mapas e os passos viram cópias; o resto sai em JSON, que é uma cópia funda de graça.</summary>
    public Instantaneo TirarInstantaneo() => Instantaneo.Tirar(this);
}
