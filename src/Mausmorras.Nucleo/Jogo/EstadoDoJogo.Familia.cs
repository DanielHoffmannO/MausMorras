using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Nomes, nascimentos, crianças e crescimento.</summary>
public sealed partial class EstadoDoJogo
{
    // pool grande o bastante pra colonia inteira raramente repetir nome numa sessao normal --
    // ver EscolherNome. sem genero associado de proposito, ja que Personagem nao modela genero
    private static readonly string[] NomesDisponiveis =
    {
        "Ana", "Bruno", "Carla", "Diego", "Elisa", "Fábio", "Gabriela", "Heitor",
        "Inês", "João", "Karina", "Lucas", "Marina", "Nelson", "Olívia", "Pedro",
        "Quitéria", "Rafael", "Sofia", "Tiago", "Úrsula", "Vitor", "Wilma", "Xavier",
        "Yasmin", "Zeca", "Amanda", "Breno", "Camila", "Danilo", "Eduarda", "Felipe",
        "Giovana", "Hugo", "Isabela", "Júlio", "Kátia", "Leonardo", "Mariana", "Otávio"
    };

    // evita nome repetido enquanto o pool aguentar -- numa sessao bem longa, com varios filhos
    // nascendo, o pool pode se esgotar; melhor aceitar uma repeticao do que travar procurando
    private string EscolherNome()
    {
        var nomesEmUso = _personagens.Select(p => p.Nome).ToHashSet();
        for (var tentativa = 0; tentativa < 20; tentativa++)
        {
            var nome = NomesDisponiveis[_random.Next(NomesDisponiveis.Length)];
            if (!nomesEmUso.Contains(nome))
                return nome;
        }

        return NomesDisponiveis[_random.Next(NomesDisponiveis.Length)];
    }

    private void TentarNascerCrianca()
    {
        if (_mapaDaVila is null || !_existeCasaNaVila)
            return;

        // um filho de cada vez -- evita sobrecarregar os pais com cuidado infantil simultaneo
        if (_personagens.Any(c => c.Vida > 0 && c.EhCrianca))
            return;

        var adultos = _personagens.Where(p => p.Vida > 0 && !p.EhCrianca && EstaNaVila(p)).ToList();

        for (var i = 0; i < adultos.Count; i++)
        {
            for (var j = i + 1; j < adultos.Count; j++)
            {
                var a = adultos[i];
                var b = adultos[j];

                if (!EstaAdjacente(a.Posicao, b.Posicao) || !EstaSeguro(a) || !EstaSeguro(b))
                    continue;

                // a crianca nasce protegida do frio -- sem isso ela dependeria de alguem "carrega-la"
                // pra dentro de casa, o que essa versao nao modela; exigir que pelo menos um dos pais
                // ja esteja num lugar protegido garante que o nascimento so acontece num lugar seguro
                var posicaoProtegida = EstaProtegidoDoFrio(a) ? a.Posicao : EstaProtegidoDoFrio(b) ? b.Posicao : (Posicao?)null;
                if (posicaoProtegida is not { } posicaoNascimento)
                    continue;

                if (_random.NextDouble() >= ChanceDeNascimentoPorTurno)
                    return;

                var crianca = new Personagem(posicaoNascimento, _random.Next(VidaMaximaMinimaCrianca, VidaMaximaMaximaCrianca + 1)) { EhCrianca = true, Traco = TracoAleatorio(), Nome = EscolherNome() };
                _personagens.Add(crianca);
                AdicionarMensagem($"Uma criança nasce na vila! Ela se chama {crianca.Nome}.");
                FalarSobre(a, "nascimento");
                return;
            }
        }
    }

    private void AtualizarCrescimento()
    {
        foreach (var p in _personagens)
        {
            if (p.Vida <= 0 || !p.EhCrianca)
                continue;

            p.Idade++;
            if (p.Idade >= TurnosParaCrescer)
            {
                p.EhCrianca = false;
                AdicionarMensagem($"{NomeDoAtor(p)} cresceu e virou adulta.");
            }
        }
    }

    // crianca nao consegue se mover sozinha (ver TentarNascerCrianca) -- um adulto disponivel vai
    // ate ela e "carrega" pro abrigo mais proximo assim que chega adjacente, num unico passo
    private void TentarResgatarCriancaDoFrio(Personagem ajudante, Personagem crianca)
    {
        if (EstaAdjacente(ajudante.Posicao, crianca.Posicao))
        {
            Caminho.ProximoPasso(_mapaDaVila!, crianca.Posicao, EhAbrigo, out var abrigoEncontrado);

            if (abrigoEncontrado is { } abrigo)
            {
                crianca.Posicao = abrigo;
                AdicionarMensagem($"{NomeDoAtor(ajudante)} leva a criança pra perto do abrigo.");
            }

            return;
        }

        var passoAteCrianca = Caminho.ProximoPasso(_mapaDaVila!, ajudante.Posicao, pos => EstaAdjacente(pos, crianca.Posicao));
        if (passoAteCrianca is { } destino)
            MoverPersonagemAutonomo(ajudante, destino);
    }
}
