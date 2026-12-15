using System.Text.Json;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>O quadro de rede: campos de módulos descobertos (Quadro.Assunto.cs) vão em "extras" e os monstros vão pelo número da espécie.</summary>
    [Prova(6, "quadro")]
    private static void ProvarQuadro()
    {
        var mundo = new Mundo(13, 400, 280);
        for (var i = 0; i < 200; i++) mundo.Avancar();
        var nomes = Quadro.NomesDosCampos.ToList();
        if (!nomes.Contains("evento")) throw new Exception("quadro: o campo 'evento' não foi descoberto");
        using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(Quadro.De(mundo, 0, null, 1, true), JsonSerializerOptions.Web));
        if (!json.RootElement.TryGetProperty("extras", out var extras)) throw new Exception("quadro: sem 'extras'");
        foreach (var nome in nomes)
            if (!extras.TryGetProperty(nome, out _)) throw new Exception("quadro: campo " + nome + " não saiu em extras");
        foreach (var m in json.RootElement.GetProperty("monstros").EnumerateArray())
        {
            var id = m[2].GetInt32();
            if (id != Quadro.VarianteAlfa && !Enum.IsDefined(typeof(Especie), id)) throw new Exception("quadro: monstro com id desconhecido " + id);
        }
        Console.WriteLine($"quadro ok · campos de módulos: {string.Join(", ", nomes)} · {json.RootElement.GetProperty("monstros").GetArrayLength()} monstros no quadro");
    }
}
