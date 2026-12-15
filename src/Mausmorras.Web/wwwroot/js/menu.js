// Menu do botão direito (no celular, toque longo). Itens em grupos (Ordens, Informação, Construir, Câmera), com atalho à direita.
// Ordens que mudam o mundo vão ao servidor: ordem, grupoordem, expedicao, furia, construir, foco, oficio, conversar, lugar
// e as do módulo Simulacao/Comandos/Mundo.AcoesMenu.cs (praca, descansar, guardar, posto, demolir). O resto é só do navegador.
const CONSTRUCOES = {
  12:'Abriga moradores.', 21:'Dá comida à vila.', 22:'Defende a vila contra invasores.', 23:'Atira nos invasores que chegam perto.',
  24:'Cuida de quem está ferido.', 25:'Oficina de armas e armaduras.', 26:'Lugar de descanso e conversa.', 27:'Cura a vila com uma bênção (uma vez por dia).',
  36:'Lugar de treino e de combate.', 37:'Lugar de troca com mercadores.', 42:'Guarda livros e abre pesquisas.', 43:'Estátua que honra a vila.',
  44:'O castelo marca uma nova era da vila.', 45:'Casa mais forte, de pedra.', 46:'Mina de pedra e minérios.', 50:'Píer para pescar e atracar barcos.'
};
// só estas caem com "demolir" (o servidor confere de novo): casa, casa de pedra, lavoura e torre solta; e quanta madeira volta
const DEMOLIVEL = {12:'a casa', 45:'a casa de pedra', 21:'a lavoura', 23:'a torre'};
const PRECO_DEMOLIR = {12:15, 45:20, 21:10, 23:40};
const MENU_TROPAS = 5, PRECO_FURIA = 300, PRECO_BENCAO = 120;
let menuCtx = null, toqueLongo = null;
function fecharMenu(){ if (!menuCtx) return false; menuCtx.remove(); menuCtx = null; return true; }
const selecionados = () => grupo.size ? [...grupo] : seguido ? [seguido] : [];
function mandarSelecionados(x, y){
  if (grupo.size) enviar({cmd:'grupoordem', ids:[...grupo].join(','), x, y});
  else if (seguido) enviar({cmd:'ordem', id:seguido, x, y});
}
function guerreirasPerto(x, y, n){
  return estado.habitantes.filter(h => h.andar === andar && !h.crianca && h.oficio === 3 && !h.expedicao)
    .sort((a, b) => Math.hypot(a.x - x, a.y - y) - Math.hypot(b.x - x, b.y - y)).slice(0, n);
}
function irAteAqui(x, y){ seguido = null; centro = {x:x+.5, y:y+.5}; sujo = true; }
function marcarAqui(x, y){ marca = {andar, x, y, ate:Date.now() + 5000}; sujo = true; }
function copiarCoordenada(x, y){
  const t = x + ',' + y;
  if (navigator.clipboard && window.isSecureContext) navigator.clipboard.writeText(t).catch(() => {});
  else { const a = Object.assign(document.createElement('textarea'), {value:t}); document.body.append(a); a.select(); try { document.execCommand('copy'); } catch (e) {} a.remove(); }
  marcarAqui(x, y);
}
const perto2 = (p, x, y) => p.andar === andar && Math.abs(p.x - x) <= 2 && Math.abs(p.y - y) <= 2;
const pinoAqui = (x, y) => pinos.some(p => perto2(p, x, y));
function marcarNoMini(x, y){
  const i = pinos.findIndex(p => perto2(p, x, y));
  if (i >= 0) pinos.splice(i, 1); else { pinos.push({andar, x, y}); if (pinos.length > 8) pinos.shift(); }
  sujo = true;
}
function gentePerto(x, y, raio){
  return estado.habitantes.filter(h => h.andar === andar && Math.hypot(h.x - x, h.y - y) <= raio)
    .sort((a, b) => Math.hypot(a.x - x, a.y - y) - Math.hypot(b.x - x, b.y - y)).slice(0, 6);
}
// cada item: {texto, fazer, aviso (pede confirmação), desligado, dica, sub:[itens], ficha:[linhas], linha (só texto), cat (grupo), tecla (atalho)}
function itensDoMenu(alvo){
  const d = estado, x = alvo.x, y = alvo.y, itens = [];
  const quem = selecionados(), nomeGrupo = grupo.size ? `o grupo (${grupo.size})` : 'quem está selecionado';
  const guerreirasSel = quem.map(id => d.habitantes.find(h => h.id === id)).filter(h => h && h.oficio === 3 && !h.crianca && !h.expedicao);
  const cat = (nome, lista) => { for (const it of lista) if (it) itens.push({cat:nome, ...it}); };
  // sem ninguém selecionado o item nem aparece (não há quem mandar)
  const mandar = (texto, ax = x, ay = y) => quem.length ? {texto, tecla:'l', fazer:() => mandarSelecionados(ax, ay)} : null;
  const guardar = guerreirasSel.length ? {texto:`guardar aqui (${guerreirasSel.length === 1 ? guerreirasSel[0].nome : guerreirasSel.length + ' guerreiras'})`, tecla:'g',
    dica:'a guerreira fica de guarda neste ponto por um dia, sem montar grupo', fazer:() => guerreirasSel.forEach(h => enviar({cmd:'guardar', id:h.id, x, y}))} : null;
  const posto = andar === 0 ? {texto:'chamar guerreiras para vigiar aqui', tecla:'v', dica:'até 4 guerreiras livres vigiam este ponto por 3 dias',
    aviso:'Chamar as guerreiras livres mais perto para vigiar aqui por 3 dias?', fazer:() => enviar({cmd:'posto', x, y})} : null;
  const camera = [
    {texto:'centrar a câmera aqui', tecla:'c', fazer:() => irAteAqui(x, y)},
    {texto:'marcar ponto', tecla:'m', fazer:() => marcarAqui(x, y)},
    {texto:`copiar coordenada ${x},${y}`, tecla:'x', fazer:() => copiarCoordenada(x, y)},
    {texto:pinoAqui(x, y) ? 'tirar a marca do mini-mapa' : 'marcar no mini-mapa', tecla:'n', fazer:() => marcarNoMini(x, y)}];
  const monstro = d.monstros.find(m => noCorpo(m, x, y));
  const morador = d.habitantes.filter(h => h.andar === andar).map(h => [Math.hypot(h.x - x, (h.y - y) * PROPORCAO), h]).sort((a, b) => a[0] - b[0])[0];
  const v = celulas ? celulas[y * d.largura + x] : 255;
  const colheita = {texto:'priorizar colheita (foco da vila)', tecla:'p', desligado:d.foco === 1,
    dica:d.foco === 1 ? 'a vila já está em foco de colheita' : 'muda o foco da vila para colheita (mais lenhadores e coletores) e marca o ponto',
    fazer:() => { enviar({cmd:'foco', opcao:1}); marcarAqui(x, y); }};
  if (monstro){
    const [mx, my, esp, lado, vida] = monstro, nome = MONSTROS[esp] ? MONSTROS[esp][2] : 'monstro', l = lado || 1;
    const chefe = d.chefesVivos.find(c => c.andar === andar && c.x >= mx && c.x < mx + l && c.y >= my && c.y < my + l);
    const cx = mx + Math.floor(l / 2), cy = my + Math.floor(l / 2);
    const pct = chefe ? Math.round(100 * chefe.vida / chefe.vidaMaxima) : vida;
    const perto = guerreirasPerto(cx, cy, MENU_TROPAS);
    itens.push({linha:true, texto:`${chefe ? '★ ' + chefe.nome : nome} · vida ${pct}%`});
    cat('Ordens', [
      {texto:d.expedicaoTotal ? 'expedição já em marcha' : 'mandar a expedição (elite)', tecla:'e', desligado:!!d.expedicaoTotal, dica:'manda a elite descansada enfrentar os chefes deste lugar', fazer:() => enviar({cmd:'expedicao', andar})},
      {texto:`mandar as ${perto.length || MENU_TROPAS} guerreiras mais perto`, tecla:'t', desligado:!perto.length, dica:perto.length ? '' : 'nenhuma guerreira livre neste andar',
        fazer:() => enviar({cmd:'grupoordem', ids:perto.map(h => h.id).join(','), x:cx, y:cy})},
      mandar(`caçar: mandar ${nomeGrupo} até lá`, cx, cy),
      {texto:`fúria de batalha · ${PRECO_FURIA}`, tecla:'u', desligado:!d.expedicaoTotal || d.tesouro < PRECO_FURIA,
        dica:!d.expedicaoTotal ? 'só vale com a expedição em marcha' : d.tesouro < PRECO_FURIA ? 'falta tesouro' : 'cura a expedição e a deixa mais forte por um tempo',
        aviso:`Gastar ${PRECO_FURIA} de tesouro na fúria de batalha da expedição?`, fazer:() => enviar({cmd:'furia'})}]);
    cat('Informação', [{texto:'ver ficha e recompensa', tecla:'f', ficha:[chefe ? chefe.nome : nome, `vida ${chefe ? chefe.vida + '/' + chefe.vidaMaxima : vida + '%'}`, `tamanho ${l}x${l}`,
      chefe ? `recompensa: cerca de ${chefe.nome === 'Dragão' ? 2000 : 1500} de tesouro para a vila, e título para quem der o golpe final` : 'recompensa: experiência e carne para quem o derrubar',
      'fraqueza: nenhuma especial; quanto mais gente, mais rápido cai',
      d.expedicaoTotal ? `já tentando agora: ${d.expedicaoTotal} da expedição` : 'ninguém o enfrenta agora',
      d.memoria && d.memoria.length ? `heróis lembrados pela vila: ${d.memoria.length}` : '',
      `lugar ${x},${y}${andar ? ' (caverna ' + d.andares[andar].nome + ')' : ''}`, chefe && chefe.onde || '']}]);
    cat('Câmera', camera);
  } else if (morador && morador[0] * zoom < 18){
    const h = morador[1];
    itens.push({linha:true, texto:`${h.titulo ? '★ ' : ''}${h.nome} · ${h.crianca ? 'criança' : OFICIOS[h.oficio][0]}`});
    cat('Ordens', [
      {texto:'seguir (acompanhar)', tecla:'s', fazer:() => seguir(h.id, false)},
      {texto:grupo.has(h.id) ? 'tirar do grupo' : 'juntar ao grupo', tecla:'j', fazer:() => seguir(h.id, true)},
      ...(h.crianca ? [] : [
        {texto:'mudar ofício', tecla:'o', sub:OFICIOS.map((o, i) => ({texto:o[0] + (h.oficio === i ? ' (atual)' : ''), desligado:h.oficio === i, fazer:() => enviar({cmd:'oficio', id:h.id, oficio:i})}))},
        andar === 0 && !h.expedicao ? {texto:'chamar para a praça', tecla:'p', dica:'vai a pé até a praça, espera um pouco e volta ao trabalho', fazer:() => enviar({cmd:'praca', id:h.id})} : null,
        {texto:'mandar descansar', tecla:'d', dica:'vai para casa, come e descansa antes de voltar ao trabalho', fazer:() => enviar({cmd:'descansar', id:h.id})},
        h.oficio === 3 && !h.expedicao ? {texto:'guardar aqui (onde ela está)', tecla:'g', dica:'a guerreira fica de guarda neste ponto por um dia', fazer:() => enviar({cmd:'guardar', id:h.id, x:Math.round(h.x), y:Math.round(h.y)})} : null,
        {texto:'conversar', tecla:'v', fazer:() => enviar({cmd:'conversar', id:h.id})}]),
      quem.includes(h.id) ? null : mandar(`mandar ${nomeGrupo} para lá`, Math.round(h.x), Math.round(h.y))]);
    cat('Informação', [{texto:'ver ficha', tecla:'f', fazer:() => { seguir(h.id, false); if (!hud.painel){ hud.painel = true; arrumar(); } }}]);
    cat('Câmera', camera);
  } else if (v === 58){
    itens.push({linha:true, texto:'Fogo'});
    itens.push({linha:true, texto:'A vila foge e apaga sozinha; água e pedra seguram as chamas. Fique longe.'});
    cat('Ordens', [mandar(`mandar ${nomeGrupo} para lá`)]);
    cat('Câmera', camera);
  } else if (CONSTRUCOES[v] && andar === 0){
    itens.push({linha:true, texto:NOMES_DE_CELULA[v] || 'Construção'});
    itens.push({linha:true, texto:CONSTRUCOES[v]});
    const reforcada = (d.reforcadas || []).some(([rx, ry]) => rx === x && ry === y);
    cat('Ordens', [
      v === 23 ? {texto:reforcada ? 'torre já reforçada' : 'reforçar · 60 de madeira', tecla:'r', desligado:reforcada, fazer:() => enviar({cmd:'lugar', acao:'reforcar', x, y})} : null,
      v === 27 ? {texto:`abençoar · ${PRECO_BENCAO} de tesouro`, tecla:'b', desligado:!d.bencaoPronta || d.tesouro < PRECO_BENCAO, dica:!d.bencaoPronta ? 'já abençoou hoje' : d.tesouro < PRECO_BENCAO ? 'falta tesouro' : '',
        aviso:`Gastar ${PRECO_BENCAO} de tesouro na bênção do templo?`, fazer:() => enviar({cmd:'lugar', acao:'bencao', x, y})} : null,
      v === 21 ? colheita : null,
      mandar(`mandar ${nomeGrupo} para lá`),
      posto,
      DEMOLIVEL[v] ? {texto:`demolir · devolve ${PRECO_DEMOLIR[v]} de madeira`, tecla:'d', dica:'só casas, lavouras e torres soltas; castelo, muralha e prédios únicos nunca',
        aviso:`Demolir ${DEMOLIVEL[v]}? Devolve ${PRECO_DEMOLIR[v]} de madeira; o resto se perde.`, fazer:() => enviar({cmd:'demolir', x, y})} : null]);
    const gente = gentePerto(x, y, 8);
    cat('Informação', [{texto:'ver quem está por perto', tecla:'q', ficha:gente.length ? gente.map(h => `${h.nome} · ${h.crianca ? 'criança' : OFICIOS[h.oficio][0]} · ${h.acao}`) : ['ninguém por perto agora']}]);
    cat('Câmera', camera);
  } else {
    const nome = v === 255 ? 'Inexplorado' : NOMES_DE_CELULA[v] || 'Chão';
    itens.push({linha:true, texto:`${nome} (${x},${y})`});
    cat('Ordens', [mandar(`mandar ${nomeGrupo} para lá`), guardar, posto]);
    if (andar === 0){
      const obras = MODOS.filter(([, m]) => LOTES[m]);
      cat('Construir', [
        {texto:'construir aqui', tecla:'b', sub:obras.map(([rotulo, m]) => {
          const caro = ['biblioteca', 'estatua', 'castelo'].includes(m);
          return {texto:rotulo, aviso:caro ? `Construir ${rotulo.split(' · ')[0].toLowerCase()} aqui? Gasta tesouro e madeira.` : null, fazer:() => enviar({cmd:'construir', tipo:m, x, y})};
        })},
        v === 13 || v === 18 ? colheita : null,
        d.focos ? {texto:'foco da vila', tecla:'o', sub:d.focos.map((nome, i) => ({texto:nome + (d.foco === i ? ' (atual)' : ''), desligado:d.foco === i, fazer:() => enviar({cmd:'foco', opcao:i})}))} : null]);
    }
    cat('Câmera', camera);
  }
  return itens;
}
function abrirMenu(clientX, clientY){
  fecharMenu();
  if (!estado || !celulas) return;
  const alvo = celulaSob(clientX, clientY);
  if (alvo.x < 0 || alvo.y < 0 || alvo.x >= estado.largura || alvo.y >= estado.altura) return;
  fecharLugar();
  const caixa = document.createElement('div');
  caixa.id = 'menu-ctx'; caixa.setAttribute('role', 'menu');
  caixa.teclas = new Map();
  const posicionar = () => {
    const r = caixa.getBoundingClientRect();
    caixa.style.left = Math.max(4, Math.min(clientX, innerWidth - r.width - 4)) + 'px';
    caixa.style.top = Math.max(4, Math.min(clientY, innerHeight - r.height - 4)) + 'px';
  };
  const montar = (itens, voltar) => {
    caixa.replaceChildren();
    caixa.teclas.clear();
    if (voltar) caixa.append(Object.assign(document.createElement('button'), {textContent:'‹ voltar', onclick:voltar}));
    let grupoAtual = null;
    for (const it of itens){
      if (it.linha){ caixa.append(Object.assign(document.createElement('div'), {textContent:it.texto, className:'linha'})); continue; }
      if (it.cat && it.cat !== grupoAtual){ grupoAtual = it.cat; caixa.append(Object.assign(document.createElement('div'), {textContent:it.cat, className:'sep'})); }
      const b = document.createElement('button');
      b.append(Object.assign(document.createElement('span'), {textContent:it.texto + (it.sub || it.ficha ? ' ›' : '')}));
      if (it.tecla && !voltar) b.append(Object.assign(document.createElement('kbd'), {textContent:it.tecla.toUpperCase()}));
      b.title = it.dica || ''; b.disabled = !!it.desligado;
      b.setAttribute('role', 'menuitem');
      b.onclick = () => {
        if (it.sub) return montar(it.sub, () => montar(itens));
        if (it.ficha) return montar(it.ficha.filter(Boolean).map(t => ({linha:true, texto:t})), () => montar(itens));
        if (it.aviso && !confirm(it.aviso)) return;
        fecharMenu();
        it.fazer();
        if (estado) atualizar();
      };
      if (it.tecla && !voltar && !it.desligado) caixa.teclas.set(it.tecla, b);
      caixa.append(b);
    }
    posicionar();
  };
  document.body.append(caixa);
  menuCtx = caixa;
  montar(itensDoMenu(alvo));
  cursor = alvo; sujo = true;
}
// botão direito: não pode virar o clique esquerdo (seleção) nem arrastar a câmera
for (const tipo of ['pointerdown', 'pointerup', 'pointermove'])
  tela.addEventListener(tipo, e => { if (e.button === 2 || tipo === 'pointermove' && e.buttons === 2) e.stopImmediatePropagation(); }, true);
