using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Itens;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>O que quem não é controlado decide fazer.</summary>
public sealed partial class EstadoDoJogo
{
    // uma casa por casal (2 pessoas); sobrando alguem sozinho, ele tambem ganha a propria --
    // 4 pessoas = 2 casas, 5 = 3, 6 = 3, 7 = 4 ...
    private int NumeroDeCasasAlvo() =>
        (int)Math.Ceiling(_personagens.Count(p => p.Vida > 0 && !p.EhCrianca) / (double)OcupantesPorCasa);

    private void PensarPersonagensAutonomos()
    {
        if (_mapaDaVila is null)
            return;

        foreach (var p in _personagens)
        {
            if (p.Vida <= 0)
                continue;

            // criancas nao cacam/coletam nada sozinhas (alguem precisa perceber a fome delas e agir --
            // ver TentarAjudarComFome, considerado abaixo pra cada adulto), mas comem o que ja
            // estiver na propria mochila assim que um adulto colocar algo la via DarComida
            if (p.EhCrianca)
            {
                var comidaDaCrianca = p.Mochila.FirstOrDefault(it => it.Tipo == TipoDeItem.Comida);
                if (comidaDaCrianca is not null)
                {
                    ComerAlimento(p, comidaDaCrianca);
                    p.Mochila.Remove(comidaDaCrianca);
                }
                continue;
            }

            var ehControlado = ReferenceEquals(p, Personagem) && Modo == ModoDeJogo.Jogando;
            if (ehControlado || !EstaNaVila(p))
                continue;

            var (fomeSeveridade, sonoSeveridade, temperaturaSeveridade) = SeveridadesDe(p);

            var fomeUrgente = fomeSeveridade >= LimiarFomeEfetivo(p);
            var frioUrgente = temperaturaSeveridade >= LimiarFrioEfetivo(p);
            var sonoUrgente = sonoSeveridade >= LimiarSonoEfetivo(p);

            // "medo de morrer": com a vida criticamente baixa, o instinto de sobrevivencia da pessoa
            // ignora qualquer compromisso ou tarefa em andamento -- vira o unico foco ate se recuperar.
            // a fala so dispara na transicao (nao tinha medo -> tem medo), nao a cada turno
            var estaComMedo = (double)p.Vida / p.VidaMaxima <= LimiarVidaParaMedoDeMorrer;
            if (estaComMedo && !p.EstaComMedo)
            {
                FalarSobre(p, "medo");
                RegistrarTraumaPorQuaseMorte(p);
            }
            p.EstaComMedo = estaComMedo;

            // mesmo sem nenhuma necessidade critica ainda, comecar a voltar pro abrigo com
            // antecedencia (em vez de so reagir depois que o frio ja esta severo) e o que da tempo
            // de sobra pra caminhada -- sem isso, quem esta longe demais quando a noite cai nunca
            // chega a tempo, nao importa quao cedo o frio em si dispara a busca por abrigo
            var turnosParaAnoitecer = TurnosPorMetadeDoDia - (_turno % TurnosPorMetadeDoDia);
            var anoitecerIminente = EhDia && turnosParaAnoitecer <= AntecedenciaParaVoltarAntesDoAnoitecer && !EstaProtegidoDoFrio(p);
            // a severidade cresce conforme a noite se aproxima -- fraca assim que a janela abre (nao
            // interrompe uma cacada ja em andamento por causa de algo que so vai acontecer daqui a
            // muitos turnos), mas vira praticamente inevitavel perto do fim, senao uma fome genuina
            // teria prioridade e ignoraria o aviso ate ser tarde demais pra voltar andando
            var severidadeAnoitecer = anoitecerIminente
                ? 1.0 - (double)turnosParaAnoitecer / AntecedenciaParaVoltarAntesDoAnoitecer
                : 0.0;

            // cooperacao: uma crianca com fome urgente sempre conta como responsabilidade de qualquer
            // adulto por perto (ela nao consegue se alimentar sozinha), e agora um ADULTO com medo de
            // morrer de fome tambem -- ninguem deveria morrer de fome sozinho tendo companhia por perto
            // com comida sobrando. sem isso, so seria atendida quando nenhum adulto tivesse mais nada a fazer
            var alguemPrecisandoDeComida = _personagens.FirstOrDefault(c =>
                !ReferenceEquals(c, p) && c.Vida > 0 && EstaNaVila(c) && (double)c.Fome / FomeMaxima >= LimiarFomeParaBuscarComida &&
                (c.EhCrianca || (double)c.Vida / c.VidaMaxima <= LimiarVidaParaMedoDeMorrer));
            var severidadeDeQuemPrecisa = alguemPrecisandoDeComida is not null ? (double)alguemPrecisandoDeComida.Fome / FomeMaxima : 0.0;

            // crianca e fisicamente imovel (ver TentarNascerCrianca) -- se o abrigo que a protegia no
            // nascimento expira depois (fogueira apaga), ela nao tem como se salvar sozinha do frio.
            // mesmo espirito da cooperacao de comida acima, so que so dispara em frio REALMENTE severo
            var criancaComFrio = _personagens
                .Where(c => c.EhCrianca && c.Vida > 0 && EstaNaVila(c) && !EstaProtegidoDoFrio(c))
                .Select(c => (Crianca: c, Severidade: SeveridadesDe(c).Temperatura))
                .FirstOrDefault(t => t.Severidade >= SeveridadeMinimaParaInterromperPorFrio);
            var criancaEmPerigoDeFrio = criancaComFrio.Crianca;
            var severidadeDaCriancaComFrio = criancaComFrio.Severidade; // 0.0 quando ninguem encontrado (default do tuple)

            // "compromisso de acao": uma vez que a pessoa comeca a perseguir uma necessidade, ela so
            // troca de alvo se outra ficar CLARAMENTE mais severa (margem abaixo). Sem isso, quando
            // duas necessidades sobem juntas com severidade parecida (ex: fome e sono), a escolha
            // reavaliada do zero a cada turno fica alternando de alvo sem nunca completar nenhum
            // caminho -- as duas acabam batendo no maximo ao mesmo tempo e a pessoa morre por uma
            // delas mesmo com recursos (caca, abrigo) disponiveis o tempo todo
            // Urgente: essa necessidade nunca fica presa atras de um compromisso antigo (ver uso
            // logo abaixo). frio so e urgente quando REALMENTE severo (ou com medo de morrer); fome
            // e sono so via medo de morrer; anoitecer e resgate_frio sao sempre urgentes assim que
            // entram na lista (resgate_frio ja exige frio severo pra existir, ver criancaComFrio acima)
            var candidatos = new List<(string Rotulo, double Severidade, bool Urgente, Action Acao)>();
            if (fomeUrgente) candidatos.Add(("fome", fomeSeveridade, estaComMedo, () => TentarResolverFome(p)));
            if (frioUrgente) candidatos.Add(("frio", temperaturaSeveridade, estaComMedo || temperaturaSeveridade >= SeveridadeMinimaParaInterromperPorFrio, () => TentarBuscarAbrigo(p)));
            // sono so entra na lista se ja existir casa pra ir -- caso contrario TentarDormir nao
            // acha nenhuma Cama e nao faz nada
            if (sonoUrgente && _existeCasaNaVila) candidatos.Add(("sono", sonoSeveridade, estaComMedo, () => TentarDormir(p)));
            if (anoitecerIminente) candidatos.Add(("anoitecer", severidadeAnoitecer, true, () => TentarBuscarAbrigo(p)));
            if (alguemPrecisandoDeComida is not null) candidatos.Add(("cooperacao", severidadeDeQuemPrecisa, false, () => TentarAjudarComFome(p, alguemPrecisandoDeComida!)));
            if (criancaEmPerigoDeFrio is not null) candidatos.Add(("resgate_frio", severidadeDaCriancaComFrio, true, () => TentarResgatarCriancaDoFrio(p, criancaEmPerigoDeFrio!)));

            Action? acaoVencedora = null;

            if (candidatos.Count > 0)
            {
                var maisSevero = candidatos.OrderByDescending(c => c.Severidade).First();
                var candidatoAtual = candidatos.FirstOrDefault(c => c.Rotulo == p.ObjetivoAtual);

                var escolhido = !maisSevero.Urgente && candidatoAtual.Acao is not null
                    && maisSevero.Severidade - candidatoAtual.Severidade < MargemParaTrocarDeObjetivo
                    ? candidatoAtual
                    : maisSevero;

                p.ObjetivoAtual = escolhido.Rotulo;
                acaoVencedora = escolhido.Acao;
            }
            else
            {
                p.ObjetivoAtual = null;
            }

            if (acaoVencedora is not null)
                acaoVencedora.Invoke();
            else if (!_existeCasaNaVila)
            {
                // uma vez que o primeiro abrigo qualquer (fogueira) ja tenha existido, a prioridade
                // vira definitivamente a casa permanente -- se isso reagisse ao estado ATUAL de
                // _fogueirasAtivas (que zera quando ela expira), toda vez que a fogueira apagasse
                // quem estivesse economizando pra casa desviaria a madeira acumulada pra reconstruir
                // a fogueira de novo, e a casa nunca teria a chance de juntar os 25 necessarios
                if (_primeiroAbrigoConstruido)
                    TentarObterMadeira(p, CustoDaCasa, TentarConstruirAutonomamente);
                else
                    TentarObterMadeira(p, CustoDaFogueira, TentarConstruirFogueiraAutonomamente);
            }
            else
            {
                // divisao de trabalho: com a casa pronta, nao faz mais sentido todo mundo ficar atras
                // de madeira ao mesmo tempo (agora e um estoque so, nao precisam duplicar esforco) --
                // so quem estiver com a fome mais alta do grupo (mesmo que ainda nao seja urgente) cai
                // pra cacar com antecedencia, guardando comida pra quando precisar de verdade; os
                // outros cuidam de manter fogueiras por perto. generalizado pra qualquer numero de
                // adultos (nao so 2): compara contra o grupo inteiro, nao so contra "o outro"
                // empate de fome e o estado DEFAULT logo apos a casa ficar pronta (todos sobem fome
                // no mesmo ritmo ate alguem comer algo diferente) -- por isso o desempate por indice e
                // essencial: sem ele, empate faz todo mundo decidir "eu caco" no mesmo turno, ninguem
                // sobra pra cuidar de fogueira, e a divisao de trabalho nunca chega a valer
                //
                // o numero de cacadores escala com o grupo (mesma proporcao de OcupantesPorCasa): com
                // so 1 cacador fixo, 4 pessoas dividem a comida de 1 so caçador e a fome pessoal de
                // quase todo mundo fica cronicamente alta, sem ninguem sobrando pra tarefas de menor
                // prioridade (como construir a segunda casa) -- madeira nunca sobra pra isso
                var adultosNaVila = _personagens.Where(o => o.Vida > 0 && !o.EhCrianca && EstaNaVila(o)).ToList();
                var numeroDeCacadoresAlvo = (int)Math.Ceiling(adultosNaVila.Count / (double)OcupantesPorCasa);
                // com empate de fome (o estado DEFAULT logo apos a casa ficar pronta), Aventureira
                // tem preferencia pro papel de cacador -- mas o desempate por indice continua por
                // ultimo, senao dois Aventureira empatados voltariam a gerar ambiguidade
                var maisFamintosDoGrupo = adultosNaVila
                    .OrderByDescending(o => o.Fome)
                    .ThenByDescending(o => o.Traco == TracoDePersonalidade.Aventureira)
                    .ThenByDescending(o => _personagens.IndexOf(o))
                    .Take(numeroDeCacadoresAlvo)
                    .ToHashSet();
                var deveriaCacarPreventivamente = maisFamintosDoGrupo.Contains(p);

                // com madeira baixa (e a conversao de ouro, tentada antes de PensarPersonagensAutonomos
                // rodar, nao tendo dado conta sozinha), quem tiver MENOS aversao a expedicao se
                // voluntaria -- nunca alguem ja com medo de morrer (vida critica nao deveria arriscar
                // mais), e nunca duas pessoas em expedicao ao mesmo tempo
                var candidatoAExpedicao = Madeira < CustoDaCasa && !_personagens.Any(o => o.EstaEmExpedicao)
                    ? adultosNaVila.Except(maisFamintosDoGrupo)
                        .Where(o => !o.EstaComMedo)
                        .OrderBy(o => o.AversaoAExpedicao)
                        .ThenByDescending(o => _personagens.IndexOf(o))
                        .FirstOrDefault()
                    : null;

                if (deveriaCacarPreventivamente)
                    TentarCacarPreventivamente(p);
                else if (NumeroDeCasasAlvo() > _numeroDeCasas)
                    TentarObterMadeira(p, CustoDaCasa, TentarConstruirAutonomamente);
                else if (!EstaProtegidoDoFrio(p))
                    TentarObterMadeira(p, CustoDaFogueira, TentarConstruirFogueiraAutonomamente);
                else if (ReferenceEquals(p, candidatoAExpedicao))
                    IniciarExpedicaoAutonoma(p);
                else if (_random.NextDouble() < ChanceDeDesejoOcioso)
                    ExpressarDesejo(p);
            }
        }

        // reservas de alvo (AlvoDeCaca/AlvoDeColeta) so continuam validas se reconfirmadas NESTE turno --
        // sem isso, alguem que abandona uma perseguicao no meio (deixou de ser o mais faminto do grupo,
        // por exemplo) trava o alvo reservado pra sempre, tirando-o do alcance de qualquer outro cacador
        // mesmo sem ninguem mais indo atras dele
        foreach (var p in _personagens)
        {
            if (p.AlvoDeCaca is not null && p.TurnoDoAlvoDeCaca != _turno)
                p.AlvoDeCaca = null;
            if (p.AlvoDeColeta is not null && p.TurnoDoAlvoDeColeta != _turno)
                p.AlvoDeColeta = null;
        }
    }

