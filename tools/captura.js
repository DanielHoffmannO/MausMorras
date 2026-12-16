// Controla um Chrome sem tela pelo protocolo DevTools: abre a página, ESPERA o jogo chegar e tira a foto.
// uso (dentro do container node): node captura.js <url> <saida.png> <largura> <altura> [js-antes-da-foto]
const [url, saida, largura, altura, antes] = process.argv.slice(2);
const porta = process.env.PORTA_CHROME || 9333;
const dormir = ms => new Promise(r => setTimeout(r, ms));

async function main() {
  let alvo;
  for (let i = 0; i < 40 && !alvo; i++) {
    try { alvo = await (await fetch(`http://127.0.0.1:${porta}/json/new?about:blank`, { method: 'PUT' })).json(); }
    catch { await dormir(500); }
  }
  if (!alvo) throw new Error('Chrome não respondeu');
  const ws = new WebSocket(alvo.webSocketDebuggerUrl);
  await new Promise((ok, erro) => { ws.onopen = ok; ws.onerror = erro; });
  let id = 0; const espera = new Map();
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id && espera.has(m.id)) { espera.get(m.id)(m); espera.delete(m.id); } };
  const cdp = (metodo, params = {}) => new Promise(r => { const n = ++id; espera.set(n, r); ws.send(JSON.stringify({ id: n, method: metodo, params })); });
  const avaliar = async expr => (await cdp('Runtime.evaluate', { expression: expr, returnByValue: true, awaitPromise: true })).result?.result?.value;

  const L = +largura, A = +altura, celular = L < 760;
  await cdp('Emulation.setDeviceMetricsOverride', { width: L, height: A, deviceScaleFactor: celular ? 2 : 1, mobile: celular });
  if (celular) await cdp('Emulation.setTouchEmulationEnabled', { enabled: true });
  await cdp('Page.navigate', { url });

  // o jogo só aparece depois do primeiro quadro pela rede: espera o texto de "gente" na barra
  let pronto = false;
  for (let i = 0; i < 60 && !pronto; i++) { await dormir(500); pronto = await avaliar(`/gente \\d+/.test(document.getElementById('hud-numeros')?.textContent || '')`); }
  if (!pronto) console.error('aviso: o jogo não chegou a carregar (o servidor está de pé?)');
  await dormir(1500);
  if (antes) { await avaliar(antes); await dormir(1200); }
  const foto = await cdp('Page.captureScreenshot', { format: 'png' });
  require('fs').writeFileSync(saida, Buffer.from(foto.result.data, 'base64'));
  console.log(saida, pronto ? 'ok' : 'SEM DADOS');
  process.exit(0);
}
main().catch(e => { console.error(e.message); process.exit(1); });
