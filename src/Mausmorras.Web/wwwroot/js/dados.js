// mesmos símbolos e cores do jogo de terminal, na ordem do enum TipoDeCelula; 255 = não explorado
const CELULAS = [['#','#4a4a52'],['%','#8a6a3a'],['.','#7a7568'],['+','#c9974a'],['>','#6fc9c0'],[',','#6a9b5e'],['~','#3f6ea0'],[':','#9c8a5e'],
  ['$','#d4af37'],['!','#b57edc'],['"','#6b4630'],['o','#8c8478'],['⌂','#a0623c'],['♣','#3f6b34'],['▼','#e8622e'],['▲','#c9974a'],
  ['.','#a0623c'],['^','#e8833a'],['♣','#8a9f4a'],['z','#6a5a7a'],['b','#7a5a2a'],['✿','#c9a23a'],
  ['█','#7d7a72'],['♜','#f2d675'],['✚','#ff6b6b'],['¥','#e8833a'],['♨','#d4af37'],['Ω','#c9e3ff'],['†','#a9a9b5'],
  ['τ','#d77bb0'],['◆','#6fe3ff'],['˄','#b5473f'],['π','#fff3b0'],['Å','#ffb347'],['¡','#ff9a3c'],['☠','#d8d2bf'],['Θ','#c9974a'],['¤','#d4af37'],
  ['·','#d9c28a'],['·','#b9a37a'],['=','#d9a55a'],['*','#e58fb8'],['▤','#e0d6ff'],['♞','#f2d675'],['♛','#ffd23f'],['⌂','#b9b2a4'],['∩','#e0b25a'],
  ['≈','#5f8a4a'],['|','#a3b35a'],['♀','#3fb58a'],['≡','#a8793f'],['υ','#e8c27a'],
  ['·','#8fd3f0'],['*','#e6f4ff'],['▓','#7fc4e4'],
  ['≈','#ff6a1a'],['▓','#3b3436'],['·','#8a8480'],
  ['▲','#ff7a1a'],['▒','#3a3430'],
  ['.','#d9b86a'],['Ψ','#6fbf4a'],['≈','#4fc3d9'],['♣','#1f7a3a'],['§','#7fc24a'],['~','#6e5430'],
  ['·','#a070c0'],['Τ','#6fe3d4'],['·','#dfeaf5'],['♣','#3f7a66'],
  ['·','#8a4aa8'],['Ƭ','#9a3a8a'],['‡','#d0305a'],['·','#f4eed2'],['◆','#aef0ff'],['*','#ffe6a0']]; // gelo, neve, geleira (gruta gelada); lava, basalto, cinzas (vulcão); fogo, terra queimada (incêndio); duna, cacto, oásis, mata densa, cipós, lama (deserto e selva); micélio, cogumelo gigante, neve da tundra, pinheiro; terra corrompida, árvore retorcida, espinhos, chão sagrado, cristal sagrado, flor brilhante
