// HUD de cima: objetivo, números com tendência, selos de alerta, legenda em abas, poderes de teste.
// Tudo é montado aqui (index.html só carrega o arquivo). Roda depois de painel.js e controles.js e embrulha atualizar().
(function(){
  const el = (tipo, classe, texto) => Object.assign(document.createElement(tipo), {className: classe || '', textContent: texto || ''});
  const esc = t => String(t).replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
  const agora = () => Date.now();
  const abrirPainel = () => { if (!hud.painel){ hud.painel = true; lembrar(); arrumar(); } };
  const abrirCaixa = id => { const c = $(id); if (c){ c.open = true; c.scrollIntoView?.({block:'nearest'}); } };

  // ---- migração do que o navegador lembrava: a crônica agora começa recolhida
  if (!hud.v2){
    hud.v2 = 1; hud.cronica = false; lembrar();
    if ($('cx-cronica')) $('cx-cronica').open = false;
  }
  hud.dispensados = hud.dispensados || {};

  // ---- esqueleto: faixa de objetivo + selos (logo abaixo da barra) e aviso de primeiro uso
  const faixa = el('div', ''); faixa.id = 'faixa';
  const selos = el('div', ''); selos.id = 'selos';
  const objetivo = el('div', ''); objetivo.id = 'objetivo';
  faixa.append(selos, objetivo);
  $('detalhes').before(faixa);
  const dicaUso = el('div', ''); dicaUso.id = 'dica-uso';
  dicaUso.innerHTML = '<b>Dica</b> o <b>botão direito</b> no mapa dá ordens (no celular, toque longo). <button id="x-dica" title="entendi">✕</button>';
  $('palco').append(dicaUso);
  const sumirDica = () => { if (!hud.dicaOrdem){ hud.dicaOrdem = true; lembrar(); } dicaUso.hidden = true; };
  dicaUso.hidden = !!hud.dicaOrdem;
  $('x-dica').onclick = sumirDica;
  tela.addEventListener('contextmenu', sumirDica, true);

  // os números antigos (#numeros, mexido por vários arquivos a cada quadro) ficam escondidos; este é o do HUD novo
  const meusNumeros = el('div', ''); meusNumeros.id = 'hud-numeros';
  $('numeros').after(meusNumeros);
  const avisoDeRede = /^(conectando|desconectado|pausado)/;
  meusNumeros.textContent = $('numeros').textContent;
  new MutationObserver(() => { const t = $('numeros').textContent; if (avisoDeRede.test(t)){ meusNumeros.dataset.html = ''; meusNumeros.textContent = t; } })
    .observe($('numeros'), {childList:true, characterData:true, subtree:true});

  // ---- tendência dos recursos: compara com 3 dias atrás no resumo diário (estado.historia: dia, gente, comida, madeira, tesouro...)
  let hist = [];
  const tendencia = (coluna, atual, boaSeSobe = true) => {
    if (hist.length < 4) return '';
    const antes = hist[hist.length - 4][coluna];
    const dif = atual - antes;
    if (Math.abs(dif) < Math.max(3, antes * .03)) return '';
    const sobe = dif > 0, bom = sobe === boaSeSobe;
    return `<i class="${bom ? 'bom' : 'mau'}" title="${sobe ? 'subiu' : 'caiu'} ${Math.abs(dif)} nos últimos 3 dias">${sobe ? '▲' : '▼'}</i>`;
  };

  // ---- o ânimo da vila, pequeno
  const rosto = n => n >= 75 ? ['😄', '#6fd16f'] : n >= 60 ? ['🙂', '#a8d26a'] : n >= 40 ? ['😐', '#d9c85a'] : n >= 25 ? ['🙁', '#e0944a'] : ['😠', '#ff6b6b'];
  const minas = d => (d.depositos || []).filter(m => m.estado === 0 && m.inicial > 0).map(m => ({...m, pct: Math.round(100 * m.restam / m.inicial)})).sort((a, b) => a.pct - b.pct);
  const faminta = d => d.habitantes.filter(h => !h.crianca && h.fome >= 80);

  // ---- números do alto
  function numeros(d){
    const item = (nome, valor, seta, aviso) => `<span class="n${aviso ? ' aviso' : ''}">${nome} <b>${valor}</b>${seta || ''}${aviso ? ' ⚠' : ''}</span>`;
    const poucaComida = d.comida < Math.max(30, d.vivos * 3);
    const partes = [
      item('gente', d.vivos, tendencia(1, d.vivos)),
      item('comida', d.comida, tendencia(2, d.comida), poucaComida),
      item('madeira', d.madeira, tendencia(3, d.madeira)),
      item('tesouro', d.tesouro, tendencia(4, d.tesouro)),
      `<span class="n">dia <b>${d.dia}</b> ${ESTACOES[d.estacao]}${d.noite ? ' ☾' : ' ☼'}${d.clima ? ' · ' + ['', 'chuva', 'neve', 'tempestade'][d.clima] : ''}</span>`];
    // pesquisa em andamento
    if (d.pesquisaAtual >= 0 && d.pesquisas && d.pesquisas[d.pesquisaAtual])
      partes.push(`<span class="chip pesq" data-acao="pesquisa" title="pesquisa em andamento: abrir">🔬 ${esc(d.pesquisas[d.pesquisaAtual].nome)} · ${d.pesquisaRestam} ${d.pesquisaRestam === 1 ? 'dia' : 'dias'}</span>`);
    // minas
    const ms = minas(d);
    if (ms.length){
      const baixa = ms[0].pct;
      partes.push(`<span class="chip mina ${baixa <= 15 ? 'urg' : baixa <= 30 ? 'medio' : ''}" data-acao="mina" title="${esc(ms[0].nome)}: restam ${ms[0].restam} de ${ms[0].inicial}. Clique para ver no mapa">⛏ ${ms.length} ${ms.length === 1 ? 'mina' : 'minas'} · mais baixa ${baixa}%</span>`);
    }
    if (d.evento) partes.push(`<span class="chip evento" title="evento do mundo">☄ ${esc(d.evento.nome)} (${restaDoEvento(d.evento)})</span>`);
    if (d.expedicaoTotal) partes.push(`<span class="chip evento" data-acao="chefes">⚔ expedição ${d.expedicaoTotal}</span>`);
    if (d.moral){
      const [r, cor] = rosto(d.moral.vila);
      partes.push(`<span class="n animo" title="ânimo médio da vila (detalhes em Habitantes)${d.moral.ordem ? ' · ordem imposta' : ''}" style="color:${cor}"><span class="mini-barra"><i style="width:${Math.max(0, Math.min(100, d.moral.vila))}%;background:${cor}"></i></span> ${r} ${d.moral.vila}${d.moral.raiva ? ' ‼' : ''}</span>`);
    }
    return partes.join(' · ');
  }

  // ---- objetivo: um por vez, do mais urgente ao mais calmo; ✕ esconde por um tempo
  const PAUSA = 10 * 60 * 1000;
  function objetivos(d){
    const l = [];
    const ms = minas(d);
    if (d.invasores > 0) l.push({id:'invasao', texto: d.invasores > 5 ? `Proteja a vila da invasão: ${d.invasores} invasores` : `Proteja a vila: ${d.invasores} ${d.invasores === 1 ? 'invasor' : 'invasores'} à solta`, acao:'invasor', urg:2});
    else if (d.evento && d.evento.tipo === 0 && d.noite) l.push({id:'lua', texto:'Proteja a vila da invasão desta noite', urg:2});
    if (d.decisao) l.push({id:'decisao', texto:'Há uma decisão esperando: ' + d.decisao.titulo, acao:'decisao', urg:1});
    if (d.comida < Math.max(30, d.vivos * 3)) l.push({id:'comida', texto: d.comida <= 0 ? 'Acabou a comida: ponha gente na lavoura' : 'A comida está baixa: plante mais lavouras ou ponha o foco em Colheita', acao:'ferramentas', urg:1});
    if (ms.length && ms[0].pct <= 25) l.push({id:'mina', texto: `A ${ms[0].nome} está acabando (${ms[0].pct}%): ${(d.depositos || []).some(m => m.estado === 2) ? 'abra a nova jazida' : 'procure uma nova jazida'}`, acao:'mina', urg:1});
    if (!(d.hud && d.hud.biblioteca) && d.casas >= 60 && d.tesouro >= 800) l.push({id:'biblioteca', texto:'Construa uma biblioteca: ela guarda os livros dos feitos da vila', acao:'ferramentas', urg:0});
    if (d.pesquisaAtual < 0 && d.pesquisas && d.pesquisas.some((p, i) => !p.pronta && d.tesouro >= p.tesouro && d.madeira >= p.madeira && !(d.pesquisasfalta && d.pesquisasfalta[i]))) l.push({id:'pesquisa', texto:'Há tesouro para uma pesquisa: escolha uma em Festas e pesquisa', acao:'pesquisa', urg:0});
    if (d.chefesVivos.length && !d.expedicaoTotal && d.tesouro >= 300 && d.guerreiras >= 10) l.push({id:'chefe', texto:'Um chefe ronda: mande as guerreiras enfrentá-lo (painel Chefes)', acao:'chefes', urg:0});
    l.push({id:'calmo', texto:'Tudo calmo: construa, pesquise ou explore uma masmorra', acao:null, urg:0});
    return l;
  }
  const dispensar = id => { hud.dispensados[id] = agora() + PAUSA; lembrar(); };
  let chaveObj = '';
  function pintarObjetivo(d){
    const o = objetivos(d).find(o => !(hud.dispensados[o.id] > agora()));
    const chave = o ? o.id + o.texto : '';
    if (chave === chaveObj) return;
    chaveObj = chave;
    objetivo.hidden = !o;
    if (!o) return;
    objetivo.className = 'urg' + o.urg;
    const t = el('span', 'texto', o.texto); t.dataset.acao = o.acao || '';
    const x = el('button', '', '✕'); x.title = 'esconder por 10 minutos'; x.onclick = () => { dispensar(o.id); chaveObj = ''; if (estado) pintarObjetivo(estado); };
    objetivo.replaceChildren(el('b', '', 'OBJETIVO'), t, x);
  }

  // ---- selos: alertas grandes, com cor por urgência e clique que leva a algum lugar
  const vistoCronica = new Set();
  let chaveSelos = '';
  function pintarSelos(d){
    const l = [];
    if (d.invasores > 0) l.push({acao:'invasor', cls: d.invasores > 5 ? 'urg pisca' : 'medio', texto:`‼ ${d.invasores} ${d.invasores === 1 ? 'invasor' : 'invasores'}${andar ? ' na vila' : ''}`, dica:'levar a câmera até um invasor'});
    const f = faminta(d).length;
    if (f) l.push({acao:'fome', cls: f >= 10 ? 'urg' : 'medio', texto:`${f} com muita fome`, dica:'abrir a lista de habitantes na primeira pessoa faminta'});
    if (d.decisao) l.push({acao:'decisao', cls:'destaque pisca', texto:'? ' + d.decisao.titulo + ' · ' + Math.round(d.decisao.resta) + '%', dica:'abrir o cartão da decisão'});
    const u = noticiaUrgente(d);
    if (u) l.push({acao:'noticia', cls:'urg', texto: (t => t.length > 54 ? t.slice(0, 52) + '…' : t)(u.texto.replace(/^\[dia \d+\] (!! )?/, '!! ')), dica:'notícia urgente: ir até lá', noticia:u});
    const chave = JSON.stringify(l.map(s => [s.acao, s.cls, s.texto]));
    if (chave === chaveSelos) return;
    chaveSelos = chave;
    selos.replaceChildren(...l.map(s => { const b = el('span', 'selo ' + s.cls, s.texto); b.dataset.acao = s.acao; b.title = s.dica; b.noticia = s.noticia; return b; }));
  }
  // a notícia mais recente com "!!" (invasão, chefe, perigo) ainda não vista e do dia de hoje
  function noticiaUrgente(d){
    return (d.cronica || []).find(c => /^\[dia (\d+)\] !!.*(invas|chefe|drag|wyvern|gigante|colosso|tit[ãa]|ataque|lua de sangue|cerco|goblins)/i.test(c.texto) && +/^\[dia (\d+)\]/.exec(c.texto)[1] >= d.dia - 1 && !vistoCronica.has(c.texto)) || null;
  }
  function badgeCronica(d){
    const caixa = $('cx-cronica');
    let b = $('n-cronica');
    if (!b){ b = el('span', 'badge'); b.id = 'n-cronica'; caixa.querySelector('summary').append(' ', b); }
    const textos = (d.cronica || []).map(c => c.texto);
    if (caixa.open) textos.forEach(t => vistoCronica.add(t));
    const novas = caixa.open ? 0 : textos.filter(t => !vistoCronica.has(t)).length;
    b.textContent = novas ? novas + (novas === 1 ? ' nova' : ' novas') : '';
    b.hidden = !novas;
  }
  // a primeira vez que se vê a crônica não conta tudo como novidade
  let primeiraVez = true;

  // ---- ações dos cliques (números, selos e objetivo)
  function acao(nome, alvo){
    const d = estado; if (!d) return;
    if (nome === 'invasor'){ seguido = null; if (andar !== 0) irPara(0, false); const p = d.hud && d.hud.invasor; if (p) centro = {x:p[0] + .5, y:p[1] + .5}; zoom = Math.max(zoom, 11); sujo = true; }
    else if (nome === 'fome'){ abrirPainel(); hud.gente = true; $('cx-gente').open = true; lembrar(); const h = faminta(d)[0]; if (h) seguir(h.id); }
    else if (nome === 'decisao'){ const c = $('decisao'); c.classList.toggle('recolhida'); c.classList.add('realce'); setTimeout(() => c.classList.remove('realce'), 1200); }
    else if (nome === 'pesquisa'){ abrirPainel(); abrirCaixa('cx-pesquisa'); }
    else if (nome === 'chefes'){ abrirPainel(); hud.chefes = true; abrirCaixa('cx-chefes'); }
    else if (nome === 'ferramentas'){ abrirPainel(); hud.ferramentas = true; abrirCaixa('cx-ferramentas'); }
    else if (nome === 'mina'){ const m = minas(d)[0]; if (m) visitar({andar:0, x:m.x, y:m.y}); }
    else if (nome === 'noticia' && alvo && alvo.noticia){ vistoCronica.add(alvo.noticia.texto); chaveSelos = ''; if (alvo.noticia.onde) visitar(alvo.noticia.onde); pintarSelos(d); }
  }
  for (const caixa of [meusNumeros, selos, objetivo]) caixa.onpointerdown = e => { const a = e.target.closest('[data-acao]'); if (a && a.dataset.acao) acao(a.dataset.acao, a); };
  // o cartão da decisão ganha um botão de recolher
  const dMin = el('button', '', '–'); dMin.id = 'd-min'; dMin.title = 'recolher/abrir o cartão (o selo no topo continua)';
  dMin.onclick = () => $('decisao').classList.toggle('recolhida');
  $('decisao').prepend(dMin);
  let decisaoVista = null;

  // ---- Habitantes: livros, prestígio e ânimo por extenso (saíram do alto)
  const resumo = el('div', ''); resumo.id = 'vila-resumo';
  $('cx-gente').querySelector('summary').after(resumo);
  function pintarResumo(d){
    const p = [];
    if (d.livros > 0) p.push('Livros ' + d.livros + (d.prestigio ? ' · prestígio ' + d.prestigio : ''));
    if (d.moral){ const [r, cor] = rosto(d.moral.vila), c = Math.round(d.moral.vila / 10); p.push(`<span style="color:${cor}">${r} ânimo ${'█'.repeat(c)}${'░'.repeat(10 - c)} ${d.moral.vila}${d.moral.raiva ? ' ‼ raiva' : ''}</span>`); }
    const html = p.map((t, i) => i === 0 && d.livros > 0 ? esc(t) : t).join('<br>');
    if (resumo.innerHTML !== html) resumo.innerHTML = html;
    resumo.hidden = !html;
  }

  // ---- abas de andar com nome útil
  { const base = atualizarAndares; atualizarAndares = function(d){
    base(d);
    const nome = l => ((d.masmorras || []).find(m => m.letra === l) || {}).nome;
    for (const b of $('andares').children){ const l = b.textContent.replace('▼', ''); if (b.textContent.startsWith('▼') && nome(l)) b.title = nome(l); else if (b.textContent === 'Vila') b.title = 'a vila e a mata'; }
    const atual = andar ? d.andares[andar].nome[0] : null;
    for (const b of $('subandares').children) if (atual && nome(atual)) b.title = nome(atual) + ' · ' + b.textContent;
  }; }

  // ---- poderes de teste: grupo recolhido no fim do painel
  const poderes = $('poderes'), velha = poderes.closest('details');
  const caixaPoderes = document.createElement('details');
  caixaPoderes.className = 'caixa'; caixaPoderes.id = 'cx-poderes';
  caixaPoderes.innerHTML = '<summary>Poderes (só para teste)</summary><p class="aviso-teste">Atalhos de teste: mexem no mundo de verdade. Não use numa vila que você quer manter. “Novo mundo” apaga tudo e pede confirmação duas vezes.</p>';
  caixaPoderes.append(poderes);
  if (velha && velha !== caixaPoderes) velha.remove();
  document.querySelector('aside').append(caixaPoderes);
  function consertarNovoMundo(){
    for (const b of poderes.children) if (b.textContent === 'Novo mundo' && !b.dataset.dupla){
      b.dataset.dupla = '1';
      b.onpointerdown = () => {
        if (!confirm('Apagar este mundo e começar outro?')) return;
        if (!confirm('Tem certeza? A vila, a história e os heróis serão perdidos e não dá para desfazer.')) return;
        seguido = null; recentrar = true; irPara(0); enviar({cmd:'novo'});
      };
    }
  }

  // ---- legenda em abas por tema
  const ABAS = ['Gente', 'Monstros', 'Construções', 'Biomas', 'Eventos', 'Teclas'];
  function abaDe(nome){
    const n = parseInt(nome, 10);
    if (isNaN(n)) return 'Biomas';
    if (n === 10) return 'Monstros';
    if (n === 11) return 'Gente';
    if (n >= 12 && n < 20) return 'Construções';
    if (n >= 20 && n < 70) return 'Biomas';
    if (n >= 70 && n < 85) return 'Eventos';
    if (n >= 85 && n < 90) return 'Monstros';
    return 'Teclas';
  }
  let abaLegenda = hud.legAba || 'Gente', legendaMontada = false;
  function montarLegenda(){
    const caixa = $('legenda');
    const trechos = [...caixa.querySelectorAll(':scope > .leg')];
    if (!trechos.length || caixa.querySelector('.leg-abas')) return;
    const porAba = Object.fromEntries(ABAS.map(a => [a, []]));
    for (const t of trechos) porAba[abaDe(t.dataset.arq)].push(t);
    const nav = el('div', 'leg-abas'), painel = el('div', 'leg-painel');
    const fechar = el('button', 'leg-fechar', '✕'); fechar.title = 'fechar a legenda (?)'; fechar.onclick = () => $('b-legenda').onclick();
    const andaresBloco = el('div', 'leg-andares'); andaresBloco.id = 'leg-andares';
    const botoesAba = ABAS.filter(a => porAba[a].length || a === 'Biomas').map(a => {
      const b = el('button', '', a); b.onclick = () => { abaLegenda = a; hud.legAba = a; lembrar(); mostrar(); };
      nav.append(b); return [a, b];
    });
    nav.append(fechar);
    function mostrar(){
      if (!botoesAba.some(([a]) => a === abaLegenda)) abaLegenda = botoesAba[0][0];
      for (const [a, b] of botoesAba) b.className = a === abaLegenda ? 'ativo' : '';
      painel.replaceChildren(...(abaLegenda === 'Biomas' ? [andaresBloco] : []), ...porAba[abaLegenda]);
    }
    caixa.replaceChildren(nav, painel);
    mostrar();
    legendaMontada = true;
  }
  new MutationObserver(montarLegenda).observe($('legenda'), {childList:true});
  // clicar dentro da legenda não fecha mais (tem o ✕ e a tecla ?)
  $('legenda').onclick = null;
  function legendaDosAndares(d){
    const b = $('leg-andares'); if (!b || !d.masmorras) return;
    const html = '<b style="color:#f2d675">Andares</b> <span style="color:#9a9488">(▼ na barra de cima; passe o mouse para ver o nome)</span><br>' + d.masmorras.map(m => '<span style="color:#e8e2d0">▼' + m.letra + '</span> ' + esc(m.nome)).join(' · ') + '<br>';
    if (b.innerHTML !== html) b.innerHTML = html;
  }
  montarLegenda();

  // ---- a volta do ciclo: embrulha atualizar()
  const base = atualizar;
  atualizar = function(){
    base();
    const d = estado; if (!d) return;
    if (d.historia && d.historia.length) hist = d.historia;
    const html = numeros(d);
    if (meusNumeros.dataset.html !== html){ meusNumeros.dataset.html = html; meusNumeros.innerHTML = html; }
    // título do mapa com o nome da masmorra
    if (andar){ const l = d.andares[andar].nome[0], m = (d.masmorras || []).find(m => m.letra === l); if (m) $('titulo').textContent = m.nome + ' · ' + d.andares[andar].nome; }
    // alertas que viraram selos saem da caixinha do canto
    for (const s of [...$('alertas').children]) if (/invasor|com muita fome/.test(s.textContent)) s.remove();
    if (primeiraVez && d.cronica){ primeiraVez = false; d.cronica.forEach(c => vistoCronica.add(c.texto)); }
    badgeCronica(d);
    pintarSelos(d);
    pintarObjetivo(d);
    pintarResumo(d);
    legendaDosAndares(d);
    consertarNovoMundo();
    if (d.decisao && decisaoVista !== d.decisao.id){ decisaoVista = d.decisao.id; $('decisao').classList.remove('recolhida'); }
    faixa.hidden = selos.children.length === 0 && objetivo.hidden;
  };
})();
