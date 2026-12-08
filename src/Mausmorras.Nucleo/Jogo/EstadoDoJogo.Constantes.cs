namespace Mausmorras.Nucleo.Jogo;

/// <summary>Os números que regulam o jogo.</summary>
public sealed partial class EstadoDoJogo
{
    private const int RaioDeVisao = 13;
    private const int MaximoDeMensagens = 200;
    private const int OuroPorPilha = 10;

    // combate na masmorra
    private const int DanoBaseDoJogador = 5; // desarmado -- Personagem.AtaqueTotal soma o bonus da arma equipada
    private const int VidaBaseDoMonstro = 10;
    private const int IncrementoDeVidaPorAndar = 4;
    private const int DanoBaseDoMonstro = 3;
    private const int IncrementoDeDanoPorAndar = 1;
    private const int OuroPorMonstro = 15; // acima de OuroPorPilha -- risco maior que so coletar
    private const int NumeroBaseDeMonstros = 2;
    private const int AndaresPorIncrementoDeMonstro = 2; // +1 monstro a cada 2 andares
    private const int RaioDeDeteccaoDoMonstro = 6; // distancia manhattan pra comecar a perseguir

    // variedade de monstro -- mesmo "orcamento" de perigo, distribuido diferente: Resistente aguenta
    // mais pancada mas bate mais fraco, Feroz e o oposto (perigoso mas morre rapido se acertado)
    private const double MultiplicadorVidaResistente = 1.8;
    private const double MultiplicadorDanoResistente = 0.7;
    private const double MultiplicadorVidaFeroz = 0.6;
    private const double MultiplicadorDanoFeroz = 1.8;
    private const int IntervaloDeRegeneracao = 10; // cura 1 ponto a cada N turnos seguro -- 160 turnos (1 dia) pra sair de ~30% de vida ate o teto, bem mais lento que o dano ambiental (1/turno)
    private const int IntervaloDeCuraDeAversao = 40; // mais lento que a regeneracao de vida -- e um arco de recuperacao longo, nao uma cura rapida
    private const double CuraDeAversaoPorIntervalo = 0.1; // 1 ponto inteiro de aversao leva 400 turnos seguros (~2.5 dias) pra sumir por completo

    // expedicoes autonomas a masmorra + conversao de ouro
    private const int CustoDeOuroPorConversao = OuroPorPilha;
    private const int MadeiraPorConversaoDeOuro = MadeiraPorArvore;
    private const int DuracaoMinimaDeExpedicao = 40; // meio TurnosPorMetadeDoDia
    private const int DuracaoMaximaDeExpedicao = 120; // 1,5x TurnosPorMetadeDoDia
    private const int MadeiraMinimaDeExpedicao = 15;
    private const int MadeiraMaximaDeExpedicao = CustoDaCasa; // quase funda uma casa sozinha
    private const double ChanceDeExpedicaoPerigosa = 0.2; // rolagem unica na volta, nao por turno
    private const int DanoDeExpedicaoPerigosa = 8; // ~36% da VidaMaximaMinimaFundador
    private const int LarguraDaVila = 80;
    private const int AlturaDaVila = 50;
    private const int TurnosPorMetadeDoDia = 80;
    private const int RaioDeVisaoNoiteNaVila = 8;
    private const int MadeiraPorArvore = 7;
    private const int TamanhoDaCasa = 5;
    private const int OcupantesPorCasa = 2; // uma casa e pensada pra um casal -- se sobrar alguem sozinho, tambem pode ter a sua
    private const int CustoDaMobilia = 5 * OcupantesPorCasa; // 2 camas (por casa, nao por populacao total) + o bau embutido no mesmo custo
    private const int CustoDaCasa = TamanhoDaCasa * TamanhoDaCasa + CustoDaMobilia; // 25 + 10 = 35, por casa
    private const int DistanciaDaCasaAoPersonagem = 2; // 1 bloco de folga + a parede da casa
    private const double ChanceDeRebrotaPorCelula = 0.01;
    public const int FomeMaxima = 300; // ~1,9 dias de jogo (1 dia = TurnosPorMetadeDoDia * 2 turnos)
    private const int FomePorTurno = 1;
    private const int DanoPorFomeMaxima = 1;
    public const int TemperaturaIdeal = 30;
    public const int TemperaturaCritica = 15; // abaixo disso, comeca a tomar dano
    private const int TemperaturaAmbienteDia = 36; // de dia, quase nao ha frio de verdade
    private const int TemperaturaAmbienteNoite = 12; // de noite, esfria de verdade
    private const int TemperaturaAmbienteCasa = 40;
    private const int TemperaturaAmbienteFogueira = 40;
    private const int TaxaDeTrocaDeCalor = 2; // quanto a temperatura anda por turno em direcao ao ambiente
    private const int DanoPorTemperaturaCritica = 1;
    private const double LimiarTemperaturaParaBuscarAbrigo = 0.35;
    private const int RaioDaFogueira = 6; // raio de efeito, nao precisa estar EM cima
    private const int CustoDaFogueira = 3; // uma arvore so -- a temperatura cai rapido demais (TemperaturaIdeal - TemperaturaCritica, a TaxaDeTrocaDeCalor por turno) pra exigir duas
    private const int RaioDeVisaoDaFogueira = 5; // menor que RaioDeVisaoNoiteNaVila -- ilumina, nao enxerga tudo
    private const int AntecedenciaParaVoltarAntesDoAnoitecer = 25; // turnos de folga antes do fim do dia -- era 10, curto demais pra cacadas que vao ate a beira do mapa (bichos so nascem perto da borda)