const OFICIOS = [['Explorador','#7fb8d9'],['Lenhador','#c9a876'],['Coletor','#b57edc'],['Guerreira','#ff79c6'],['Pescador','#4fb3d9'],['Minerador','#d9a066'],['Bardo','#e6c84a'],['Escritor','#9fd6a0']];
// símbolo, cor e nome, na ordem do enum Especie
const MONSTROS = [['r','#a8887a','rato'],['g','#8fd14f','goblin'],['O','#e8622e','orc'],['T','#ff4d4d','troll'],['D','#ffd23f','DRAGÃO'],['λ','#b9c2cc','lobo'],['G','#c98a4b','ogro'],['H','#d45fbf','GIGANTE'],['Ѧ','#7fe0ff','WYVERN'],['v','#9fd8ff','morcego de gelo'],['Ξ','#cfe8f7','lobo gelado'],['Y','#ffffff','yeti'],['C','#5fd0ff','COLOSSO DE GELO'],['i','#ff7a3a','diabrete'],['S','#ffb02e','salamandra'],['M','#d9663a','golem de magma'],['Ж','#ff3d1f','TITÃ DE MAGMA'],['Ł','#ffe9a8','lobo alfa'],['Φ','#b04fe0','MAGO SOMBRIO'],['z','#7fbf5f','zumbi'],['e','#f2c14e','escorpião do deserto'],['A','#9fd45a','aranha gigante'],['Q','#e070ff','esporo-monstro'],['U','#e8f4ff','urso polar'],['X','#c0306a','devorador'],['¥','#fffaf0','unicórnio'],['m','#8fe05a','gosma'],['K','#ff9a2e','REI GOBLIN']];
// bichos de caça, na ordem do enum Caca: símbolo, cor e nome
const PRESAS = [['ψ','#e0b878','cervo'],['ƕ','#d9803f','javali'],['s','#d4ff4a','sapo-gigante','#7a2a8a'],['J','#ffe14a','jacaré','#9a2f1a']];
const NOMES_DE_CELULA = ['Parede','Parede decorada','Chão','Porta','Escada','Grama','Água','Entulho','Ouro','Item','Terra','Pedra','Casa','Árvore','Entrada de masmorra','Saída pra vila','Piso','Fogueira','Árvore frutífera','Cama','Baú','Lavoura','Muralha','Torre','Enfermaria','Ferraria','Taverna','Templo','Túmulo','Cogumelo','Cristal','Armadilha','Altar','Acampamento','Tocha','Ossos','Arena','Mercado','Areia','Estrada','Ponte','Flores','Biblioteca','Estátua','Castelo','Casa de pedra','Mina','Brejo','Juncos','Mangue','Píer','Barco de pesca','Gelo','Neve','Geleira','Lava','Basalto','Cinzas','Fogo','Terra queimada','Duna','Cacto','Oásis','Mata densa','Cipós','Lama','Micélio','Cogumelo gigante','Neve da tundra','Pinheiro','Terra corrompida','Árvore retorcida','Espinhos','Chão sagrado','Cristal sagrado','Flor brilhante'];
const MODOS = [['Selecionar','selecionar'],['Grupo','grupo'],['Ordenar','ordenar'],['Casa · 30','casa'],['Lavoura · 20','lavoura'],['Torre · 80','torre'],['Biblioteca · 800','biblioteca'],['Estátua · 1500','estatua'],['Castelo · 4000','castelo'],['Píer · 60','pier']];
const LOTES = {casa:[2,2], lavoura:[6,2], torre:[1,1], biblioteca:[5,3], estatua:[1,1], castelo:[9,5], pier:[1,1]};
const PODERES = [['Invasão','invasao'],['Dragão','dragao'],['Desabamento','desabamento'],['+500 comida','comida'],['+500 madeira','madeira'],['+500 tesouro','tesouro'],['Curar todos','cura'],['Bênção','bencao'],['+10 gente','imigrantes'],['Mais monstros','monstros']];
const DICAS = {grupo:'Arraste uma caixa no mapa pra pegar várias pessoas (ou clique em cada uma). Depois use Ordenar ou troque o ofício de todas.', selecionar:'Clique num @ pra acompanhar. Shift+clique soma ao grupo.', ordenar:'Selecione alguém e clique no mapa: ele vai até lá.', casa:'Clique na vila pra construir (precisa de madeira).', lavoura:'Clique na vila pra plantar (precisa de madeira).', torre:'Clique na vila pra erguer uma torre (precisa de madeira).', biblioteca:'O povo aprende mais depressa. Custa madeira e tesouro; só uma.', estatua:'Homenageia os heróis e enche as caravanas. Só uma.', castelo:'Faz da vila um reino e atira nos invasores. Só um.', pier:'Clique na água (ou na margem): um píer de tábuas com um barco de pesca. Os pescadores pescam bem mais de barco. Custa madeira.'};
// cor de fundo de cada tipo de célula na vila (índices do enum TipoDeCelula)
const FUNDOS = {1:'#1c1b1f',2:'#1a1916',5:'#132017',6:'#10253f',9:'#132017',10:'#221c13',11:'#212126',12:'#2b1b13',13:'#0f1d12',16:'#221a14',17:'#3a2210',18:'#0f1d12',
  21:'#26200e',22:'#2c2a24',23:'#2c2a24',24:'#2e1c1c',25:'#2e2016',26:'#2c2614',27:'#1c2430',28:'#132017',36:'#2a2016',37:'#2c2614',38:'#2e2817',39:'#2f271b',40:'#3d2c17',41:'#142318',42:'#2c2630',43:'#1f2a2a',44:'#2e2e34',45:'#2a2623',46:'#2b2622',47:'#1a2a1c',48:'#1c2a1a',49:'#12241a',50:'#2e2415',51:'#10253f',7:'#2a2218',58:'#3a1a08',59:'#1c1816',60:'#2e2615',61:'#2e2615',62:'#10253f',63:'#0c1f10',64:'#13281a',65:'#1e1a12',66:'#1a1224',67:'#14202a',68:'#252d36',69:'#1d2a30',70:'#1a0f22',71:'#150c1c',72:'#200d18',73:'#2a2a30',74:'#242a3a',75:'#2c2a30'};
