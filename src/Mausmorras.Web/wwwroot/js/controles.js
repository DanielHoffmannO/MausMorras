function irPeloMini(e){
  const r = mini.getBoundingClientRect();
  seguido = null;
  centro = {x: (e.clientX - r.left)/r.width*estado.largura, y: (e.clientY - r.top)/r.height*estado.altura};
  sujo = true;
}
mini.onpointerdown = e => { mini.setPointerCapture(e.pointerId); irPeloMini(e); };
mini.onpointermove = e => { if (e.buttons) irPeloMini(e); };
// mini-mapa no desktop: arraste a alça para outro canto, − e + mudam o tamanho, ✕ esconde (o botão "mini-mapa" volta); tudo fica lembrado
const CANTOS = ['te', 'td', 'be', 'bd'], TAMANHOS = [120, 180, 260];
function arrumarMini(){
  if (!CANTOS.includes(hud.miniCanto)) hud.miniCanto = 'td';
  hud.miniTam = Math.max(0, Math.min(2, hud.miniTam | 0));
  CANTOS.forEach(c => minicx.classList.toggle('c-' + c, c === hud.miniCanto));
  minicx.style.setProperty('--larg', TAMANHOS[hud.miniTam] + 'px');
  sujo = true;
}
arrumarMini();
function esconderMini(){ mostrarMini = hud.mini = false; hud.miniEscolhido = true; lembrar(); sujo = true; }
$('mini-fechar').onclick = esconderMini;
$('mini-menos').onclick = () => { hud.miniTam--; lembrar(); arrumarMini(); };
$('mini-mais').onclick = () => { hud.miniTam++; lembrar(); arrumarMini(); };
$('mini-alca').onpointerdown = e => { e.preventDefault(); $('mini-alca').setPointerCapture(e.pointerId); $('mini-alca').dataset.arrasta = 1; };
$('mini-alca').onpointermove = e => {
  if (!$('mini-alca').dataset.arrasta) return;
  const r = $('palco').getBoundingClientRect();
  hud.miniCanto = (e.clientY - r.top < r.height/2 ? 't' : 'b') + (e.clientX - r.left < r.width/2 ? 'e' : 'd');
  arrumarMini();
};
$('mini-alca').onpointerup = $('mini-alca').onpointercancel = () => { delete $('mini-alca').dataset.arrasta; lembrar(); };
$('alternar').onclick = () => { mostrarMini = hud.mini = !mostrarMini; hud.miniEscolhido = true; lembrar(); sujo = true; };
function arrumar(){
  document.body.classList.toggle('sem-painel', !hud.painel);
  document.body.classList.toggle('legenda-aberta', !$('legenda').hidden);
  $('detalhes').hidden = !hud.mais;
  $('b-mais').className = hud.mais ? 'ativo' : '';
  $('b-legenda').className = $('legenda').hidden ? '' : 'ativo';
  sujo = true;
  if (estado) atualizar();
}
$('b-menu').onclick = () => { document.body.classList.toggle('menu-aberto'); };
$('menu-extra').addEventListener('click', () => document.body.classList.remove('menu-aberto'));
$('x-ficha').onclick = () => $('b-soltar').onclick();
$('b-mais').onclick = () => { hud.mais = !hud.mais; lembrar(); arrumar(); };
$('b-painel').onclick = () => { hud.painel = !hud.painel; lembrar(); arrumar(); };
$('aba').onclick = $('fechar').onclick = $('b-painel').onclick;
$('legenda').onclick = () => $('b-legenda').onclick();
$('b-legenda').onclick = () => { $('legenda').hidden = !$('legenda').hidden; arrumar(); };
// a legenda é montada no servidor juntando wwwroot/legenda/*.html (um arquivo por assunto)
fetch('legenda.html').then(r => r.ok ? r.text() : '').then(h => { $('legenda').innerHTML = h; }).catch(() => {});
$('b-centro').onclick = () => { if (!estado || !estado.chegada) return; seguido = null; centro = {x:estado.chegada[0]+.5, y:estado.chegada[1]+.5}; sujo = true; if (andar) irPara(0, true); };
const PASSOS = {ArrowLeft:[-1,0], ArrowRight:[1,0], ArrowUp:[0,-1], ArrowDown:[0,1], a:[-1,0], d:[1,0], w:[0,-1], s:[0,1]};
document.onkeydown = e => {
  if (e.ctrlKey || e.metaKey || e.altKey || !estado) return;
  const tecla = e.key.length === 1 ? e.key.toLowerCase() : e.key;
  if (PASSOS[tecla]){ const [dx, dy] = PASSOS[tecla]; seguido = null; centro.x += dx*8/Math.max(1, zoom/10); centro.y += dy*5/Math.max(1, zoom/10); sujo = true; }
  else if (tecla === ' ') enviar({velocidade: estado.velocidade ? 0 : 1});
  else if (tecla === '1' || tecla === '2' || tecla === '3') enviar({velocidade: [1, 3, 10][+tecla - 1]});
  else if (tecla === '+' || tecla === '=') aproximar(1.25, innerWidth/2, innerHeight/2);
  else if (tecla === '-') aproximar(1/1.25, innerWidth/2, innerHeight/2);
  else if (tecla === 'm') $('alternar').onclick();
  else if (tecla === 'p') $('b-painel').onclick();
  else if (tecla === 'c') $('b-centro').onclick();
  else if (tecla === 'g'){ modo = modo === 'grupo' ? 'selecionar' : 'grupo'; sujo = true; atualizar(); }
  else if (tecla === '?' || tecla === 'h') $('b-legenda').onclick();
  else if (tecla === 'Escape'){ seguido = null; grupo.clear(); modo = 'selecionar'; confirmar = null; arrumar(); }
  else return;
  e.preventDefault();
};
$('b-soltar').onclick = () => { seguido = null; grupo.clear(); sujo = true; arrumar(); };
for (const nome of ['ferramentas','cronica','chefes','cidades','herois','gente']){
  const caixa = $('cx-' + nome);
  caixa.open = hud[nome];
  caixa.ontoggle = () => {
    hud[nome] = caixa.open; lembrar();
    // fechar as ferramentas não pode deixar um modo de construção ligado sem aviso
    if (nome === 'ferramentas' && !caixa.open) modo = 'selecionar';
    arrumar();
  };
}
arrumar();
const dedos = new Map(); let arrastou = 0, confirmar = null;
function aproximar(f, x, y){
  const r = tela.getBoundingClientRect(), dx = x - r.left - r.width/2, dy = y - r.top - r.height/2;
  const novo = Math.max(3, Math.min(30, zoom*f));
  centro.x += dx/zoom - dx/novo; centro.y += (dy/zoom - dy/novo)/PROPORCAO; zoom = novo; sujo = true;
}
$('z-mais').onclick = () => aproximar(1.3, innerWidth/2, innerHeight/2);
$('z-menos').onclick = () => aproximar(1/1.3, innerWidth/2, innerHeight/2);
tela.onwheel = e => { e.preventDefault(); aproximar(e.deltaY < 0 ? 1.15 : 1/1.15, e.clientX, e.clientY); };
const caixaDoGrupo = Object.assign(document.createElement('div'), {style:'position:fixed;border:1px dashed #f2d675;background:rgba(242,214,117,.12);pointer-events:none;display:none;z-index:4'});
document.body.append(caixaDoGrupo);
let inicioDaCaixa = null;
tela.onpointerdown = e => { tela.setPointerCapture(e.pointerId); dedos.set(e.pointerId, e); if (dedos.size === 1){ arrastou = 0; inicioDaCaixa = modo === 'grupo' ? {x:e.clientX, y:e.clientY} : null; } else inicioDaCaixa = null; };
tela.onpointermove = e => {
  cursor = celulaSob(e.clientX, e.clientY);
  $('cursor').textContent = descreverCursor();
  if (LOTES[modo] || modo === 'ordenar') sujo = true;
  const antes = dedos.get(e.pointerId); if (!antes) return;
  const outro = [...dedos.values()].find(d => d.pointerId !== e.pointerId);
  const dx = e.clientX - antes.clientX, dy = e.clientY - antes.clientY;
  arrastou += Math.abs(dx) + Math.abs(dy);
  if (outro){ const a = Math.hypot(antes.clientX-outro.clientX, antes.clientY-outro.clientY), b = Math.hypot(e.clientX-outro.clientX, e.clientY-outro.clientY); if (a) aproximar(b/a, (e.clientX+outro.clientX)/2, (e.clientY+outro.clientY)/2); }
  else if (inicioDaCaixa){
    const a = inicioDaCaixa;
    Object.assign(caixaDoGrupo.style, {display:'block', left:Math.min(a.x, e.clientX)+'px', top:Math.min(a.y, e.clientY)+'px', width:Math.abs(e.clientX-a.x)+'px', height:Math.abs(e.clientY-a.y)+'px'});
  }
  else if (arrastou > 4){ if (modo === 'selecionar') seguido = null; centro.x -= dx/zoom; centro.y -= dy/(zoom*PROPORCAO); sujo = true; }
  dedos.set(e.pointerId, e);
};
tela.onpointerup = tela.onpointercancel = e => {
  dedos.delete(e.pointerId);
  caixaDoGrupo.style.display = 'none';
  if (inicioDaCaixa && arrastou > 4 && estado && e.type === 'pointerup'){
    const a = celulaSob(inicioDaCaixa.x, inicioDaCaixa.y), b = celulaSob(e.clientX, e.clientY);
    const [x0, x1] = [Math.min(a.x, b.x), Math.max(a.x, b.x)], [y0, y1] = [Math.min(a.y, b.y), Math.max(a.y, b.y)];
    if (!e.shiftKey) grupo.clear();
    estado.habitantes.forEach(g => { if (g.andar === andar && !g.crianca && g.x >= x0 && g.x <= x1 && g.y >= y0 && g.y <= y1) grupo.add(g.id); });
    seguido = null; inicioDaCaixa = null; sujo = true; atualizar();
    return;
  }
  inicioDaCaixa = null;
  if (arrastou > 4 || !estado || e.type !== 'pointerup') return;
  const alvo = celulaSob(e.clientX, e.clientY);
  if (modo === 'ordenar'){
    if (grupo.size) enviar({cmd:'grupoordem', ids:[...grupo].join(','), x:alvo.x, y:alvo.y});
    else if (seguido) enviar({cmd:'ordem', id:seguido, x:alvo.x, y:alvo.y});
    return;
  }
  if (LOTES[modo]) {
    if (andar !== 0) return;
    // no toque, o primeiro toque só mostra onde vai ser e o segundo, no mesmo lugar, constrói
    if (e.pointerType === 'touch' && !(confirmar && confirmar.x === alvo.x && confirmar.y === alvo.y)){
      confirmar = alvo; cursor = alvo; sujo = true;
      $('cursor').textContent = 'toque de novo aqui para construir';
      return;
    }
    confirmar = null;
    enviar({cmd:'construir', tipo:modo, x:alvo.x, y:alvo.y});
    return;
  }
  const x = alvo.x + .5, y = alvo.y + .5;
  const perto = estado.habitantes.filter(h => h.andar === andar).map(h => [Math.hypot(h.x+.5-x, (h.y+.5-y)*PROPORCAO), h.id]).sort((a,b) => a[0]-b[0])[0];
  if (perto && perto[0]*zoom < 18){ fecharLugar(); seguir(perto[1], e.shiftKey || modo === 'grupo'); }
  else if (modo === 'selecionar') abrirLugar(alvo);
};
const ceu = $('clima'), pincel = ceu.getContext('2d'), gotas = Array.from({length:160}, () => ({x:Math.random(), y:Math.random(), v:.4 + Math.random()*.6}));