tela.addEventListener('contextmenu', e => { e.preventDefault(); abrirMenu(e.clientX, e.clientY); });
// celular: toque longo parado (um dedo, sem mover) abre o mesmo menu
tela.addEventListener('pointerdown', e => {
  clearTimeout(toqueLongo);
  if (e.pointerType !== 'touch' || !e.isPrimary || modo === 'grupo') return;
  const x = e.clientX, y = e.clientY;
  toqueLongo = setTimeout(() => {
    if (dedos.size !== 1 || arrastou > 8) return;
    arrastou = 99; // o soltar do dedo não vira clique
    abrirMenu(x, y);
  }, 550);
});
for (const tipo of ['pointerup', 'pointercancel', 'pointermove'])
  tela.addEventListener(tipo, () => { if (tipo !== 'pointermove' || arrastou > 8) clearTimeout(toqueLongo); });
// fecha com clique fora, rolagem, zoom ou Esc (o Esc que fecha o menu não solta o grupo)
document.addEventListener('pointerdown', e => { if (menuCtx && !menuCtx.contains(e.target)) fecharMenu(); }, true);
addEventListener('wheel', e => { if (menuCtx && !menuCtx.contains(e.target)) fecharMenu(); }, {passive:true, capture:true});
addEventListener('resize', fecharMenu);
addEventListener('blur', fecharMenu);
document.addEventListener('keydown', e => {
  if (!menuCtx) return;
  if (e.key === 'Escape' && fecharMenu()){ e.stopImmediatePropagation(); e.preventDefault(); return; }
  // atalho do item (só no menu aberto; vale antes das teclas do jogo: F ficha, S seguir, C centrar, M marcar...)
  if (e.ctrlKey || e.metaKey || e.altKey || e.key.length !== 1) return;
  const b = menuCtx.teclas.get(e.key.toLowerCase());
  if (b){ e.stopImmediatePropagation(); e.preventDefault(); b.click(); }
}, true);
