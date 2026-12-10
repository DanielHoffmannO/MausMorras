let ultimoCeu = 0, raio = 0;
function chover(t){
  requestAnimationFrame(chover);
  if (t - ultimoCeu < 50) return; // uns 20 quadros por segundo bastam
  const dt = Math.min(.15, (t - ultimoCeu) / 1000); ultimoCeu = t;
  const r = ceu.getBoundingClientRect(), dpr = devicePixelRatio || 1;
  if (ceu.width !== Math.round(r.width*dpr) || ceu.height !== Math.round(r.height*dpr)){ ceu.width = Math.round(r.width*dpr); ceu.height = Math.round(r.height*dpr); }
  pincel.clearRect(0, 0, ceu.width, ceu.height);
  const clima = estado && andar === 0 ? estado.clima : 0;
  if (estado && andar === 0 && estado.evento) climaDoEvento(estado.evento, dt, dpr);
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

// clima dos eventos: lua de sangue tinge a noite de vermelho, a chuva de lodo cai verde e o dia de vento leva folhas e riscos
function climaDoEvento(e, dt, dpr){
  const w = ceu.width, h = ceu.height;
  if (e.tipo === 0 && estado.noite){
    pincel.fillStyle = 'rgba(150,10,10,.30)'; pincel.fillRect(0, 0, w, h);
    const g = pincel.createRadialGradient(w/2, h/2, Math.min(w, h)*.25, w/2, h/2, Math.max(w, h)*.7);
    g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, 'rgba(60,0,0,.45)'); pincel.fillStyle = g; pincel.fillRect(0, 0, w, h);
  } else if (e.tipo === 1){
    pincel.fillStyle = 'rgba(90,60,0,.10)'; pincel.fillRect(0, 0, w, h);
  } else if (e.tipo === 2){
    pincel.fillStyle = 'rgba(60,110,20,.14)'; pincel.fillRect(0, 0, w, h);
    pincel.strokeStyle = 'rgba(140,230,80,.75)'; pincel.fillStyle = 'rgba(120,210,70,.8)'; pincel.lineWidth = 2*dpr;
    for (const g of gotas){
      g.y += g.v * dt * .9; if (g.y > 1){ g.y = 0; g.x = Math.random(); }
      const x = g.x*w, y = g.y*h;
      pincel.beginPath(); pincel.moveTo(x, y); pincel.lineTo(x - 1*dpr, y + 8*dpr); pincel.stroke();
      if (g.v > .85){ pincel.beginPath(); pincel.arc(x, y + 9*dpr, 2.5*dpr, 0, 6.3); pincel.fill(); }
    }
  } else if (e.tipo === 3){
    const t = performance.now() / 1000;
    pincel.strokeStyle = 'rgba(235,240,250,.35)'; pincel.lineWidth = dpr;
    for (let i = 0; i < gotas.length; i += 2){
      const g = gotas[i]; g.x += g.v * dt * 1.6; if (g.x > 1){ g.x = 0; g.y = Math.random(); }
      const x = g.x*w, y = g.y*h; pincel.beginPath(); pincel.moveTo(x, y); pincel.lineTo(x - 26*dpr, y + 3*dpr); pincel.stroke();
    }
    for (let i = 1; i < gotas.length; i += 4){
      const g = gotas[i]; g.x += g.v * dt * 1.1; g.y += Math.sin(t * 3 + i) * dt * .12 + dt * .03;
      if (g.x > 1){ g.x = 0; g.y = Math.random(); } if (g.y > 1) g.y = 0; if (g.y < 0) g.y = 1;
      pincel.fillStyle = i % 8 === 1 ? 'rgba(201,119,46,.9)' : 'rgba(120,170,70,.9)';
      pincel.save(); pincel.translate(g.x*w, g.y*h); pincel.rotate(t * 4 + i);
      pincel.beginPath(); pincel.ellipse(0, 0, 4*dpr, 2*dpr, 0, 0, 6.3); pincel.fill(); pincel.restore();
    }
  }
}
