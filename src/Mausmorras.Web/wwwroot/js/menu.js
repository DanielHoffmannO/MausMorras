// Menu do botão direito (no celular, toque longo). Só usa as ordens que o painel lateral já manda ao servidor
// (ordem, grupoordem, expedicao, furia, construir, foco, oficio, conversar, lugar). Nada aqui muda a simulação.
const CONSTRUCOES = {
  12:'Abriga moradores.', 21:'Dá comida à vila.', 22:'Defende a vila contra invasores.', 23:'Atira nos invasores que chegam perto.',
  24:'Cuida de quem está ferido.', 25:'Oficina de armas e armaduras.', 26:'Lugar de descanso e conversa.', 27:'Cura a vila com uma bênção (uma vez por dia).',
  36:'Lugar de treino e de combate.', 37:'Lugar de troca com mercadores.', 42:'Guarda livros e abre pesquisas.', 43:'Estátua que honra a vila.',
  44:'O castelo marca uma nova era da vila.', 45:'Casa mais forte, de pedra.', 46:'Mina de pedra e minérios.', 50:'Píer para pescar e atracar barcos.'
};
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
// cada item: {texto, fazer, aviso (pede confirmação), desligado, dica, sub:[itens], ficha:[linhas], linha (só texto)}
function itensDoMenu(alvo){
  const d = estado, x = alvo.x, y = alvo.y, itens = [];
  const quem = selecionados(), nomeGrupo = grupo.size ? `o grupo (${grupo.size})` : 'quem está selecionado';
  const mandar = (texto, ax = x, ay = y) => ({texto, desligado:!quem.length, dica:quem.length ? '' : 'selecione alguém antes (clique num morador ou use o modo Grupo)', fazer:() => mandarSelecionados(ax, ay)});
  const camera = [{texto:'centrar a câmera aqui', fazer:() => irAteAqui(x, y)}, {texto:'marcar ponto', fazer:() => marcarAqui(x, y)}];
  const monstro = d.monstros.find(m => noCorpo(m, x, y));
  const morador = d.habitantes.filter(h => h.andar === andar).map(h => [Math.hypot(h.x - x, (h.y - y) * PROPORCAO), h]).sort((a, b) => a[0] - b[0])[0];
  const v = celulas ? celulas[y * d.largura + x] : 255;
  if (monstro){
    const [mx, my, esp, lado, vida] = monstro, nome = MONSTROS[esp] ? MONSTROS[esp][2] : 'monstro', l = lado || 1;
    const chefe = d.chefesVivos.find(c => c.andar === andar && c.x >= mx && c.x < mx + l && c.y >= my && c.y < my + l);
    const cx = mx + Math.floor(l / 2), cy = my + Math.floor(l / 2);
    const pct = chefe ? Math.round(100 * chefe.vida / chefe.vidaMaxima) : vida;
    itens.push({linha:true, texto:`${chefe ? '★ ' + chefe.nome : nome} · vida ${pct}%`});
    itens.push({texto:d.expedicaoTotal ? 'expedição já em marcha' : 'mandar a expedição (elite)', desligado:!!d.expedicaoTotal, dica:'manda a elite descansada enfrentar os chefes deste lugar', fazer:() => enviar({cmd:'expedicao', andar})});
    itens.push(mandar(`mandar ${nomeGrupo} até lá`, cx, cy));
    const perto = guerreirasPerto(cx, cy, MENU_TROPAS);
    itens.push({texto:`mandar as ${perto.length || MENU_TROPAS} guerreiras mais perto`, desligado:!perto.length, dica:perto.length ? '' : 'nenhuma guerreira livre neste andar',
      fazer:() => enviar({cmd:'grupoordem', ids:perto.map(h => h.id).join(','), x:cx, y:cy})});
    itens.push({texto:'caçar com o selecionado', desligado:!quem.length, dica:'o selecionado vai atrás dele e luta', fazer:() => mandarSelecionados(cx, cy)});
    itens.push({texto:`fúria de batalha · ${PRECO_FURIA}`, desligado:!d.expedicaoTotal || d.tesouro < PRECO_FURIA,
      dica:!d.expedicaoTotal ? 'só vale com a expedição em marcha' : d.tesouro < PRECO_FURIA ? 'falta tesouro' : 'cura a expedição e a deixa mais forte por um tempo',
      aviso:`Gastar ${PRECO_FURIA} de tesouro na fúria de batalha da expedição?`, fazer:() => enviar({cmd:'furia'})});
    itens.push({texto:'ver ficha', ficha:[chefe ? chefe.nome : nome, `vida ${chefe ? chefe.vida + '/' + chefe.vidaMaxima : vida + '%'}`, `tamanho ${l}x${l}`, `lugar ${x},${y}${andar ? ' (caverna ' + d.andares[andar].nome + ')' : ''}`, chefe && chefe.onde || '']});
  } else if (morador && morador[0] * zoom < 18){
    const h = morador[1];
    itens.push({linha:true, texto:`${h.titulo ? '★ ' : ''}${h.nome} · ${h.crianca ? 'criança' : OFICIOS[h.oficio][0]}`});
    itens.push({texto:'seguir (acompanhar)', fazer:() => seguir(h.id, false)});
    itens.push({texto:grupo.has(h.id) ? 'tirar do grupo' : 'juntar ao grupo', fazer:() => seguir(h.id, true)});
    if (!h.crianca){
      itens.push({texto:'mudar ofício', sub:OFICIOS.map((o, i) => ({texto:o[0] + (h.oficio === i ? ' (atual)' : ''), desligado:h.oficio === i, fazer:() => enviar({cmd:'oficio', id:h.id, oficio:i})}))});
      itens.push({texto:'conversar', fazer:() => enviar({cmd:'conversar', id:h.id})});
    }
    itens.push(mandar(`mandar ${nomeGrupo} para lá`, h.x, h.y));
    itens.push({texto:'ver ficha', fazer:() => { seguir(h.id, false); if (!hud.painel){ hud.painel = true; arrumar(); } }});
  } else if (v === 58){
    itens.push({linha:true, texto:'Fogo'});
    itens.push({texto:'apagar (ainda sem ordem para isso)', desligado:true, dica:'a vila apaga o fogo sozinha; não há ordem do jogador'});
    itens.push(...camera);
  } else if (CONSTRUCOES[v] && andar === 0){
    itens.push({linha:true, texto:NOMES_DE_CELULA[v] || 'Construção'});
    itens.push({linha:true, texto:CONSTRUCOES[v]});
    const reforcada = (d.reforcadas || []).some(([rx, ry]) => rx === x && ry === y);
    if (v === 23) itens.push({texto:reforcada ? 'torre já reforçada' : 'reforçar · 60 de madeira', desligado:reforcada, fazer:() => enviar({cmd:'lugar', acao:'reforcar', x, y})});
    if (v === 27) itens.push({texto:`abençoar · ${PRECO_BENCAO} de tesouro`, desligado:!d.bencaoPronta || d.tesouro < PRECO_BENCAO, dica:!d.bencaoPronta ? 'já abençoou hoje' : d.tesouro < PRECO_BENCAO ? 'falta tesouro' : '',
      aviso:`Gastar ${PRECO_BENCAO} de tesouro na bênção do templo?`, fazer:() => enviar({cmd:'lugar', acao:'bencao', x, y})});
    itens.push(mandar(`mandar ${nomeGrupo} para lá`));
    itens.push(...camera);
  } else {
    const nome = v === 255 ? 'Inexplorado' : NOMES_DE_CELULA[v] || 'Chão';
    itens.push({linha:true, texto:`${nome} (${x},${y})`});
    itens.push(mandar(`mandar ${nomeGrupo} para lá`));
    if (andar === 0){
      const obras = MODOS.filter(([, m]) => LOTES[m]);
      itens.push({texto:'construir aqui', sub:obras.map(([rotulo, m]) => {
        const caro = ['biblioteca', 'estatua', 'castelo'].includes(m);
        return {texto:rotulo, aviso:caro ? `Construir ${rotulo.split(' · ')[0].toLowerCase()} aqui? Gasta tesouro e madeira.` : null, fazer:() => enviar({cmd:'construir', tipo:m, x, y})};
      })});
      if (d.focos) itens.push({texto:'foco da vila', sub:d.focos.map((nome, i) => ({texto:nome + (d.foco === i ? ' (atual)' : ''), desligado:d.foco === i, fazer:() => enviar({cmd:'foco', opcao:i})}))});
    }
    itens.push(...camera);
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
  const posicionar = () => {
    const r = caixa.getBoundingClientRect();
    caixa.style.left = Math.max(4, Math.min(clientX, innerWidth - r.width - 4)) + 'px';
    caixa.style.top = Math.max(4, Math.min(clientY, innerHeight - r.height - 4)) + 'px';
  };
  const montar = (itens, voltar) => {
    caixa.replaceChildren();
    if (voltar) caixa.append(Object.assign(document.createElement('button'), {textContent:'‹ voltar', onclick:voltar}));
    for (const it of itens){
      if (it.linha){ caixa.append(Object.assign(document.createElement('div'), {textContent:it.texto, className:'linha'})); continue; }
      const b = Object.assign(document.createElement('button'), {textContent:it.texto + (it.sub || it.ficha ? ' ›' : ''), title:it.dica || '', disabled:!!it.desligado});
      b.setAttribute('role', 'menuitem');
      b.onclick = () => {
        if (it.sub) return montar(it.sub, () => montar(itens));
        if (it.ficha) return montar(it.ficha.filter(Boolean).map(t => ({linha:true, texto:t})), () => montar(itens));
        if (it.aviso && !confirm(it.aviso)) return;
        fecharMenu();
        it.fazer();
        if (estado) atualizar();
      };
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
document.addEventListener('keydown', e => { if (e.key === 'Escape' && fecharMenu()){ e.stopImmediatePropagation(); e.preventDefault(); } }, true);
