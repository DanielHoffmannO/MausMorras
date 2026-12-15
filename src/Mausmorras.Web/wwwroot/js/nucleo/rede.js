function enviar(o){ if (ws && ws.readyState === 1) ws.send(JSON.stringify(o)); }
let religar = null, fila = Promise.resolve();
// um mapa por andar já visto nesta conexão ({celulas, epoca, versao}): voltar a um andar não pede o mapa de novo, só o que mudou
const mapas = new Map();
function guardarMapa(n, bytes, epoca, versao){
  const m = {celulas: bytes, epoca, versao};
  mapas.set(n, m);
  // o mapa do andar atual só entra em uso junto com o primeiro quadro desse andar (as medidas do quadro e do mapa precisam combinar)
  if (n === andar && estado && estado.andar === andar){ celulas = bytes; mapaNovo = true; mapaRemendos = null; sujo = true; }
}
async function descomprimir(dados){
  const fluxo = new Blob([dados]).stream().pipeThrough(new DecompressionStream('deflate'));
  return new Uint8Array(await new Response(fluxo).arrayBuffer());
}
async function tratar(dados){
  if (typeof dados !== 'string'){ // mapa inteiro comprimido: andar, época, versão (inteiros de 4 bytes) e as células
    const v = new DataView(dados);
    guardarMapa(v.getInt32(0, true), await descomprimir(dados.slice(12)), v.getInt32(4, true), v.getInt32(8, true));
    return;
  }
  const d = JSON.parse(dados);
  // o mapa do andar de que a mensagem fala é atualizado mesmo que a pessoa já tenha trocado de andar (o servidor já contou como entregue)
  const guardado = mapas.get(d.andar);
  if (d.mapa){ const bin = atob(d.mapa), n = bin.length, c = new Uint8Array(n); for (let i = 0; i < n; i++) c[i] = bin.charCodeAt(i); guardarMapa(d.andar, c, d.versaoMapa[0], d.versaoMapa[1]); }
  else if (d.mudancas && guardado){
    for (let i = 0; i < d.mudancas.length; i += 2) guardado.celulas[d.mudancas[i]] = d.mudancas[i+1];
    if (d.versaoMapa){ guardado.epoca = d.versaoMapa[0]; guardado.versao = d.versaoMapa[1]; }
    if (d.andar === andar && d.mudancas.length){ if (mostrarMini && mapaRemendos) mapaRemendos = mapaRemendos.concat(d.mudancas); else if (mostrarMini) mapaRemendos = d.mudancas; else mapaNovo = true; }
  }
  if (d.andar !== andar) return;
  // quadro leve: só posições; o resto da pessoa vem do último quadro completo
  if (!d.completo && estado){ const antes = new Map(estado.habitantes.map(g => [g.id, g])); d.habitantes = d.habitantes.map(([id, oficio, bits, andar, x, y]) => Object.assign({nome:'…', idade:0, nivel:1, titulo:null, chefes:0, vida:1, vidaMaxima:1, arma:0, armadura:0, fome:0, acao:''}, antes.get(id), {id, oficio, crianca:!!(bits & 1), expedicao:!!(bits & 2), andar, x, y})); }
  if (d.extras) Object.assign(d, d.extras); // campos dos módulos (Quadro/Quadro.Assunto.cs) viram estado.<nome>
  estado = d;
  if (!celulas && mapas.has(andar)){ celulas = mapas.get(andar).celulas; mapaNovo = true; mapaRemendos = null; }
  if ((recentrar || !(centro.x >= 0 && centro.x <= d.largura && centro.y >= 0 && centro.y <= d.altura)) && d.chegada){ centro = {x:d.chegada[0]+.5, y:d.chegada[1]+.5}; recentrar = false; }
  atualizar(); sujo = true;
}
function conectar(){
  // aba escondida não conta como plateia: o mundo só anda com a tela à vista
  clearTimeout(religar);
  if (document.hidden || ws && ws.readyState <= 1) return;
  ws = new WebSocket((location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws');
  ws.binaryType = 'arraybuffer';
  ws.onopen = () => {
    // numa conexão nova o servidor não sabe o que este navegador guarda: só o mapa do andar atual vale, e só se for da mesma época e versão
    for (const n of [...mapas.keys()]) if (n !== andar) mapas.delete(n);
    const m = mapas.get(andar);
    enviar({andar, binario: typeof DecompressionStream === 'function', ...(m ? {epoca: m.epoca, versao: m.versao} : {})});
  };
  // as mensagens são tratadas em ordem, mesmo as que precisam descomprimir o mapa antes
  ws.onmessage = e => { fila = fila.then(() => tratar(e.data)).catch(err => console.error(err)); };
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
