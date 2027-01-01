// Sonido de cabina: adentro pleno, afuera bajo y apagado, como saliendo por las puertas cerradas.
window.Cabina = function () {
  const c = new AudioContext(), n = {};
  n.hp = c.createBiquadFilter(); n.hp.type = 'highpass'; n.hp.frequency.value = 55;
  n.caja = c.createBiquadFilter(); n.caja.type = 'peaking'; n.caja.frequency.value = 170; n.caja.Q.value = .8;
  n.lp = c.createBiquadFilter(); n.lp.type = 'lowpass'; n.lp.Q.value = .5;
  n.lp2 = c.createBiquadFilter(); n.lp2.type = 'lowpass'; n.lp2.Q.value = .5;
  n.amb = c.createGain(); n.vol = c.createGain();
  n.medidor = c.createAnalyser(); n.medidor.fftSize = 256;
  n.hp.connect(n.caja).connect(n.lp).connect(n.lp2).connect(n.amb).connect(n.vol).connect(c.destination);
  n.amb.connect(n.medidor);
  const ir = (p, v) => p.setTargetAtTime(v, c.currentTime, .12);
  return {
    ctx: c, entrada: n.hp, medidor: n.medidor,
    poner(vol, dentro, fuera) {
      if (c.state === 'suspended') c.resume();
      const sin = dentro === null; // sin cabina: el sonido tal cual
      ir(n.hp.frequency, sin ? 10 : 55); ir(n.lp.frequency, sin ? 20000 : dentro ? 15000 : 750); ir(n.lp2.frequency, sin ? 20000 : dentro ? 15000 : 1100);
      ir(n.caja.gain, sin ? 0 : dentro ? 3 : 5); ir(n.amb.gain, sin || dentro ? .85 : fuera); ir(n.vol.gain, vol * vol);
    }
  };
};
