using System.Text.Json;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>O HUD: os nomes das masmorras (Caverna/Gruta gelada/Vulcão) e os dados do objetivo saem no quadro.</summary>
    [Prova(340, "hud")]
    private static void ProvarHud(Mundo mundo)
    {
        using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(Quadro.De(mundo, 0, null, 1, true), JsonSerializerOptions.Web));
        var extras = json.RootElement.GetProperty("extras");
        var masmorras = extras.GetProperty("masmorras");
        if (masmorras.GetArrayLength() < 3) throw new Exception("hud: faltam masmorras no quadro");
        foreach (var m in masmorras.EnumerateArray())
        {
            var (letra, nome) = (m.GetProperty("letra").GetString()!, m.GetProperty("nome").GetString()!);
            if (!nome.EndsWith(" " + letra)) throw new Exception("hud: nome sem a letra: " + nome);
            if (letra == "D" && !nome.StartsWith("Gruta")) throw new Exception("hud: D devia ser a gruta gelada: " + nome);
            if (letra == "E" && !nome.StartsWith("Vulcão")) throw new Exception("hud: E devia ser o vulcão: " + nome);
            if (letra is "A" or "B" or "C" && !nome.StartsWith("Caverna")) throw new Exception("hud: devia ser caverna: " + nome);
        }
        if (!extras.GetProperty("hud").TryGetProperty("biblioteca", out _)) throw new Exception("hud: sem biblioteca no quadro");
    }
}
