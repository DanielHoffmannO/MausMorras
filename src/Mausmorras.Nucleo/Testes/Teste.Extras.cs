using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Faz um save novo parecer de antes de um módulo existir: tira o módulo do Extras (os provadores de "save antigo" usam isto).</summary>
    private static void SemModulo(JsonObject save, string modulo) => save["Extras"]?.AsObject().Remove(modulo);

    /// <summary>
    /// Save por módulo (Extras): todo módulo tem Gravar e Carregar; o save novo leva eventos, corrupção e magos em Extras;
    /// o save antigo (campos soltos, sem Extras) carrega com os mesmos números e vira save novo que volta igual.
    /// </summary>
    [Prova(220, "extras")]
    private static void ProvarExtras()
    {
        var modulos = Mundo.ModulosSalvos.ToList();
        var incompletos = modulos.Where(m => !m.Completo).Select(m => m.Nome).ToList();
        if (incompletos.Count > 0) throw new Exception("extras: módulo sem Gravar ou sem Carregar: " + string.Join(", ", incompletos));
        foreach (var nome in new[] { "eventos", "corrupcao", "magos" })
            if (modulos.All(m => m.Nome != nome)) throw new Exception("extras: módulo " + nome + " não foi descoberto");

        var mundo = new Mundo(9, 400, 280);
        for (var i = 0; i < 400; i++) mundo.Avancar();
        var novo = JsonNode.Parse(mundo.Salvar())!.AsObject();
        var extras = novo["Extras"]?.AsObject() ?? throw new Exception("extras: o save novo não tem Extras");
        foreach (var m in modulos)
            if (!extras.ContainsKey(m.Nome)) throw new Exception("extras: o save não levou o módulo " + m.Nome);
        if (novo["MagosDerrubados"] is not null || novo["EventoTipo"] is not null) throw new Exception("extras: campo antigo ainda é gravado");

        // vira save antigo: tira Extras e põe os campos soltos de antes
        novo.Remove("Extras");
        novo["EventoTipo"] = 2; novo["EventoInicio"] = 100; novo["EventoAte"] = 5000; novo["EventoOnda"] = 1; novo["EventoAbates"] = 3;
        novo["EventoUltimoFim"] = 50; novo["EventoUltimoTipo"] = 1; novo["EventosFeitos"] = 6;
        novo["MagosDerrubados"] = 7; novo["ZumbisLevantados"] = 9; novo["CorrupcaoEspalhada"] = 11;
        var antigo = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(novo.ToJsonString()), 3);
        if (antigo.EventoTipo != 2 || antigo.EventoInicio != 100 || antigo.EventoAte != 5000 || antigo.EventoOnda != 1 || antigo.EventoAbates != 3 || antigo.EventosFeitos != 6)
            throw new Exception("extras: save antigo perdeu o evento");
        if (antigo.MagosDerrubados != 7 || antigo.ZumbisLevantados != 9) throw new Exception("extras: save antigo perdeu magos e zumbis");
        if (antigo.CorrupcaoEspalhada != 11) throw new Exception("extras: save antigo perdeu a corrupção");

        // e o save novo feito a partir dele guarda tudo em Extras e volta igual
        var salvo = antigo.Salvar();
        var depois = JsonNode.Parse(salvo)!.AsObject();
        if (depois["Extras"]?["eventos"]?["Feitos"]?.GetValue<int>() != 6 || depois["Extras"]?["magos"]?["Zumbis"]?.GetValue<int>() != 9
            || depois["Extras"]?["corrupcao"]?["Espalhada"]?.GetValue<int>() != 11) throw new Exception("extras: o save novo não guardou os valores migrados");
        var volta = Mundo.Carregar(salvo, 4);
        if (!volta.Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("extras: o save migrado não volta igual");
        for (var i = 0; i < 300; i++) volta.Avancar();
        Console.WriteLine($"extras ok · {modulos.Count} módulos ({string.Join(", ", modulos.Select(m => m.Nome))}) · save antigo migrou e voltou igual");
    }
}
