// As tabelas por número (células, monstros) são preenchidas pelos arquivos de js/dados/*.js (um por módulo), entregues juntos
// em /dados-modulos.js. Nada aqui depende de posição: cada linha leva o número do enum (TipoDeCelula, Especie) de forma explícita.
const CELULAS = {}, NOMES_DE_CELULA = {}, FUNDOS = {}, MINI = {}, MONSTROS = {}, LUZES = new Set();
// célula: símbolo e cor (como no jogo de terminal), nome, e opcionais: fundo na vila, cor no mini-mapa, luz (brilha à noite)
function celula(id, simbolo, cor, nome, extra = {}) {
  CELULAS[id] = [simbolo, cor]; NOMES_DE_CELULA[id] = nome;
  if (extra.fundo) FUNDOS[id] = extra.fundo;
  if (extra.mini) MINI[id] = extra.mini;
  if (extra.luz) LUZES.add(id);
}
// monstro: símbolo, cor e nome; o id é o número da Especie (variantes como o lobo alfa usam 100 ou mais)
function monstro(id, simbolo, cor, nome) { MONSTROS[id] = [simbolo, cor, nome]; }
const OFICIOS = [['Explorador','#7fb8d9'],['Lenhador','#c9a876'],['Coletor','#b57edc'],['Guerreira','#ff79c6'],['Pescador','#4fb3d9'],['Minerador','#d9a066'],['Bardo','#e6c84a'],['Escritor','#9fd6a0']];
// bichos de caça, na ordem do enum Caca: símbolo, cor e nome
const PRESAS = [['ψ','#e0b878','cervo'],['ƕ','#d9803f','javali'],['s','#d4ff4a','sapo-gigante','#7a2a8a'],['J','#ffe14a','jacaré','#9a2f1a']];
const MODOS = [['Selecionar','selecionar'],['Grupo','grupo'],['Ordenar','ordenar'],['Casa · 30','casa'],['Lavoura · 20','lavoura'],['Torre · 80','torre'],['Biblioteca · 800','biblioteca'],['Estátua · 1500','estatua'],['Castelo · 4000','castelo'],['Píer · 60','pier']];
const LOTES = {casa:[2,2], lavoura:[6,2], torre:[1,1], biblioteca:[5,3], estatua:[1,1], castelo:[9,5], pier:[1,1]};
const PODERES = [['Invasão','invasao'],['Dragão','dragao'],['Desabamento','desabamento'],['+500 comida','comida'],['+500 madeira','madeira'],['+500 tesouro','tesouro'],['Curar todos','cura'],['Bênção','bencao'],['+10 gente','imigrantes'],['Mais monstros','monstros']];
const DICAS = {grupo:'Arraste uma caixa no mapa pra pegar várias pessoas (ou clique em cada uma). Depois use Ordenar ou troque o ofício de todas.', selecionar:'Clique num @ pra acompanhar. Shift+clique soma ao grupo.', ordenar:'Selecione alguém e clique no mapa: ele vai até lá.', casa:'Clique na vila pra construir (precisa de madeira).', lavoura:'Clique na vila pra plantar (precisa de madeira).', torre:'Clique na vila pra erguer uma torre (precisa de madeira).', biblioteca:'O povo aprende mais depressa. Custa madeira e tesouro; só uma.', estatua:'Homenageia os heróis e enche as caravanas. Só uma.', castelo:'Faz da vila um reino e atira nos invasores. Só um.', pier:'Clique na água (ou na margem): um píer de tábuas com um barco de pesca. Os pescadores pescam bem mais de barco. Custa madeira.'};
// cada masmorra tem um tom de chão
const FUNDOS_DE_CAVERNA = {A:'#1d1513', B:'#13171f', C:'#131b14', D:'#0f1923', E:'#1c1210'};
// o que cada estação muda na vila: [cor do símbolo, cor do fundo]
const CLIMAS = {
  Verao:{5:['#86a855','#151f13']},
  Outono:{5:['#9a8a4a','#1c1b11'],13:['#c9772e','#1d170e'],41:['#c98f5a','#1c1b11']},
  Inverno:{5:['#aab9c8','#262c35'],9:['#aab9c8','#262c35'],13:['#86a3a8','#222a32'],18:['#a7b58a','#222a32'],41:['#aab9c8','#262c35'],47:['#9db8b0','#2a3438'],48:['#b9c9c4','#2a3438'],49:['#6f8f86','#222a32'],6:['#bfe3f5','#1f3a55'],10:['#8b7f72','#24252a'],28:['#c9c9d5','#262c35']}
};
const ESTACOES = {Primavera:'primavera',Verao:'verão',Outono:'outono',Inverno:'inverno'};
const FUNDO = '#0d0e12', PROPORCAO = 1.6;

// efeitos da luta: empurrão, investida, esquiva, inimigo na lava ou no fogo, batida na parede, recuo
const EFEITOS = [['#f2d675','→'], ['#ff79c6','→'], ['#4fb3d9','~'], ['#ff7a1a','*'], ['#ffffff','!'], ['#9fd8ff','←']];
const efeitosVistos = new Map();
// menu do botão direito (js/menu/menu.js e o menu do terminal): descrição de cada construção por número da célula
const CONSTRUCOES = {
  12:'Abriga moradores.', 21:'Dá comida à vila.', 22:'Defende a vila contra invasores.', 23:'Atira nos invasores que chegam perto.',
  24:'Cuida de quem está ferido.', 25:'Oficina de armas e armaduras.', 26:'Lugar de descanso e conversa.', 27:'Cura a vila com uma bênção (uma vez por dia).',
  36:'Lugar de treino e de combate.', 37:'Lugar de troca com mercadores.', 42:'Guarda livros e abre pesquisas.', 43:'Estátua que honra a vila.',
  44:'O castelo marca uma nova era da vila.', 45:'Casa mais forte, de pedra.', 46:'Mina de pedra e minérios.', 50:'Píer para pescar e atracar barcos.'
};
// só estas caem com "demolir" (o servidor confere de novo): casa, casa de pedra, lavoura e torre solta; e quanta madeira volta
const DEMOLIVEL = {12:'a casa', 45:'a casa de pedra', 21:'a lavoura', 23:'a torre'};
const PRECO_DEMOLIR = {12:15, 45:20, 21:10, 23:40};
