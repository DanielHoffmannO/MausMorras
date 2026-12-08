using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Bichos da vila e monstros da masmorra.</summary>
public sealed partial class EstadoDoJogo
{
    private void MoverBichos()
    {
        if (_mapaDaVila is null)
            return;

        foreach (var bicho in _bichos)
        {
            var direcao = Direcoes[_random.Next(Direcoes.Length)];
            var alvo = bicho.Posicao + direcao;

            if (_mapaDaVila.EhCaminhavel(alvo) && DistanciaDaBorda(alvo) <= RaioDeAlcanceDoBicho)
                bicho.Posicao = alvo;
        }
    }

    private int DistanciaDaBorda(Posicao p) =>
        Math.Min(Math.Min(p.X, _mapaDaVila!.Largura - 1 - p.X), Math.Min(p.Y, _mapaDaVila.Altura - 1 - p.Y));

    // unica fonte de retaliacao do monstro (tanto perseguicao quanto o "revide" de quem sobreviveu
    // a um ataque do jogador nesse mesmo turno, ja que continua adjacente) -- ver ResolverCombate
    private void MoverMonstros()
    {
        if (LocalAtual != TipoDeLocal.Masmorra)
            return;

        foreach (var monstro in _monstros)
        {
            if (Morto)
                break;

            if (DistanciaAte(monstro.Posicao, Personagem.Posicao) > RaioDeDeteccaoDoMonstro)
                continue;

            var passo = Caminho.ProximoPasso(Mapa, monstro.Posicao, pos => pos == Personagem.Posicao);
            if (passo is not { } destino)
                continue;

            if (destino == Personagem.Posicao)
            {
                var danoRecebido = Math.Max(1, monstro.Dano - Personagem.DefesaTotal);
                Personagem.Vida = Math.Max(0, Personagem.Vida - danoRecebido);
                AdicionarMensagem(Personagem.Vida > 0
                    ? $"O monstro te alcança e causa {danoRecebido} de dano."
                    : "O monstro te alcança e acaba com você.");
            }
            else
            {
                monstro.Posicao = destino;
            }
        }
    }

    private void TentarNascerBicho()
    {
        if (_mapaDaVila is null || _bichos.Count >= PopulacaoAlvoDeBichos)
            return;

        for (var tentativa = 0; tentativa < 20; tentativa++)
        {
            var x = _random.Next(_mapaDaVila.Largura);
            var y = _random.Next(_mapaDaVila.Altura);
            var pos = new Posicao(x, y);

            if (DistanciaDaBorda(pos) > RaioDeAlcanceDoBicho || !_mapaDaVila.EhCaminhavel(pos))
                continue;
            if (_bichos.Any(b => b.Posicao == pos))
                continue;

            _bichos.Add(new Bicho(pos));
            return;
        }
    }
}
