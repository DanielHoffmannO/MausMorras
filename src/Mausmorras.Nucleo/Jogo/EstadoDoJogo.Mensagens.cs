using Mausmorras.Nucleo.Entidades;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Registro de eventos e falas.</summary>
public sealed partial class EstadoDoJogo
{
    private string NomeDoAtor(Personagem p) =>
        ReferenceEquals(p, Personagem) ? "Você" : p.Nome;

    private void AdicionarMensagem(string texto) => Registrar(_mensagens, texto);

    private static readonly Dictionary<string, string[]> FalasPorEvento = new()
    {
        ["madeira"] = new[] { "Mais um pouco de lenha pra gente.", "Essa árvore ainda tinha o que dar." },
        ["fruta"] = new[] { "Que fruta gostosa, quer um pedaço?", "Essa árvore está sendo generosa com a gente." },
        ["caca"] = new[] { "Consegui carne! Hoje a gente come bem.", "Essa caça não vai ser fácil de esquecer." },
        ["comida"] = new[] { "Ufa, já estou bem melhor.", "Isso mata a fome por um bom tempo." },
        ["casa"] = new[] { "Agora sim, um lar de verdade.", "Isso vai nos proteger bem melhor." },
        ["fogueira"] = new[] { "Essa fogueira vai esquentar a gente direitinho.", "Um pouco de calor já ajuda bastante." },
        ["comida_dada"] = new[] { "Toma, guarda isso pra você.", "Toma, você também deve estar com fome." },
        ["nascimento"] = new[] { "Vamos cuidar bem dessa criança.", "Nossa família está crescendo." },
        ["desejo_explorar"] = new[] { "Tenho vontade de ir explorar um pouco.", "Queria ver o que tem masmorra adentro." },
        ["desejo_conversar"] = new[] { "Vem cá, deixa eu te contar uma coisa.", "Só queria bater um papo." },
        ["desejo_descansar"] = new[] { "Acho que vou só sentar um pouco.", "Não custa nada relaxar um instante." },
        ["medo"] = new[] { "Eu não quero morrer, preciso me cuidar.", "Isso está ficando perigoso demais pra mim." },
        ["expedicao"] = new[] { "Vou até a masmorra buscar o que precisamos.", "Alguém tem que ir atrás de recursos lá embaixo." },
        ["plantio"] = new[] { "Essa horta está dando bons vegetais.", "Plantar valeu a pena dessa vez." },
    };

    private void FalarSobre(Personagem p, string evento)
    {
        var opcoes = FalasPorEvento[evento];
        var fala = opcoes[_random.Next(opcoes.Length)];
        AdicionarConversa($"{NomeDoAtor(p)}: {fala}");
    }

    private void AdicionarConversa(string texto) => Registrar(_conversas, texto);

    private static void Registrar(List<string> registro, string texto)
    {
        registro.Add(texto);
        if (registro.Count > MaximoDeMensagens)
            registro.RemoveAt(0);
    }
}
