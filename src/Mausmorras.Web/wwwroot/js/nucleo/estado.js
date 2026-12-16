const FONTE = getComputedStyle(document.body).fontFamily;
// as cores do estilo (css/estilo.css, :root) que o canvas também usa: uma fonte só
const COR = Object.fromEntries(['borda', 'texto', 'apoio', 'destaque', 'verde', 'urg', 'medio', 'bom'].map(nome => [nome, getComputedStyle(document.documentElement).getPropertyValue('--' + nome).trim()]));
const limitar = (v, min, max) => Math.max(min, Math.min(max, v));
// barra de blocos: cheios de total
const blocos = (cheios, total) => '█'.repeat(cheios) + '░'.repeat(total - cheios);
const $ = id => document.getElementById(id);
// cria um elemento com texto e classe (as caixas do painel e do HUD montam tudo com isto)
const el = (tipo, texto = '', classe = '') => Object.assign(document.createElement(tipo), {textContent: texto, className: classe});
const tela = $('tela'), ctx = tela.getContext('2d');
const minicx = $('minicx'), mini = $('mini'), ctxMini = mini.getContext('2d');
const terreno = document.createElement('canvas');
let mostrarMini = true, mapaNovo = true;
let pinos = []; // marcas do jogador no mini-mapa (menu do botão direito): {andar, x, y}
// o que a pessoa deixou aberto, lembrado por este navegador
let hud = {mais:false, painel:innerWidth > 760, mini:true, miniCanto:'td', miniTam:1, ferramentas:false, cronica:true, herois:false, cidades:true, chefes:true, gente:false};
try { Object.assign(hud, JSON.parse(localStorage.getItem('mausmorras-hud'))); } catch {}
// no celular o mini-mapa começa desligado, até a pessoa ligar
if (innerWidth <= 760 && !hud.miniEscolhido) hud.mini = false;
mostrarMini = hud.mini;
function lembrar(){ try { localStorage.setItem('mausmorras-hud', JSON.stringify(hud)); } catch {} }
let celulas = null, sujo = true;
const atlas = new Map();
const grupo = new Set();
let mapaRemendos = null;
let estado = null, andar = 0, seguido = null, ws = null, modo = 'selecionar', cursor = null, recentrar = true;
let zoom = innerWidth <= 760 ? 15 : 10, centro = {x:120, y:80};

