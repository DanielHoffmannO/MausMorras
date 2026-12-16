// mapa menor que a janela fica no meio, em vez de colado num canto
function centrarSePequeno(r){
  if (!estado) return;
  if (r.width/zoom >= estado.largura) centro.x = estado.largura/2;
  if (r.height/(zoom*PROPORCAO) >= estado.altura) centro.y = estado.altura/2;
  // maior que a janela: o centro não passa das bordas, pra não aparecer faixa preta
  const mx = r.width/zoom/2, my = r.height/(zoom*PROPORCAO)/2;
  if (mx*2 < estado.largura) centro.x = Math.max(mx, Math.min(estado.largura - mx, centro.x));
  if (my*2 < estado.altura) centro.y = Math.max(my, Math.min(estado.altura - my, centro.y));
}
function celulaSob(clientX, clientY){
  const r = tela.getBoundingClientRect();
  centrarSePequeno(r);
  return {x: Math.floor(centro.x + (clientX-r.left-r.width/2)/zoom), y: Math.floor(centro.y + (clientY-r.top-r.height/2)/(zoom*PROPORCAO))};
}
// monstro = [x, y, espécie, lado, vida %]; o corpo é um quadrado a partir do canto (x, y)
const noCorpo = (m, x, y) => x >= m[0] && x < m[0] + (m[3] || 1) && y >= m[1] && y < m[1] + (m[3] || 1);
function descreverCursor(){
  if (!cursor || !estado || !celulas || cursor.x < 0 || cursor.y < 0 || cursor.x >= estado.largura || cursor.y >= estado.altura) return '';
  const v = celulas[cursor.y*estado.largura + cursor.x];
  let t = cursor.x+','+cursor.y+' · '+(v === 255 ? 'inexplorado' : v === 1 && andar === 0 ? 'Ruína' : NOMES_DE_CELULA[v] || '?');
  const dep = andar === 0 && (estado.depositos || []).find(d => d.x === cursor.x && d.y === cursor.y);
  if (dep) t += dep.estado === 2 ? ' · jazida achada (' + dep.nome + '): ainda fechada, ' + dep.restam + ' de minério' : ' · ' + dep.nome + ': restam ' + dep.restam + ' de ' + dep.inicial + ' (' + Math.round(100*dep.restam/dep.inicial) + '%)';
  const g = estado.habitantes.find(g => g.andar === andar && g.x === cursor.x && g.y === cursor.y);
  if (g) t += ' · ' + g.nome + ' (' + g.acao + ')';
  const m = estado.monstros.find(m => noCorpo(m, cursor.x, cursor.y));
  if (m) t += ' · ' + MONSTROS[m[2]][2] + (m[3] > 1 ? ' ('+m[3]+'x'+m[3]+', vida '+m[4]+'%)' : '');
  const pr = (estado.presas || []).find(m => m[0] === cursor.x && m[1] === cursor.y);
  if (pr) t += ' · ' + PRESAS[pr[2]][2] + (pr[2] >= 2 ? ' (perigo)' : ' (caça)');
  return t;
}
// cada símbolo é desenhado uma vez por tamanho/cor e depois só copiado: dá conta da tela inteira
function simbolo(ch, cor, w, h, fundo){
  const chave = ch + cor + fundo + w + 'x' + h;
  let s = atlas.get(chave);
  if (!s){
    if (atlas.size > 1500) atlas.clear();
    s = document.createElement('canvas'); s.width = w; s.height = h;
    const c = s.getContext('2d');
    if (fundo){ c.fillStyle = fundo; c.fillRect(0, 0, w, h); }
    if (ch === '☠'){ // ossos desenhados à mão (a letra vira emoji em alguns aparelhos): dois ossos cruzados e um crânio pequeno
      const u = Math.min(w, h*.7), cx = w/2, cy = h/2, e = u*.34;
      c.strokeStyle = cor; c.fillStyle = cor; c.lineCap = 'round'; c.lineWidth = Math.max(1.5, u*.11);
      c.beginPath(); c.moveTo(cx-e, cy-e*.4); c.lineTo(cx+e, cy+e*1.5); c.moveTo(cx+e, cy-e*.4); c.lineTo(cx-e, cy+e*1.5); c.stroke();
      [[-e,-.4],[e,-.4],[-e,1.5],[e,1.5]].forEach(([dx,dy]) => { c.beginPath(); c.arc(cx+dx, cy+dy*e, Math.max(1, u*.07), 0, 7); c.fill(); });
      c.beginPath(); c.arc(cx, cy-e*.7, u*.22, 0, 7); c.fill();
      c.fillStyle = fundo || FUNDO; c.fillRect(cx-u*.1, cy-e*.75, Math.max(1, u*.07), Math.max(1, u*.07)); c.fillRect(cx+u*.04, cy-e*.75, Math.max(1, u*.07), Math.max(1, u*.07));
      atlas.set(chave, s); return s;
    }
    c.fillStyle = cor; c.font = Math.round(Math.min(h*.95, w*1.65)) + 'px ' + FONTE;
    c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(ch, w/2, h/2);
    atlas.set(chave, s);
  }
  return s;
}
// cores dos marcadores (no mapa e no mini-mapa)
const COR_PINO = '#5ae0d0', COR_CARAVANA = '#ffd23f', COR_MISSAO = '#ff7ad9';
// a cor de uma célula no mini-mapa (nas cavernas o chão comum é mais escuro)
const corNoMini = v => andar > 0 && v === 2 ? '#4a463c' : MINI[v] || CELULAS[v][1];
// sorteio fixo por posição, pra o terreno variar sem piscar
const semente = (x, y) => ((x*73856093) ^ (y*19349663)) >>> 7;
// cidade em cima de bioma: casas, muralha, torres e ruas ganham o tom do bioma (só no desenho; o jogo não muda)
const BIOMA_DA_CELULA = {60:0, 61:0, 63:1, 64:1, 65:1, 66:2, 67:2, 68:3, 69:3, 70:4, 71:4, 72:4, 73:5, 74:5, 75:5};
const TOM_DO_BIOMA = ['#c9a45a', '#4f8a3e', '#9a64c4', '#a9c4d8', '#86409f', '#eadfb2'];
const CHAO_DO_BIOMA = ['#3a2f18', '#16301c', '#241636', '#2c3a48', '#22102c', '#3a3a42'];
const mistura = (() => {
  const guarda = new Map();
  return (a, b, t) => {
    const k = a + b + t;
    let r = guarda.get(k);
    if (!r){
      const n = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
      const [x, y] = [n(a), n(b)];
      r = '#' + x.map((v, i) => Math.round(v + (y[i] - v)*t).toString(16).padStart(2, '0')).join('');
      guarda.set(k, r);
    }
    return r;
  };
})();
// o bioma de cada cidade sai do chão em volta da cidade (anel logo fora da clareira); refeito de tempos em tempos
const biomaDaCidade = {};
function biomaDe(c){
  const agora = Date.now(), b = biomaDaCidade[c.nome];
  if (b && agora - b.quando < 5000 && b.mapa === celulas) return b.id;
  const votos = [0, 0, 0, 0, 0, 0]; let n = 0;
  for (let a = 0; a < 40; a++){
    const ang = a/40*2*Math.PI;
    for (const k of [0.8, 1, 1.15]){
      const x = Math.round(c.x + Math.cos(ang)*40*k), y = Math.round(c.y + Math.sin(ang)*29*k);
      if (x < 0 || y < 0 || x >= estado.largura || y >= estado.altura) continue;
      n++;
      const id = BIOMA_DA_CELULA[celulas[y*estado.largura + x]];
      if (id !== undefined) votos[id]++;
    }
  }
  let melhor = -1;
  for (let i = 0; i < 6; i++) if (votos[i] >= n*0.45 && (melhor < 0 || votos[i] > votos[melhor])) melhor = i;
  biomaDaCidade[c.nome] = {quando: agora, mapa: celulas, id: melhor};
  return melhor;
}
const PARTES_DA_CIDADE = new Set([2, 5, 12, 22, 23, 39]);
function tingirDaCidade(v, x, y, cor, fundo){
  const c = (estado.cidades || []).find(c => { const dx = (x - c.x)/38, dy = (y - c.y)/27; return dx*dx + dy*dy < 1; });
  if (!c) return null;
  const b = biomaDe(c);
  if (b < 0) return null;
  const tom = TOM_DO_BIOMA[b], chao = CHAO_DO_BIOMA[b];
  if (v === 5) return [mistura(cor, tom, 0.3), mistura(fundo, chao, 0.6)]; // a clareira de grama dentro da zona da cidade, suave
  if (v === 2 || v === 39) return [mistura(cor, tom, 0.35), mistura(fundo, chao, 0.7)];
  return [mistura(cor, tom, v === 12 ? 0.5 : 0.4), mistura(fundo, chao, 0.75)];
}
function aparencia(v, x, y, onda){
  let [ch, cor] = CELULAS[v], fundo = FUNDO;
  if (andar === 0){
    fundo = FUNDOS[v] || FUNDO;
    const clima = CLIMAS[estado.estacao]?.[v];
    if (clima) [cor, fundo] = clima;
    const s = semente(x, y);
    if (v === 1){ // ruína: pedras de muro caídas, com falhas, sobre o chão do bioma
      ch = ['▙', '▛', '▟', '▜', '▚', '▞', '█', '▄'][s % 8]; cor = ['#b3a785', '#9d9277', '#c2b690'][(s >> 3) % 3]; fundo = '#2d2819';
    }
    else if (v === 5) ch = [',', "'", '.', ',', ' ', ' '][s % 6];
    else if (v === 13) ch = s % 3 ? '♣' : '♠';
    else if (v === 41){
      if (estado.estacao === 'Inverno') ch = '.';
      else if (estado.estacao !== 'Outono') cor = ['#e58fb8',COR.destaque,'#c9e3ff'][s % 3];
    }
  } else if (v !== 0 && v !== 1) fundo = FUNDOS_DE_CAVERNA[estado.andares[andar].nome[0]] || FUNDO;
  if (v >= 52 && v <= 54){ // gruta gelada: gelo brilha, neve cobre, geleira é parede de cristal
    const s = semente(x, y);
    if (v === 52 && andar === 0){ fundo = '#3c6c8c'; cor = '#e6f7ff'; ch = ['·', ' ', '═', ' ', '·', '─'][s % 6]; } // lago congelado na tundra: claro, bem diferente da neve e do fundo
    else if (v === 52){ fundo = '#12263a'; ch = s % 7 === 0 ? '∙' : s % 5 === 0 ? '·' : ' '; }
    else if (v === 53){ fundo = '#1e3144'; ch = s % 3 ? ' ' : '.'; }
    else { fundo = '#1d3f58'; ch = s % 4 ? '▓' : '▒'; }
  }
  if (v >= 55 && v <= 57){ // vulcão: lava pulsa, basalto é parede escura, cinzas cobrem o chão
    const s = semente(x, y);
    if (v === 55){ fundo = (s + onda) % 3 ? '#8a2a0c' : '#b83c10'; ch = (s + onda) % 4 ? '≈' : '~'; cor = (s + onda) % 5 ? '#ff7a2a' : '#ffd23f'; }
    else if (v === 56){ fundo = '#2a2224'; ch = s % 4 ? '▓' : '▒'; }
    else { fundo = '#241a18'; ch = s % 5 === 0 ? '·' : s % 7 === 0 ? ',' : ' '; }
  }
  if (v === 58){ // fogo: chamas que cintilam, cada célula no seu ritmo
    const q = semente(x, y) + Math.floor(Date.now()/160);
    fundo = ['#7a2a08','#a63a0c','#c9520f','#8a300a'][q % 4];
    ch = ['▲','▴','^','♠'][(q >> 2) % 4];
    cor = ['#ffd23f','#ff9a2a','#ff6a1a','#ffe27a'][(q * 7) % 4];
  } else if (v === 59 && andar === 0){ fundo = '#1c1816'; ch = semente(x, y) % 3 ? '▒' : '∙'; cor = '#4a413b'; }
  if (andar === 0 && v >= 60 && v <= 65){ // deserto (duna, cacto, oásis) e selva (mata densa, cipós, lama)
    const s = semente(x, y);
    if (v === 60) ch = ['.', '·', ' ', '.', ':', ' '][s % 6];
    else if (v === 62) ch = (s + onda) % 4 ? '≈' : '~';
    else if (v === 63) ch = s % 3 ? '♣' : '♠';
    else if (v === 64) ch = ['§', 'ʃ', '§', '~'][s % 4];
    else if (v === 65) ch = (s + onda) % 5 ? '~' : '·';
  }
  if (andar === 0 && v >= 66 && v <= 69){ // campo de cogumelos e tundra
    const s = semente(x, y);
    if (v === 66) ch = (s + onda) % 9 === 0 ? '∙' : s % 4 ? '·' : ',';
    else if (v === 67) cor = (s + onda) % 6 ? '#6fe3d4' : '#b6fff4';
    else if (v === 68) ch = ['·', ' ', '.', ' ', '·', ' '][s % 6];
    else if (v === 69) ch = s % 3 ? '♣' : '♠';
  }
  if (andar === 0 && v >= 70 && v <= 75){ // terras corrompidas (70 a 72) e terras sagradas (73 a 75)
    const s = semente(x, y);
    if (v === 70) ch = (s + onda) % 11 === 0 ? '∙' : s % 3 ? '·' : ',';
    else if (v === 71) ch = s % 2 ? 'Ƭ' : 'Ϟ';
    else if (v === 72) ch = s % 2 ? '‡' : '†';
    else if (v === 73) ch = (s + onda) % 13 === 0 ? '·' : ' ';
    else if (v === 74) cor = (s + onda) % 5 ? '#aef0ff' : '#ffffff';
    else ch = (s + onda) % 4 ? '*' : '✦', cor = ['#ffe6a0', '#ffc8f0', '#c8f0ff'][s % 3];
  }
  if (andar === 0 && v === 11){ // pedra solta: tamanhos e tons variados, para não virar uma grade de "o"
    const s = semente(x, y);
    ch = ['o', '○', '∘', '●', 'o', '◦'][s % 6]; cor = ['#8c8478', '#79736a', '#9a9284'][(s >> 3) % 3];
  }
  if (andar === 0 && v >= 47 && v <= 49){ // brejo, juncos e mangue (50 e 51 são píer e barco)
    const s = semente(x, y);
    if (v === 47) ch = (s + onda) % 5 ? '≈' : '·';
    else if (v === 48) ch = (s + onda) % 3 ? '|' : '¦';
    else if (s % 4 === 0) ch = 'φ';
  }
  if (v === 6){
    if (andar > 0) fundo = '#10253f';
    ch = (semente(x, y) + onda) % 4 ? '~' : '≈';
  }
  if (andar === 0 && estado.noite && (v === 68 || v === 69 || v === 52 || v === 60)){ cor = mistura(cor, '#ffffff', .3); fundo = mistura(fundo, '#ffffff', .1); } // a noite escurece depois: aqui sobe um pouco o claro
  if (andar === 0 && PARTES_DA_CIDADE.has(v) && celulas){
    const t = tingirDaCidade(v, x, y, cor, fundo);
    if (t) [cor, fundo] = t;
  }
  return [ch, cor, fundo];
}
// o halo de uma luz: um gradiente radial na cor dada ('r,g,b'), desenhado uma vez
const halo = rgb => {
  const c = document.createElement('canvas'); c.width = c.height = 64;
  const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32);
  r.addColorStop(0, `rgba(${rgb},.34)`); r.addColorStop(1, `rgba(${rgb},0)`);
  g.fillStyle = r; g.fillRect(0, 0, 64, 64);
  return c;
};
const brilho = halo('255,170,70'), brilhoCogumelo = halo('90,240,220');
function desenharMini(vista){
  const visivel = mostrarMini && !!estado && !!celulas;
  minicx.style.display = visivel ? '' : 'none';
  if (!visivel) return;
  const L = estado.largura, A = estado.altura;
  if (mapaRemendos && !mapaNovo && terreno.width === L && terreno.height === A){
    const t = terreno.getContext('2d'), r = mapaRemendos; mapaRemendos = null;
    for (let i = 0; i < r.length; i += 2){ const v = r[i+1], x = r[i] % L, y = (r[i] / L) | 0; if (v === 255 || v === 0) t.clearRect(x, y, 1, 1); else { t.fillStyle = corNoMini(v); t.fillRect(x, y, 1, 1); } }
  }
  mapaRemendos = null;
  if (mapaNovo || terreno.width !== L || terreno.height !== A){
    mapaNovo = false;
    terreno.width = L; terreno.height = A;
    const c = terreno.getContext('2d'), imagem = c.createImageData(L, A), pixels = new Uint32Array(imagem.data.buffer), cores = new Map();
    for (let i = 0; i < L*A; i++){
      const v = celulas[i];
      if (v === 255 || v === 0) continue;
      let cor = cores.get(v);
      if (cor === undefined){
        const hex = corNoMini(v);
        const [r, g, b] = [1, 3, 5].map(j => parseInt(hex.slice(j, j+2), 16));
        cores.set(v, cor = (255 << 24 | b << 16 | g << 8 | r) >>> 0); // RGBA em memória, little-endian
      }
      pixels[i] = cor;
    }
    c.putImageData(imagem, 0, 0);
  }
  const alto = Math.round(A*PROPORCAO);
  if (mini.width !== L || mini.height !== alto){ mini.width = L; mini.height = alto; }
  ctxMini.imageSmoothingEnabled = false;
  ctxMini.fillStyle = FUNDO; ctxMini.fillRect(0, 0, L, alto);
  ctxMini.drawImage(terreno, 0, 0, L, alto);
  const ponto = (x, y, cor, t) => { ctxMini.fillStyle = cor; ctxMini.fillRect(x - t/2, y*PROPORCAO - t/2, t, t); };
  estado.monstros.forEach(([x,y,e,l]) => { l = l || 1; ponto(x + (l-1)/2, y + (l-1)/2, '#ff4d4d', Math.max(e === 4 || (e >= 7 && e < 17) ? 9 : e === 17 ? 5 : 3, l*3)); });
  estado.habitantes.forEach(g => { if (g.andar === andar) ponto(g.x, g.y, g.id === seguido ? COR.destaque : '#fff', g.id === seguido ? 9 : 3); });
  if (andar === 0){
    estado.cidades.forEach(c => ponto(c.x, c.y, COR.destaque, 12));
    estado.caravanas.forEach(([x,y]) => ponto(x, y, COR_CARAVANA, 7));
    if (estado.missao) ponto(estado.missao.x, estado.missao.y, COR_MISSAO, 10);
  }
  pinos.forEach(p => { if (p.andar === andar){ ctxMini.strokeStyle = COR_PINO; ctxMini.lineWidth = 2; ctxMini.strokeRect(p.x - 4, p.y*PROPORCAO - 4, 8, 8); ponto(p.x, p.y, COR_PINO, 3); } });
  ctxMini.strokeStyle = COR.destaque; ctxMini.lineWidth = 2;
  ctxMini.strokeRect(centro.x - vista.largura/2, (centro.y - vista.altura/2)*PROPORCAO, vista.largura, vista.altura*PROPORCAO);
}
function desenhar(){
  requestAnimationFrame(desenhar);
  const r = tela.getBoundingClientRect(), dpr = devicePixelRatio || 1;
  const largura = Math.round(r.width*dpr), altura = Math.round(r.height*dpr);
  if (tela.width !== largura || tela.height !== altura){ tela.width = largura; tela.height = altura; sujo = true; }
  if (!sujo) return;
  sujo = false;
  ctx.fillStyle = FUNDO; ctx.fillRect(0, 0, largura, altura);
  if (!estado || !celulas) return desenharMini();
  const escuro = estado.noite && andar === 0;
  // grade em pixels inteiros, como num terminal
  const w = Math.max(2, Math.round(zoom*dpr)), h = Math.round(w*PROPORCAO);
  centrarSePequeno({width:largura/dpr, height:altura/dpr});
  const ox = Math.round(largura/2 - centro.x*w), oy = Math.round(altura/2 - centro.y*h);
  const x0 = Math.max(0, Math.floor(-ox/w)), x1 = Math.min(estado.largura, Math.ceil((largura-ox)/w));
  const y0 = Math.max(0, Math.floor(-oy/h)), y1 = Math.min(estado.altura, Math.ceil((altura-oy)/h));
  const onda = Math.floor(Date.now()/900), luzes = [];
  for (let y = y0; y < y1; y++)
    for (let x = x0; x < x1; x++){
      const v = celulas[y*estado.largura + x];
      if (!CELULAS[v]) continue;
      const [ch, cor, fundo] = aparencia(v, x, y, onda);
      ctx.drawImage(simbolo(ch, cor, w, h, fundo), ox+x*w, oy+y*h);
      // à noite as casas também acendem, uma ou outra janela
      if (LUZES.has(v) || escuro && v === 12 && semente(x, y) % 9 === 0) luzes.push([x, y, v]);
    }
  // minas finitas: a célula escurece e uma barrinha mostra quanto resta; jazida achada e ainda fechada ganha um losango
  if (andar === 0 && estado.depositos) estado.depositos.forEach(d => {
    if (d.x < x0 || d.x >= x1 || d.y < y0 || d.y >= y1) return;
    const px = ox + d.x*w, py = oy + d.y*h;
    if (d.estado === 2){ ctx.drawImage(simbolo('◇', '#e0b25a', w, h), px, py); return; }
    const f = limitar(d.restam / d.inicial, 0, 1);
    ctx.fillStyle = 'rgba(12,10,8,' + (0.65*(1 - f)).toFixed(2) + ')'; ctx.fillRect(px, py, w, h);
    if (w >= 6){
      const bh = Math.max(2, Math.round(h*.18));
      ctx.fillStyle = '#1b1712'; ctx.fillRect(px + 1, py + h - bh, w - 2, bh);
      ctx.fillStyle = f > .5 ? '#e0b25a' : f > .2 ? '#d9822b' : '#c0392b'; ctx.fillRect(px + 1, py + h - bh, Math.max(1, Math.round((w - 2)*f)), bh);
    }
  });
  // a noite escurece só o terreno: gente, monstros e luzes continuam legíveis por cima
  if (escuro){ ctx.fillStyle = 'rgba(10,20,70,0.34)'; ctx.fillRect(0, 0, largura, altura); }
  const entidade = (x, y, ch, cor, inverso, fixo) => {
    // quem está em cima mantém o fundo do terreno, pra não abrir buracos pretos no mapa
    const v = celulas[y*estado.largura + x];
    ctx.fillStyle = fixo || (inverso ? cor : CELULAS[v] ? aparencia(v, x, y, onda)[2] : FUNDO); ctx.fillRect(ox+x*w, oy+y*h, w, h);
    ctx.drawImage(simbolo(ch, inverso ? FUNDO : cor, w, h), ox+x*w, oy+y*h);
  };
  if (andar === 0){
    // os moradores das vizinhas são só cenário: passeiam em volta da praça de cada uma
    const passo = Math.floor(Date.now()/1200);
    estado.cidades.forEach(c => {
      for (let i = 0; i < Math.min(18, c.gente/6); i++){
        const s = semente(c.x + i*31, c.y + Math.floor((passo + i)/4)*17);
        const x = c.x + (s % 21) - 10 + (passo + i) % 3 - 1, y = c.y + ((s >> 6) % 11) - 5;
        const v = celulas[y*estado.largura + x];
        if (v === 2 || v === 5 || v === 39) entidade(x, y, '@', COR.apoio);
      }
    });
    estado.caravanas.forEach(([x,y]) => entidade(x, y, 'Ç', COR_CARAVANA, true));
    if (estado.missao) entidade(estado.missao.x, estado.missao.y, '!', COR_MISSAO, true);
  }
  (estado.presas || []).forEach(([x,y,e]) => entidade(x, y, PRESAS[e][0], PRESAS[e][1], false, PRESAS[e][3]));
  estado.monstros.forEach(([x,y,e,l,vida]) => {
    if (!l || l < 2) return entidade(x, y, MONSTROS[e][0], MONSTROS[e][1], e === 4 || e === 17);
    if (x + l < x0 || x > x1 || y + l < y0 || y > y1) return;
    // monstro grande: um bloco só, com o símbolo ampliado e a barra de vida em cima
    const cor = MONSTROS[e][1], bx = ox+x*w, by = oy+y*h, bw = l*w, bh = l*h;
    ctx.fillStyle = '#120c0e'; ctx.fillRect(bx, by, bw, bh);
    ctx.fillStyle = cor + '38'; ctx.fillRect(bx, by, bw, bh);
    ctx.drawImage(simbolo(MONSTROS[e][0], cor, bw, bh), bx, by);
    ctx.strokeStyle = cor; ctx.lineWidth = 2*dpr; ctx.strokeRect(bx + dpr, by + dpr, bw - 2*dpr, bh - 2*dpr);
    const pct = limitar(vida ?? 100, 0, 100), bar = Math.max(3*dpr, h*.22);
    ctx.fillStyle = '#2a1214'; ctx.fillRect(bx, by - bar - 2*dpr, bw, bar);
    ctx.fillStyle = pct > 60 ? '#6fc96b' : pct > 30 ? '#e6c84a' : '#ff4d4d'; ctx.fillRect(bx, by - bar - 2*dpr, bw*pct/100, bar);
  });
  const gente = estado.habitantes.filter(g => g.andar === andar);
  gente.forEach(g => g.crianca ? entidade(g.x, g.y, 'c', '#e0c88a') : entidade(g.x, g.y, '@', OFICIOS[g.oficio][1], g.expedicao));
  gente.forEach(g => {
    if (g.id === seguido || grupo.has(g.id)) entidade(g.x, g.y, g.crianca ? 'c' : '@', COR.destaque, true);
    if (zoom >= 16 || g.id === seguido){
      ctx.font = 12*dpr + 'px ' + FONTE; ctx.textAlign = 'center';
      ctx.fillStyle = COR.texto; ctx.fillText(g.nome, ox+(g.x+.5)*w, oy+g.y*h-3*dpr);
    }
  });
  if (cursor && (LOTES[modo] && andar === 0 || modo === 'ordenar')){
    const [lw, lh] = LOTES[modo] || [1, 1];
    ctx.strokeStyle = COR.destaque; ctx.lineWidth = 2*dpr;
    ctx.strokeRect(ox+cursor.x*w, oy+cursor.y*h, lw*w, lh*h);
  }
  if (escuro || andar > 0){
    ctx.globalCompositeOperation = 'lighter';
    luzes.forEach(([x,y,v]) => (v === 67 || v === 74 ? ctx.drawImage(brilhoCogumelo, ox+(x-2)*w, oy+(y+.5)*h - 2.5*w, 5*w, 5*w) : ctx.drawImage(brilho, ox+(x-3)*w, oy+(y+.5)*h - 3.5*w, 7*w, 7*w)));
    ctx.globalCompositeOperation = 'source-over';
  }
  // clarões e setas da luta: cada efeito aparece uma vez, por meio segundo
  if (estado.efeitos && estado.efeitos.length){
    const agora = Date.now();
    estado.efeitos.forEach(([id, ex, ey, tipo, dx, dy]) => {
      if (!efeitosVistos.has(id)) efeitosVistos.set(id, agora);
      const idade = agora - efeitosVistos.get(id);
      if (idade > 600) return;
      const [cor, ch] = EFEITOS[tipo] || EFEITOS[0];
      ctx.globalAlpha = 1 - idade/600;
      ctx.fillStyle = cor;
      if (tipo === 2 || tipo === 3) ctx.fillRect(ox+ex*w, oy+ey*h, w, h);
      else { ctx.globalAlpha = (1 - idade/600)*.45; ctx.fillRect(ox+ex*w, oy+ey*h, w, h); ctx.globalAlpha = 1 - idade/600; }
      ctx.font = 'bold ' + Math.round(h*0.9) + 'px ' + FONTE; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
      ctx.fillStyle = tipo === 2 || tipo === 3 ? '#fff' : cor;
      const seta = dx > 0 ? '→' : dx < 0 ? '←' : dy > 0 ? '↓' : dy < 0 ? '↑' : ch;
      const txt = tipo === 0 || tipo === 1 || tipo === 5 ? seta : ch;
      ctx.lineWidth = Math.max(2, h*.14); ctx.strokeStyle = '#000'; ctx.strokeText(txt, ox+(ex+.5)*w, oy+(ey+.5)*h);
      ctx.fillText(txt, ox+(ex+.5)*w, oy+(ey+.5)*h);
      ctx.globalAlpha = 1; ctx.textBaseline = 'alphabetic';
      sujo = true; // enquanto o efeito dura a tela redesenha
    });
    if (efeitosVistos.size > 300) for (const [id, t] of efeitosVistos) if (agora - t > 2000) efeitosVistos.delete(id);
  }
  // um quadro pisca no lugar da notícia que se clicou
  if (marca && marca.andar === andar && Date.now() < marca.ate && Math.floor(Date.now()/300) % 2 === 0){
    ctx.strokeStyle = COR.destaque; ctx.lineWidth = 3*dpr;
    ctx.strokeRect(ox+(marca.x-2)*w, oy+(marca.y-1)*h, 5*w, 3*h);
  }
  // marcas do mini-mapa (losango ciano) e pontos de guarda (bandeirinha com o número de guardas)
  pinos.forEach(p => { if (p.andar === andar){ ctx.strokeStyle = COR_PINO; ctx.lineWidth = 2*dpr; ctx.strokeRect(ox+p.x*w + w*.1, oy+p.y*h + h*.1, w*.8, h*.8); } });
  (estado.postos || []).forEach(([px, py, n]) => {
    if (px < x0 || px >= x1 || py < y0 || py >= y1) return;
    ctx.strokeStyle = COR_PINO; ctx.lineWidth = dpr; ctx.setLineDash([3*dpr, 3*dpr]);
    ctx.strokeRect(ox+px*w - w, oy+py*h - h, 3*w, 3*h); ctx.setLineDash([]);
    ctx.fillStyle = COR_PINO; ctx.font = Math.max(8, 10*dpr) + 'px ' + FONTE; ctx.textAlign = 'center';
    ctx.fillText('⚑' + n, ox+(px+.5)*w, oy+py*h - h*1.2);
  });
  if (andar === 0){
    ctx.font = 12*dpr + 'px ' + FONTE; ctx.textAlign = 'center';
    [...estado.lugares, ...estado.cidades].forEach(l => {
      const x = ox+(l.x+.5)*w, y = oy+l.y*h - 5*dpr, meia = ctx.measureText(l.nome).width/2 + 4*dpr;
      ctx.fillStyle = 'rgba(13,14,18,.85)'; ctx.fillRect(x - meia, y - 12*dpr, 2*meia, 16*dpr);
      ctx.fillStyle = COR.destaque; ctx.fillText(l.nome, x, y);
    });
  }
  desenharMini({largura: largura/w, altura: altura/h});
}