    // um grau abaixo do ideal -- dispara assim que a severidade de frio deixa de ser zero (a mesma
    // metrica usada em toda parte do jogo), maximizando o tempo de reacao antes que fique realmente perigoso
    private const int TemperaturaParaFogueiraDuranteACaca = TemperaturaIdeal - 1;
    private const int DuracaoDaFogueira = TurnosPorMetadeDoDia * 2 + 30; // um pouco mais que um ciclo dia/noite completo
    public const int SonoMaximo = 300;
    private const int SonoPorTurno = 1;
    private const int DanoPorSonoMaximo = 1;
    private const double LimiarSonoParaDormir = 0.2; // era 0.35 -- mais baixo que fome/frio de proposito, ja que dormir so alivia em casa, sem equivalente portatil tipo a fogueira, entao precisa de mais folga pra caminhada de volta
    private const int AlivioDoSonoDiurno = 5; // dormir de dia ainda ajuda, mas bem menos que de noite
    private const int AlivioDoSonoNoturno = 15; // dormir de noite e o que realmente recupera o sono
    private const int SonoMinimoAoDescansar = 30; // dormir a noite toda nao zera o sono de vez -- sobra um residuo, como cansaço real
    private const int EstoqueDeComidaParaCompartilhar = 2; // a partir de quantos itens de comida o cacador comeca a repassar pro outro
    private const int NumeroDeFundadores = 8; // era 2 -- vila comeca maior
    private const int VidaMaximaMinimaFundador = 22; // era 18 -- mais margem de sobrevivencia
    private const int VidaMaximaMaximaFundador = 28; // era 22
    private const int VidaMaximaMinimaCrianca = 10; // criancas comecam mais frageis que os fundadores
    private const int VidaMaximaMaximaCrianca = 14; // variacao (em vez de um valor fixo) evita que duas criancas cresçam com VidaMaxima identica -- o mesmo risco de "empate mortal" que o do..while dos fundadores ja existe pra evitar
    private const int TurnosParaCrescer = 400; // ~3.3 dias de jogo ate um filho virar adulto
    private const double ChanceDeNascimentoPorTurno = 0.05; // chance por turno quando as condicoes pra nascimento estao dadas
    private const double LimiarFomeParaBuscarComida = 0.35; // era 0.5 -- age mais cedo, sobra mais tempo de volta
    private const int RaioDeAlcanceDoBicho = 7; // distancia maxima da borda do mapa

