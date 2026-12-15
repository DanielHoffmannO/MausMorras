function botoes(el, itens){
  while (el.children.length < itens.length) el.appendChild(document.createElement('button'));
  while (el.children.length > itens.length) el.lastChild.remove();
  itens.forEach((it, i) => { const b = el.children[i]; b.textContent = it.texto; b.className = it.ativo ? 'ativo' : ''; b.onpointerdown = it.clique; });
}
// "rótulo 12" vira rótulo apagado com o número aceso
const comNumeros = itens => itens.map(t => '<span class="n">' + t.replace(/(\d+)$/, '<b>$1</b>') + '</span>').join(' · ');
function atualizarAndares(d){
  // na barra só aparece cada masmorra; os andares dela surgem quando se entra
  const masmorra = andar ? d.andares[andar].nome[0] : null;
  const letras = [...new Set(d.andares.slice(1).map(a => a.nome[0]))];
  const daLetra = l => d.andares.map((a,i) => ({...a, i})).filter(a => a.i && a.nome[0] === l);
  const ir = i => () => { seguido = null; irPara(i); };
  botoes($('andares'), [{texto:'Vila', ativo:andar===0, clique:ir(0)},
    ...letras.map(l => ({texto:'▼'+l, ativo:masmorra===l, clique:ir(daLetra(l)[0].i)}))]);
  botoes($('subandares'), masmorra ? daLetra(masmorra).map(a => ({texto:a.nome+' '+a.explorado+'%'+(a.gente ? ' · '+a.gente : ''), ativo:a.i===andar, clique:ir(a.i)})) : []);
}
function atualizar(){
  const d = estado;
  atualizarAndares(d);
  perguntar(d.decisao, d.pesoDecisao);
  botoes($('velocidades'), [['❚❚',0],['1×',1],['3×',3],['10×',10]].map(([t,v]) => ({texto:t, ativo:d.velocidade===v, clique:() => enviar({velocidade:v})})));
  $('numeros').innerHTML = comNumeros(['gente '+d.vivos,'comida '+d.comida+(d.comida < Math.max(30, d.vivos * 3) ? ' ⚠' : ''),'madeira '+d.madeira,'tesouro '+d.tesouro,'dia '+d.dia+' '+ESTACOES[d.estacao]+(d.noite ? ' ☾' : ' ☼')+(d.clima ? ' · '+['','chuva','neve','tempestade'][d.clima] : '')])
    + (d.evento ? ' · <span style="color:var(--destaque)">☄ '+d.evento.nome+' ('+restaDoEvento(d.evento)+')</span>' : '')
    + (d.expedicaoTotal ? ' · <span style="color:var(--destaque)">⚔ expedição '+d.expedicaoTotal+'</span>' : '')
    + (andar === 0 && d.invasores > 5 ? ' · <span class="alerta">‼ vila sob ataque</span>' : '');
  if (hud.mais) $('detalhes').innerHTML = comNumeros([d.era.toUpperCase(),'crianças '+d.criancas,'guerreiras '+d.guerreiras,'casas '+d.casas,'lavouras '+d.lavouras,'torres '+d.torres,'expedição '+d.expedicao,'ameaça ×'+d.ameaca,'casas de pedra '+d.casasDePedra,'invasores '+d.invasores,'invasões '+d.invasoes,'chefes abatidos '+d.chefes,'abates '+d.abates,'mortes '+d.mortes]);
  if (hud.mais) $('detalhes').innerHTML += '<br>próxima obra: ' + d.proximaObra + '<br>Tesouro hoje: ' + d.tesouroHoje + ' · guardado ' + d.reservaDoTesouro;
  alertar(d);
  $('titulo').textContent = andar ? 'Caverna ' + d.andares[andar].nome : 'Vila';
  const h = d.habitantes.find(h => h.id === seguido);
  for (const id of [...grupo]) if (!d.habitantes.some(g => g.id === id)) grupo.delete(id);
  $('selecionado').hidden = !seguido && !grupo.size;
  $('ficha-grupo').hidden = !grupo.size;
  $('ficha').hidden = !seguido;
  if (grupo.size) $('ficha-grupo').textContent = `Grupo: ${grupo.size} pessoas` + (seguido ? '' : ' · ordene no mapa (modo Ordenar)');
  if (seguido) fichaDe(h, d);
  if (h && modo === 'selecionar'){ if (h.andar !== andar) irPara(h.andar, false); else centro = {x:h.x+.5, y:h.y+.5}; }
  ferramentas(h);
  painelPesquisa();
  if (hud.cronica) noticiar(d.cronica);
  $('total').textContent = d.vivos;
  if (hud.herois) homenagear(d);
  $('n-chefes').textContent = d.chefesVivos.length;
  if (hud.chefes) enfrentar(d);
  if (hud.cidades) vizinhar(d.cidades);
  if (hud.gente) listar(d);
}
// o dia tem 24 "horas" de 25 ciclos; o evento mostra quanto falta e em que onda está
function restaDoEvento(e){ return 'faltam ' + Math.ceil(e.restam / 25) + ' h' + (e.ondas ? ' · onda ' + Math.min(e.onda + 1, e.ondas) + '/' + e.ondas : ''); }
// avisos que valem em qualquer andar (a vila continua lá em cima)
function alertar(d){
  const gente = d.habitantes.filter(h => !h.crianca), faminta = gente.filter(h => h.fome >= 80).length, ferida = gente.filter(h => h.vidaMaxima > 1 && h.vida < h.vidaMaxima * .3).length;
  const lista = [];
  if (d.invasores > 0) lista.push([`‼ ${d.invasores} invasores${andar ? ' na vila' : ''}`, d.invasores > 5]);
  if (d.evento) lista.push([`☄ ${d.evento.nome} · ${restaDoEvento(d.evento)}`, d.evento.tipo === 1 || d.evento.tipo === 0 && d.noite]);
  if (d.comida < Math.max(30, d.vivos * 3)) lista.push([d.comida <= 0 ? '⚠ sem comida' : `⚠ comida baixa (${d.comida})`, d.comida <= 0]);
  if (faminta) lista.push([`${faminta} com muita fome`, false]);
  if (ferida) lista.push([`${ferida} quase morrendo`, false]);
  const chave = JSON.stringify(lista);
  if (chave !== alertado){
    alertado = chave;
    const itens = lista.map(([t, p]) => Object.assign(document.createElement('span'), {textContent:t, className:p ? 'pisca' : ''}));
    // no celular os alertas viram um ícone com contador (toque abre a lista); no desktop continuam em lista
    if (innerWidth <= 760 && itens.length){
      const resumo = Object.assign(document.createElement('span'), {textContent:'⚠ ' + itens.length, className:'resumo' + (lista.some(a => a[1]) ? ' pisca' : '')});
      resumo.onclick = () => $('alertas').classList.toggle('aberto');
      $('alertas').replaceChildren(resumo, ...itens);
    } else $('alertas').replaceChildren(...itens);
    document.title = (lista.some(a => a[1]) ? '‼ ' : '') + 'Mausmorras';
  }
}
let alertado = '';
const NOMES_DO_RISCO = ['baixo', 'médio', 'alto'];
function dicaDaOpcao(o){
  const linha = (rotulo, texto) => '<div><span class="d-rotulo">' + rotulo + '</span> ' + texto + '</div>';
  return linha('Custa:', o.custo) + linha('Pode render:', o.ganho)
    + linha('Risco:', '<b class="r' + o.risco + '">' + NOMES_DO_RISCO[o.risco].toUpperCase() + '</b>' + (o.vidas ? ' · pode custar vidas' : ''))
    + '<div class="d-padrao">' + o.padrao + '</div>';
}
function mostrarDica(o, botao){
  const dica = $('d-dica');
  dica.innerHTML = dicaDaOpcao(o);
  dica.hidden = false;
  dica.className = botao === 'd-sim' ? 'esq' : 'dir';
}
const esconderDica = () => { $('d-dica').hidden = true; };
let perguntaDoCartao = -1;
function perguntar(q, peso){
  $('decisao').hidden = !q;
  if (!q){ perguntaDoCartao = -1; esconderDica(); return; }
  $('d-titulo').textContent = q.titulo;
  $('d-texto').textContent = q.texto;
  $('d-prazo').value = q.resta;
  const p = peso && peso.id === q.id ? peso : null;
  $('d-aviso').hidden = !p;
  if (p){
    $('d-aviso').textContent = p.aviso + ' · opção prudente: ' + q.recusar + ' ★';
    $('d-aviso').className = 'g' + p.grav;
  }
  if (perguntaDoCartao === q.id) return; // o resto só muda quando chega outra pergunta (não mexe no botão no meio do toque)
  perguntaDoCartao = q.id;
  esconderDica();
  for (const [botao, texto, aceitar, o] of [['d-sim', q.aceitar, 1, p && p.sim], ['d-nao', q.recusar, 0, p && p.nao]]){
    const b = $(botao);
    b.textContent = texto + (o && o.prudente ? ' ★' : '');
    b.className = o ? 'r' + o.risco : '';
    const decidir = () => { enviar({cmd:'decidir', id:q.id, aceitar}); $('decisao').hidden = true; esconderDica(); };
    let segurou = false, relogio = 0;
    b.onpointerenter = e => { if (o && e.pointerType !== 'touch') mostrarDica(o, botao); };
    b.onpointerleave = () => { clearTimeout(relogio); esconderDica(); };
    b.onpointerdown = e => {
      if (e.pointerType !== 'touch') return decidir(); // mouse: clica na hora, como sempre
      segurou = false;
      clearTimeout(relogio);
      relogio = setTimeout(() => { segurou = true; if (o) mostrarDica(o, botao); }, 450); // toque e segurar mostra a dica
    };
    b.onpointerup = e => {
      if (e.pointerType !== 'touch') return;
      clearTimeout(relogio);
      if (segurou){ esconderDica(); return; } // só olhou a dica: não decide
      decidir();
    };
    b.onpointercancel = () => { clearTimeout(relogio); esconderDica(); };
    b.oncontextmenu = e => e.preventDefault();
  }
}
let noticiado = '', marca = null;
function noticiar(cronica){
  // só refaz quando há notícia nova, senão o clique se perde no meio da troca
  const chave = JSON.stringify(cronica);
  if (chave === noticiado) return;
  noticiado = chave;
  $('cronica').replaceChildren(...cronica.map(({texto, onde}) => {
    const l = Object.assign(document.createElement('div'), {textContent:texto});
    if (onde){ l.dataset.lugar = '1'; l.title = 'ir até lá'; l.onpointerdown = () => visitar(onde); }
    return l;
  }));
}
const estreito = () => innerWidth <= 760;
function visitar({andar:n, x, y}){
  seguido = null;
  if (estreito() && hud.painel){ hud.painel = false; arrumar(); }
  irPara(n, false);
  centro = {x:x+.5, y:y+.5};
  zoom = Math.max(zoom, 11);
  marca = {andar:n, x, y, ate:Date.now() + 5000};
  sujo = true;
}
let enfrentado = '';
function enfrentar(d){
  const chave = JSON.stringify([d.chefesVivos.map(c => [c.nome, c.andar, c.vida]), d.expedicaoTotal, d.expedicaoAndar, d.furiaAcesa, d.tesouro >= 300]);
  if (chave === enfrentado) return;
  enfrentado = chave;
  const el = (tipo, textContent, classe) => Object.assign(document.createElement(tipo), {textContent, className:classe || ''});
  const botao = (texto, clique, dica) => Object.assign(el('button', texto), {title:dica || '', onpointerdown:clique});
  // chefes iguais (mesmo nome e andar) viram uma linha só, com contagem
  const grupos = [];
  for (const c of d.chefesVivos){
    const g = grupos.find(g => g[0].nome === c.nome && g[0].andar === c.andar);
    if (g) g.push(c); else grupos.push([c]);
  }
  const linhas = grupos.map(g => {
    const c = g[0], n = g.length, pct = Math.round(100 * Math.min(...g.map(x => x.vida / x.vidaMaxima)));
    const cheios = Math.max(0, Math.min(8, Math.round(8 * pct / 100)));
    const linha = el('div', '', 'chefe');
    const acoes = el('div', '', 'acoes');
    acoes.append(botao('ver', () => visitar({andar:c.andar, x:c.x, y:c.y}), 'ir até lá'));
    if (!d.expedicaoTotal) acoes.append(botao(n > 1 ? `enviar guerreiras (${n})` : 'enviar guerreiras', () => enviar({cmd:'expedicao', andar:c.andar}), n > 1 ? 'manda a elite descansada enfrentar estes chefes (todos neste lugar)' : 'manda a elite descansada enfrentar este chefe'));
    const nome = el('b', n > 1 ? `${c.nome} ×${n}` : c.nome), vida = el('span', ' ' + '█'.repeat(cheios) + '░'.repeat(8 - cheios) + ` ${pct}%` + (n > 1 ? ' (o mais ferido)' : ''), 'barra-vida');
    linha.append(nome, el('span', ' · ' + c.onde + ' '), vida, acoes);
    return linha;
  });
  if (d.expedicaoTotal){
    const alvo = d.expedicaoAndar === 0 ? 'a mata' : 'a caverna ' + d.andares[d.expedicaoAndar]?.nome;
    const caixa = el('div', `⚔ ${d.expedicaoTotal} guerreiras em marcha para ${alvo}${d.furiaAcesa ? ' · em fúria' : ''}`, 'expedicao');
    const acoes = el('div', '', 'acoes');
    acoes.append(botao('fúria · 300', () => enviar({cmd:'furia'}), 'cura a expedição e a deixa mais forte por um tempo'), botao('chamar de volta', () => enviar({cmd:'retirada'})));
    caixa.append(acoes);
    linhas.push(caixa);
  }
  $('chefes').replaceChildren(...(linhas.length ? linhas : [el('div', 'Nenhum chefe à vista.')]));
}
let vizinhado = '';
function vizinhar(cidades){
  const chave = JSON.stringify(cidades);
  if (chave === vizinhado) return;
  vizinhado = chave;
  const el = (tipo, textContent) => Object.assign(document.createElement(tipo), {textContent});
  $('cidades').replaceChildren(...cidades.map(c => {
    const nome = el('b', c.nome), presente = el('button', 'presente · 200');
    nome.title = 'ir até lá'; nome.onpointerdown = () => visitar({andar:0, x:c.x, y:c.y});
    presente.title = 'mandar 200 de comida'; presente.onpointerdown = () => enviar({cmd:'presente', cidade:c.nome});
    const linha = document.createElement('div');
    linha.append(nome, el('span', `${c.estagio} · ${c.gente} hab.`), presente);
    return linha;
  }));
}
let homenageado = '';
function homenagear(d){
  const vivos = d.habitantes.filter(h => h.titulo).sort((a,b) => b.chefes - a.chefes || b.nivel - a.nivel).slice(0, 10);
  const chave = JSON.stringify([vivos.map(h => [h.id, h.titulo, h.chefes]), d.memoria]);
  if (chave === homenageado) return;
  homenageado = chave;
  const linha = (tipo, textContent) => Object.assign(document.createElement(tipo), {textContent});
  const chefes = n => n + (n === 1 ? ' chefe' : ' chefes');
  $('herois').replaceChildren(
    linha('b', '★ Vivos'),
    ...(vivos.length ? vivos.map(h => {
      const l = linha('div', `${h.nome}, ${h.titulo} · ${chefes(h.chefes)}`);
      l.dataset.id = h.id; l.onpointerdown = () => seguir(h.id);
      return l;
    }) : [linha('div', 'Ninguém derrubou um chefe ainda.')]),
    linha('b', '† Na memória'),
    ...(d.memoria.length ? d.memoria.map(m => linha('div', `${m.nome}${m.titulo ? ', ' + m.titulo : ''} · nível ${m.nivel} · morreu ${m.como} no dia ${m.dia}`))
      : [linha('div', 'A vila ainda não perdeu nenhum grande.')]));
}
function barra(nome, f, texto, malSeCheio){
  const el = document.createElement('span'), cheios = Math.max(0, Math.min(10, Math.round(10 * f)));
  const ruim = malSeCheio ? f >= .8 : f < .3, medio = malSeCheio ? f >= .5 : f < .6;
  el.className = 'medidor ' + (ruim ? 'ruim' : medio ? 'medio' : 'bom');
  el.textContent = `${nome.padEnd(4)} ${'█'.repeat(cheios)}${'░'.repeat(10 - cheios)} ${texto}`;
  return el;
}
function fichaDe(h, d){
  const linha = (tipo, texto) => Object.assign(document.createElement(tipo), {textContent:texto});
  if (!h) return $('ficha').replaceChildren(linha('span', 'Não está mais entre nós.'));
  const onde = h.andar ? 'caverna ' + d.andares[h.andar].nome : 'vila';
  $('ficha').replaceChildren(linha('b', h.titulo ? `★ ${h.nome}, ${h.titulo}` : h.nome),
    linha('span', `${h.crianca ? 'Criança' : OFICIOS[h.oficio][0]} · ${h.idade} anos · nível ${h.nivel}`),
    barra('vida', h.vida / h.vidaMaxima, `${h.vida}/${h.vidaMaxima}`, false),
    barra('fome', h.fome / 100, h.fome >= 80 ? 'faminto!' : h.fome >= 50 ? 'com fome' : 'bem', true),
    linha('span', `arma +${h.arma} · armadura +${h.armadura} · ${h.chefes ? h.chefes + ' chefes abatidos' : 'nenhum chefe abatido'}`),
    linha('span', `${h.acao} (${onde})${h.expedicao ? ' · em expedição' : ''}`));
}
function listar(d){
  const lista = $('lista'), gente = [...d.habitantes].sort((a,b) => b.nivel - a.nivel || a.id - b.id);
  while (lista.children.length < gente.length){ const l = document.createElement('div'); l.append(document.createElement('b'), document.createElement('span')); lista.appendChild(l); }
  while (lista.children.length > gente.length) lista.lastChild.remove();
  gente.forEach((g, i) => { const l = lista.children[i]; l.className = g.id === seguido ? 'ativo' : ''; l.firstChild.textContent = (g.titulo ? '★ ' : '') + g.nome; l.firstChild.style.color = OFICIOS[g.oficio][1]; l.lastChild.textContent = 'nv '+g.nivel+' · '+g.acao; l.onpointerdown = () => seguir(g.id); });
}
function ferramentas(h){
  botoes($('modos'), MODOS.map(([texto, m]) => ({texto, ativo:modo===m, clique:() => { modo = m; sujo = true; if (estado) atualizar(); }})));
  if (estado) botoes($('focos'), estado.focos.map((nome, i) => ({texto:nome, ativo:estado.foco===i, clique:() => enviar({cmd:'foco', opcao:i})})));
  if (estado){ botoes($('decretos'), estado.decretos.map((nome, i) => ({texto:nome, ativo:estado.decreto===i, clique:() => enviar({cmd:'decreto', opcao:i})}))); $('decreto-texto').textContent = '· ' + estado.decretosTexto[estado.decreto]; }
  $('dica').textContent = DICAS[modo] + (modo === 'ordenar' ? (grupo.size ? ' (mandando o grupo de ' + grupo.size + ')' : h ? ' (mandando ' + h.nome + ')' : '') : '');
  const emGrupo = grupo.size > 0;
  const oficios = emGrupo ? OFICIOS.map((o, i) => ({texto:o[0], clique:() => enviar({cmd:'grupooficio', ids:[...grupo].join(','), oficio:i})})) : h && !h.crianca ? OFICIOS.map((o, i) => ({texto:o[0], ativo:h.oficio===i, clique:() => enviar({cmd:'oficio', id:seguido, oficio:i})})) : [];
  if (!emGrupo && h && !h.crianca) oficios.push({texto:'conversar', clique:() => enviar({cmd:'conversar', id:seguido})}, ...(h.oficio === 3 ? [{texto:'capitã', ativo:estado && estado.capita && estado.capita.id===h.id, clique:() => enviar({cmd:'capita', id:seguido})}] : []));
  $('oficios').style.display = oficios.length ? '' : 'none';
  if (oficios.length) botoes($('oficios'), oficios);
  if (!$('poderes').children.length) botoes($('poderes'), [...PODERES.map(([texto, nome]) => ({texto, clique:() => enviar({cmd:'poder', nome})})),
    {texto:'Novo mundo', clique:() => { if (confirm('Apagar este mundo e começar outro?')) { seguido = null; recentrar = true; irPara(0); enviar({cmd:'novo'}); } }}]);
}
// ---- interações com lugares: clique numa torre, no templo ou numa cidade vizinha ----
let cartaoDoLugar = null;
function fecharLugar(){ if (cartaoDoLugar){ cartaoDoLugar.remove(); cartaoDoLugar = null; } }
function abrirLugar(alvo){
  fecharLugar();
  if (!estado || andar !== 0 || !celulas) return false;
  const tipo = celulas[alvo.y * estado.largura + alvo.x], d = estado;
  let item = null;
  const cidade = d.cidades.find(c => Math.abs(c.x - alvo.x) <= 22 && Math.abs(c.y - alvo.y) <= 14);
  if (tipo === 27) item = ['Templo', 'Cura todos na vila (120 de tesouro, uma vez por dia).', d.bencaoPronta ? [['abençoar', {cmd:'lugar', acao:'bencao', x:alvo.x, y:alvo.y}]] : []];
  else if (tipo === 23){
    const reforcada = d.reforcadas.some(([x, y]) => x === alvo.x && y === alvo.y);
    item = ['Torre de vigia', reforcada ? 'Reforçada: atira com o dobro da força.' : 'Reforçar custa 60 de madeira e dobra o tiro.', reforcada ? [] : [['reforçar', {cmd:'lugar', acao:'reforcar', x:alvo.x, y:alvo.y}]]];
  } else if (cidade){
    const dip = d.diplomacia.find(x => x.nome === cidade.nome) || {};
    const acoes = !dip.pronta || dip.rancor ? [] : [...(dip.aliada ? [] : [['aliança · 150', {cmd:'diplomacia', cidade:cidade.nome, acao:'alianca'}], ['pedir tributo', {cmd:'diplomacia', cidade:cidade.nome, acao:'tributo'}]]), ['presente · 200', {cmd:'presente', cidade:cidade.nome}]];
    const situacao = dip.aliada ? 'aliada: caravanas mais cheias' : dip.rancor ? 'de cara virada, sem conversa por uns dias' : 'neutra';
    item = [`${cidade.nome} (${cidade.estagio}, ${cidade.gente} hab.)`, `${situacao}. ${dip.pronta ? 'Aliança e tributo podem dar errado.' : 'Só recebe outro enviado amanhã.'}`, acoes];
  }
  if (!item) return false;
  const [titulo, texto, acoes] = item;
  const cartao = document.createElement('div');
  cartao.style.cssText = 'position:absolute;left:8px;bottom:8px;max-width:260px;background:rgba(20,20,26,.95);border:1px solid #f2d675;padding:8px;z-index:6;font-size:13px';
  const nome = Object.assign(document.createElement('b'), {textContent:titulo}), p = Object.assign(document.createElement('p'), {textContent:texto});
  p.style.margin = '4px 0';
  cartao.append(nome, p);
  for (const [rotulo, cmd] of [...acoes, ['fechar', null]]){
    const b = Object.assign(document.createElement('button'), {textContent:rotulo});
    b.onclick = () => { if (cmd) enviar(cmd); fecharLugar(); };
    cartao.append(b, ' ');
  }
  $('palco').append(cartao);
  // acima dos alertas (e do botão painel no celular), nunca por cima deles
  cartao.style.bottom = Math.max(8, $('palco').clientHeight - $('alertas').offsetTop + 6) + 'px';
  cartaoDoLugar = cartao;
  return true;
}
// ---- festas e pesquisa ----
function painelPesquisa(){
  if (!estado || !estado.pesquisas) return;
  const falta = i => (estado.pesquisasfalta && estado.pesquisasfalta[i]) || '';
  $('festa').textContent = (estado.festa ? 'Em festa: ' + estado.festa : 'Festa no dia 4 de cada estação.') + (estado.evento ? ' · Evento: ' + estado.evento.nome + ', ' + restaDoEvento(estado.evento) : ' · Eventos raros: lua de sangue, exército de goblins, chuva de lodo e dia de vento.');
  botoes($('pesquisas'), estado.pesquisas.map((p, i) => ({
    texto: p.nome + (p.pronta ? ' ✔' : estado.pesquisaAtual === i ? ' (' + estado.pesquisaRestam + ' dias)' : ' · ' + [p.tesouro && p.tesouro + ' tesouro', p.madeira && p.madeira + ' madeira', p.dias + ' dias'].filter(Boolean).join(', ') + (falta(i) ? ' · ' + falta(i) : '')),
    ativo: estado.pesquisaAtual === i, clique: () => { if (!p.pronta && !falta(i) && estado.pesquisaAtual < 0) enviar({cmd:'pesquisar', opcao:i}); } })));
  $('pesquisas').title = estado.pesquisas.map(p => p.nome + ': ' + p.efeito).join('\n');
}
// ---- guerras entre vizinhas e missões do mapa ----
function painelGuerra(){
  if (!estado || estado.guerra === undefined) return;
  let caixa = $('cx-guerra');
  if (!caixa){
    caixa = document.createElement('details');
    caixa.className = 'caixa'; caixa.id = 'cx-guerra'; caixa.open = true;
    caixa.innerHTML = '<summary>Guerras e missões</summary><div id="guerra-texto" style="font-size:12px;color:var(--apoio)"></div><div id="guerra-botoes"></div><div id="missao-texto" style="font-size:12px;color:var(--apoio);margin-top:6px"></div><div id="missao-botoes"></div>';
    $('cx-pesquisa').before(caixa);
  }
  const g = estado.guerra, m = estado.missao;
  $('guerra-texto').textContent = g ? `Guerra: ${g.a} contra ${g.b} (${g.restam} dias)${g.apoio ? ' · você apoia ' + g.apoio : ''}` : 'Sem guerra entre as vizinhas. (' + estado.guerrasVividas + ' já vividas)';
  botoes($('guerra-botoes'), g ? [{texto:'apaziguar · 200 comida', clique:() => enviar({cmd:'guerra', acao:'apaziguar'})},
    ...(g.apoio ? [] : [g.a, g.b].map(n => ({texto:'apoiar ' + n + ' · 150', clique:() => enviar({cmd:'guerra', acao:'apoiar', cidade:n})})))] : []);
  $('missao-texto').textContent = m ? `Missão: ${m.nome} (${m.x}, ${m.y})${m.enviada ? ' · grupo a caminho' : ''}` : 'Nenhuma missão no mapa. (' + estado.missoesCumpridas + ' cumpridas)';
  botoes($('missao-botoes'), m ? [...(m.enviada ? [] : [{texto:'enviar grupo', clique:() => enviar({cmd:'missao'})}]),
    {texto:'ver no mapa', clique:() => { if (andar !== 0) irPara(0, false); centro = {x:m.x + .5, y:m.y + .5}; }}] : []);
}
{ const painelPesquisaBase = painelPesquisa; painelPesquisa = function(){ painelPesquisaBase(); painelGuerra(); }; }
// ficha: família (cônjuge, mãe, pai, filhos, rival), acrescentada depois da ficha normal
{ const fichaBase = fichaDe; fichaDe = function(h, d){
  fichaBase(h, d);
  const p = h && h.parentes; if (!p) return;
  const itens = [p.conjuge && 'cônjuge: ' + p.conjuge, p.mae && 'mãe: ' + p.mae, p.pai && 'pai: ' + p.pai,
    p.filhos.length && 'filhos: ' + p.filhos.join(', '), p.rival && 'rival: ' + p.rival].filter(Boolean);
  if (itens.length) $('ficha').append(Object.assign(document.createElement('span'), {textContent: itens.join(' · ')}));
}; }
// "A história da vila": gráfico de linhas do resumo diário (gente, comida, madeira, tesouro)
let historiaDesenhada = '';
function painelHistoria(){
  if (!estado || !estado.historia) return;
  let caixa = $('cx-historia');
  if (!caixa){
    caixa = document.createElement('details');
    caixa.className = 'caixa'; caixa.id = 'cx-historia';
    caixa.innerHTML = '<summary>A história da vila</summary><canvas id="historia"></canvas><div id="historia-legenda" style="font-size:11px;color:var(--apoio)"></div>';
    $('cx-cronica').after(caixa);
  }
  const dias = estado.historia, dpr = devicePixelRatio || 1, tela = $('historia');
  const cw = Math.floor(tela.clientWidth);
  const chave = dias.length + ':' + (dias.length ? dias[dias.length - 1].join() : '') + ':' + cw + ':' + dpr;
  if (!caixa.open || !cw || chave === historiaDesenhada) return;
  historiaDesenhada = chave;
  const cores = ['#f2d675', '#6a9b5e', '#c98a4b', '#7fe0ff'], nomes = ['gente', 'comida', 'madeira', 'tesouro'];
  const W = cw, H = 110;
  tela.width = Math.round(W*dpr); tela.height = Math.round(H*dpr);
  const g = tela.getContext('2d'); g.setTransform(dpr, 0, 0, dpr, 0, 0);
  g.clearRect(0, 0, W, H);
  g.strokeStyle = '#4a4a52'; g.lineWidth = 1; g.strokeRect(.5, .5, W - 1, H - 1);
  if (dias.length < 2){
    g.fillStyle = '#9a9488'; g.font = '12px monospace'; g.textAlign = 'center';
    g.fillText('o gráfico aparece depois', W/2, H/2 - 6); g.fillText('de 2 dias de jogo', W/2, H/2 + 10);
    $('historia-legenda').textContent = ''; return;
  }
  nomes.forEach((_, k) => {
    const alto = Math.max(1, ...dias.map(r => r[k + 1]));
    g.strokeStyle = cores[k]; g.lineWidth = 1.5; g.beginPath();
    dias.forEach((r, i) => { const x = 3 + i * (W - 6) / (dias.length - 1), y = H - 4 - r[k + 1] / alto * (H - 8); i ? g.lineTo(x, y) : g.moveTo(x, y); });
    g.stroke();
  });
  const ultimo = dias[dias.length - 1];
  if (ultimo.length > 7 && dias.some(r => r[7] > 0)){ // humor médio (0 a 100, escala fixa)
    g.strokeStyle = '#e77fb0'; g.lineWidth = 1.5; g.setLineDash([4, 3]); g.beginPath();
    dias.forEach((r, i) => { const x = 3 + i * (W - 6) / (dias.length - 1), y = H - 4 - r[7] / 100 * (H - 8); i ? g.lineTo(x, y) : g.moveTo(x, y); });
    g.stroke(); g.setLineDash([]);
  }
  $('historia-legenda').replaceChildren(...nomes.map((n, k) => Object.assign(document.createElement('span'), {textContent: `${n} ${ultimo[k + 1]}  `, style: 'color:' + cores[k]})),
    ...(ultimo.length > 7 && ultimo[7] > 0 ? [Object.assign(document.createElement('span'), {textContent: `humor ${ultimo[7]}  `, style: 'color:#e77fb0'})] : []),
    Object.assign(document.createElement('div'), {textContent: `dias ${dias[0][0]} a ${ultimo[0]} (cada linha na própria escala)` + (ultimo.length > 6 ? ` · último dia: tesouro +${ultimo[5]} / −${ultimo[6]}` : '')}));
}
{ const painelPesquisaBase2 = painelPesquisa; painelPesquisa = function(){ painelPesquisaBase2(); painelHistoria(); }; }
// livros: página de história do herói na ficha e "Livros: N" no painel
{ const fichaLivro = fichaDe; fichaDe = function(h, d){
  fichaLivro(h, d);
  if (h && h.pagina) $('ficha').append(Object.assign(document.createElement('span'), {textContent: h.pagina, style: 'white-space:pre-line;font-size:12px'}));
}; }
{ const atualizarLivro = atualizar; atualizar = function(){
  atualizarLivro();
  const d = estado;
  if (d && d.livros > 0) $('numeros').innerHTML += ' · ' + comNumeros(['Livros: ' + d.livros + (d.prestigio ? ' (prestígio ' + d.prestigio + ')' : '')]);
}; }
// moral: rosto e cor do humor na ficha (e o que anda pesando) e a barra do humor da vila no topo
let moralGente = {}; // o quadro leve não leva o humor de cada um: vale o do último quadro completo
const rostoDoHumor = n => n >= 75 ? ['😄', '#6fd16f'] : n >= 60 ? ['🙂', '#a8d26a'] : n >= 40 ? ['😐', '#d9c85a'] : n >= 25 ? ['🙁', '#e0944a'] : ['😠', '#ff6b6b'];
{ const fichaMoral = fichaDe; fichaDe = function(h, d){
  fichaMoral(h, d);
  const m = h && moralGente[h.id]; if (!m) return;
  const [rosto, cor] = rostoDoHumor(m[0]);
  $('ficha').append(Object.assign(document.createElement('span'), {textContent: `${rosto} humor ${m[0]}/100 · pesando: ${m[1]}`, style: 'color:' + cor}));
}; }
{ const atualizarMoral = atualizar; atualizar = function(){
  if (estado && estado.moral && estado.moral.gente) moralGente = estado.moral.gente;
  atualizarMoral();
  const m = estado && estado.moral; if (!m) return;
  const [rosto, cor] = rostoDoHumor(m.vila), cheios = Math.round(m.vila / 10);
  const dica = (m.pesando && m.pesando.length ? 'pesando na vila: ' + m.pesando.join(', ') : 'humor médio da vila') + (m.ordem ? ' · ordem imposta' : '');
  $('numeros').insertAdjacentHTML('beforeend', ' · <span title="' + dica + '" style="color:' + cor + '">' + rosto + ' ânimo ' + '█'.repeat(cheios) + '░'.repeat(10 - cheios) + ' ' + m.vila + (m.raiva ? ' ‼ raiva' : '') + '</span>');
}; }