// cada masmorra tem um tom de chão
const FUNDOS_DE_CAVERNA = {A:'#1d1513', B:'#13171f', C:'#131b14', D:'#0f1923', E:'#1c1210'};
// o que cada estação muda na vila: [cor do símbolo, cor do fundo]
const CLIMAS = {
  Verao:{5:['#86a855','#151f13']},
  Outono:{5:['#9a8a4a','#1c1b11'],13:['#c9772e','#1d170e'],41:['#c98f5a','#1c1b11']},
  Inverno:{5:['#aab9c8','#262c35'],9:['#aab9c8','#262c35'],13:['#86a3a8','#222a32'],18:['#a7b58a','#222a32'],41:['#aab9c8','#262c35'],47:['#9db8b0','#2a3438'],48:['#b9c9c4','#2a3438'],49:['#6f8f86','#222a32'],6:['#bfe3f5','#1f3a55'],10:['#8b7f72','#24252a'],28:['#c9c9d5','#262c35']}
};
const LUZES = new Set([17,23,26,27,33,34,44,58,67,74]);
// cores do mini-mapa; o que não estiver aqui usa a cor do símbolo
const MINI = {5:'#1f3a24',9:'#1f3a24',13:'#2c5a2a',18:'#3d6a30',6:'#2f6ea8',2:'#4a463c',10:'#4a3c28',38:'#9a8a5a',39:'#b9a37a',40:'#d9a55a',41:'#35543a',11:'#6a6a70',12:'#b0673f',22:'#c9c5b8',46:'#e0b25a',47:'#3a5a34',48:'#5a6a30',49:'#1f4a2c',50:'#8a6a3a',51:'#c9a05a',52:'#3a5a74',53:'#8fa9b8',54:'#7fc4e4',55:'#e0531a',56:'#3b3436',57:'#4a4543',58:'#ff6a1a',59:'#2a2422',60:'#c9a85a',61:'#5a8f3a',62:'#3fb0d0',63:'#0f4a22',64:'#2f6a2a',65:'#4a3a22',66:'#6a3a8a',67:'#3fd0c0',68:'#d9e6f2',69:'#2a5a4a',70:'#5a2a7a',71:'#3a1a4a',72:'#a02050',73:'#ece6c8',74:'#9fe8ff',75:'#ffe0a0'};
const ESTACOES = {Primavera:'primavera',Verao:'verão',Outono:'outono',Inverno:'inverno'};
const FUNDO = '#0d0e12', PROPORCAO = 1.6;

// efeitos da luta: empurrão, investida, esquiva, inimigo na lava ou no fogo, batida na parede, recuo
const EFEITOS = [['#f2d675','→'], ['#ff79c6','→'], ['#4fb3d9','~'], ['#ff7a1a','*'], ['#ffffff','!'], ['#9fd8ff','←']];
const efeitosVistos = new Map();