    // precisa cobrir o consumo diario do grupo inteiro (NumeroDeFundadores * FomePorTurno * turnos/dia),
    // convertido em bichos via ValorDaCarne, senao a producao de comida fica estruturalmente abaixo da
    // demanda nao importa quantos cacadores existam -- +1 de margem pra ineficiencia de viagem ate o bicho
    private const int TentativasDeNascimentoDeBichoPorDia = (NumeroDeFundadores * FomePorTurno * TurnosPorMetadeDoDia * 2 + ValorDaCarne - 1) / ValorDaCarne + 1;

    // headroom acima do necessario por dia, senao um dia de caca fraca faz o teto descartar os
    // nascimentos do dia seguinte (TentarNascerBicho para de tentar quando _bichos.Count >= este valor)
    private const int PopulacaoAlvoDeBichos = TentativasDeNascimentoDeBichoPorDia + 6;
    private const double MargemParaTrocarDeObjetivo = 0.15; // ver comentario em PensarPersonagensAutonomos -- evita trocar de objetivo por uma diferenca de severidade insignificante
    private const double SeveridadeMinimaParaInterromperPorFrio = 0.5; // frio so ignora o compromisso quando ja esta REALMENTE severo, nao so acima do limiar pessoal (que o trauma pode deixar bem baixo) -- senao alguem com muita aversao fica preso perto do fogo, nunca se afasta tempo suficiente pra caçar, e acaba morrendo de fome do lado da fogueira
    private const double LimiarVidaParaMedoDeMorrer = 0.3; // abaixo desse percentual de vida, o instinto de sobrevivencia ignora qualquer compromisso ou tarefa em andamento
    private const int DistanciaMaximaDeCacaDaCasa = LarguraDaVila / 2; // acima disso, abandona a cacada/coleta e volta -- bichos so nascem perto da borda do mapa, e uma cacada longe demais pode nao terminar antes da noite cair. Valor alto de proposito (escala com o tamanho da vila): so existe pra evitar o caso extremo (perseguir um bicho ate a ponta oposta do mapa), nao pra limitar cacadas normais

    // virtudes/tracos: cada pessoa nasce com um jeito de ser que ajusta o quanto ela arrisca
    private const double AjusteDeLimiarCaseira = -0.15; // reage ao frio mais cedo, mais cautelosa
    private const double AjusteDeLimiarAventureira = 0.15; // aguenta mais frio antes de se preocupar
    private const int AjusteDeDistanciaCaseira = -10;
    private const int AjusteDeDistanciaAventureira = 15;

    // memoria: presenciar a morte de alguem da casa deixa os sobreviventes mais precavidos com a
    // mesma causa -- "meu companheiro morreu de frio, agora tenho mais medo de frio"
    private const double AjusteDeLimiarPorAversao = 0.1; // por ponto de aversao acumulada
    private const int AjusteDeDistanciaPorAversaoAoFrio = 5;
    private const double ChanceDeDesejoOcioso = 0.08; // chance por turno de expressar uma vontade cosmetica quando nao ha nada urgente nem produtivo pra fazer
    private const int ValorDaCarne = 100; // reduz esse tanto de Fome ao comer
    private const int MadeiraPorArvoreFrutifera = 2; // menos que MadeiraPorArvore -- o foco aqui e a fruta
    private const int ValorDaFruta = 40; // bem menos que ValorDaCarne -- alivio menor, mas nao precisa cacar
    private const int TurnosDeRegrowthDaFruta = TurnosPorMetadeDoDia; // meio dia de folga antes de poder colher de novo no mesmo pe
    private const double ChanceDeArvoreFrutiferaAoRebrotar = 0.2;

    // plantio: ao contrario da fruta (rebrota sozinha na mesma arvore), a plantacao e colheita
    // unica -- depois de colhida volta a ser Grama e precisa ser replantada. sem custo de recurso
    // de proposito (o "custo" e so o tempo de espera), pra ser um complemento de baixo risco a caca
    private const int TurnosParaAmadurecerPlantacao = TurnosPorMetadeDoDia;
    private const int ValorDoVegetal = 60; // entre ValorDaFruta (sem esforco de plantio) e ValorDaCarne (exige cacar)
}
