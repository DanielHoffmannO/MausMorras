function enviar(o){ if (ws && ws.readyState === 1) ws.send(JSON.stringify(o)); }
let religar = null;
function conectar(){
  // aba escondida não conta como plateia: o mundo só anda com a tela à vista
  clearTimeout(religar);
  if (document.hidden || ws && ws.readyState <= 1) return;
  ws = new WebSocket((location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws');
  ws.onopen = () => enviar({andar});
  ws.onmessage = e => { const d = JSON.parse(e.data); if (d.andar !== andar) return;
    // quadro leve: só posições; o resto da pessoa vem do último quadro completo
    if (!d.completo && estado){ const antes = new Map(estado.habitantes.map(g => [g.id, g])); d.habitantes = d.habitantes.map(([id, oficio, bits, andar, x, y]) => Object.assign({nome:'…', idade:0, nivel:1, titulo:null, chefes:0, vida:1, vidaMaxima:1, arma:0, armadura:0, fome:0, acao:''}, antes.get(id), {id, oficio, crianca:!!(bits & 1), expedicao:!!(bits & 2), andar, x, y})); }
    if (d.extras) Object.assign(d, d.extras); // campos dos módulos (Quadro/Quadro.Assunto.cs) viram estado.<nome>
    estado = d;
    if (d.mudancas && celulas){ for (let i = 0; i < d.mudancas.length; i += 2) celulas[d.mudancas[i]] = d.mudancas[i+1]; if (mostrarMini && mapaRemendos) mapaRemendos = mapaRemendos.concat(d.mudancas); else if (mostrarMini) mapaRemendos = d.mudancas; else mapaNovo = true; }
    if (d.mapa) { const bin = atob(d.mapa), n = bin.length; if (!celulas || celulas.length !== n) celulas = new Uint8Array(n); for (let i = 0; i < n; i++) celulas[i] = bin.charCodeAt(i); mapaNovo = true; } if ((recentrar || !(centro.x >= 0 && centro.x <= d.largura && centro.y >= 0 && centro.y <= d.altura)) && d.chegada){ centro = {x:d.chegada[0]+.5, y:d.chegada[1]+.5}; recentrar = false; }
    atualizar(); sujo = true; };
  ws.onclose = e => {
    if (e.target !== ws) return;
    $('numeros').textContent = document.hidden ? 'pausado' : 'desconectado, tentando de novo…';
    religar = setTimeout(conectar, 2000);
  };
}
document.onvisibilitychange = () => { if (document.hidden) ws?.close(); else conectar(); };
function irPara(n, recentralizar = true){ if (n === andar) return; andar = n; celulas = null; sujo = true; recentrar = recentralizar; enviar({andar}); }
function seguir(id, somar){
  if (somar){ if (grupo.has(id)) grupo.delete(id); else grupo.add(id); sujo = true; atualizar(); return; }
  grupo.clear();
  seguido = id;
  if (estreito() && hud.painel){ hud.painel = false; arrumar(); }
  const h = estado.habitantes.find(h => h.id === id);
  if (h){ irPara(h.andar, false); centro = {x:h.x+.5, y:h.y+.5}; zoom = Math.max(zoom, 11); }
  atualizar();
}