    // pesos por traco -- Aventureira prefere explorar, Caseira prefere descansar, Equilibrada e uniforme.
    // puramente cosmetico (mesmo espirito de DesejoAtual), so da mais cara pra personalidade sem
    // interferir em nenhuma necessidade real
    private static readonly Dictionary<TracoDePersonalidade, (string Desejo, int Peso)[]> PesosDeDesejo = new()
    {
        [TracoDePersonalidade.Aventureira] = new[] { ("explorar", 3), ("conversar", 1), ("descansar", 1) },
        [TracoDePersonalidade.Caseira] = new[] { ("descansar", 3), ("conversar", 1), ("explorar", 1) },
        [TracoDePersonalidade.Equilibrada] = new[] { ("explorar", 1), ("conversar", 1), ("descansar", 1) },
    };

    // vontade puramente cosmetica, so preenche o tempo ocioso quando nao ha nada urgente nem
    // produtivo pra fazer -- nao muda posicao nem necessidades, so da uma fala e um rotulo
    private void ExpressarDesejo(Personagem p)
    {
        var pesos = PesosDeDesejo[p.Traco];
        var sorteio = _random.Next(pesos.Sum(x => x.Peso));
        var acumulado = 0;
        var desejo = pesos[^1].Desejo;
        foreach (var (nome, peso) in pesos)
        {
            acumulado += peso;
            if (sorteio < acumulado) { desejo = nome; break; }
        }

        p.DesejoAtual = desejo;
        FalarSobre(p, $"desejo_{desejo}");
    }

    // todo movimento autonomo passa por aqui (em vez de atribuir p.Posicao direto) pra deixar
    // rastro na grama igual o personagem controlado pelo jogador ja deixa em TentarMoverPersonagem --
    // sem isso, so o jogador "pisava" a grama, e os outros personagens andavam sem deixar marca nenhuma
    private void MoverPersonagemAutonomo(Personagem p, Posicao destino)
    {
        p.Posicao = destino;
        if (_mapaDaVila![destino.X, destino.Y] == TipoDeCelula.Grama)
            _mapaDaVila[destino.X, destino.Y] = TipoDeCelula.Chao;
    }
}
