let ultimoCeu = 0, raio = 0;
function chover(t){
  requestAnimationFrame(chover);
  if (t - ultimoCeu < 50) return; // uns 20 quadros por segundo bastam
  const dt = Math.min(.15, (t - ultimoCeu) / 1000); ultimoCeu = t;
  const r = ceu.getBoundingClientRect(), dpr = devicePixelRatio || 1;
  if (ceu.width !== Math.round(r.width*dpr) || ceu.height !== Math.round(r.height*dpr)){ ceu.width = Math.round(r.width*dpr); ceu.height = Math.round(r.height*dpr); }
  pincel.clearRect(0, 0, ceu.width, ceu.height);
  const clima = estado && andar === 0 ? estado.clima : 0;
  if (!clima) return;
  if (clima === 3 && Math.random() < .004) raio = 1;
  if (raio > 0){ pincel.fillStyle = `rgba(255,255,255,${raio*.35})`; pincel.fillRect(0, 0, ceu.width, ceu.height); raio -= .25; }
  pincel.fillStyle = pincel.strokeStyle = clima === 2 ? 'rgba(235,240,255,.8)' : 'rgba(150,190,255,.55)';
  pincel.lineWidth = dpr;
  for (const g of gotas){
    g.y += g.v * dt * (clima === 2 ? .35 : clima === 3 ? 1.6 : 1.1);
    g.x += dt * (clima === 2 ? .02 : .12);
    if (g.y > 1){ g.y = 0; g.x = Math.random(); }
    if (g.x > 1) g.x = 0;
    const x = g.x*ceu.width, y = g.y*ceu.height;
    if (clima === 2) pincel.fillRect(x, y, 2*dpr, 2*dpr);
    else { pincel.beginPath(); pincel.moveTo(x, y); pincel.lineTo(x - 3*dpr, y + 9*dpr); pincel.stroke(); }
  }
  if (clima === 3){ pincel.fillStyle = 'rgba(10,15,30,.18)'; pincel.fillRect(0, 0, ceu.width, ceu.height); }
}
