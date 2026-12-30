/** Tiny synthesised soundscape for Rewynd Web — zero audio files, zero network requests. */
export class GameAudio {
  private ctx: AudioContext | null = null;
  private master: GainNode | null = null;
  private padTimer: number | null = null;
  private padStep = 0;
  private muted = false;

  setMuted(value: boolean) {
    this.muted = value;
    if (this.master && this.ctx) {
      this.master.gain.setTargetAtTime(value ? 0 : 0.5, this.ctx.currentTime, 0.05);
    }
  }

  private ensure(): AudioContext | null {
    if (typeof window === 'undefined') return null;
    if (!this.ctx) {
      const Ctor = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
      if (!Ctor) return null;
      this.ctx = new Ctor();
      this.master = this.ctx.createGain();
      this.master.gain.value = this.muted ? 0 : 0.5;
      this.master.connect(this.ctx.destination);
    }
    if (this.ctx.state === 'suspended') void this.ctx.resume();
    return this.ctx;
  }

  resume() {
    this.ensure();
  }

  startAmbient() {
    const ctx = this.ensure();
    if (!ctx || this.padTimer !== null) return;
    const chords = [
      [110, 164.81, 220, 329.63],
      [98, 146.83, 196, 293.66],
      [130.81, 196, 261.63, 392],
      [123.47, 185, 246.94, 369.99],
    ];
    const playChord = () => {
      if (!ctx || !this.master || this.muted) return;
      const chord = chords[this.padStep % chords.length];
      this.padStep += 1;
      const now = ctx.currentTime;
      chord.forEach((freq, i) => {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        const filter = ctx.createBiquadFilter();
        osc.type = i === 0 ? 'sine' : 'triangle';
        osc.frequency.value = freq;
        filter.type = 'lowpass';
        filter.frequency.value = 620;
        gain.gain.setValueAtTime(0, now);
        gain.gain.linearRampToValueAtTime(0.045 / (i + 1), now + 1.8);
        gain.gain.linearRampToValueAtTime(0, now + 6.8);
        osc.connect(filter).connect(gain).connect(this.master!);
        osc.start(now);
        osc.stop(now + 7);
      });
    };
    playChord();
    this.padTimer = window.setInterval(playChord, 6200);
  }

  stopAmbient() {
    if (this.padTimer !== null) {
      window.clearInterval(this.padTimer);
      this.padTimer = null;
    }
  }

  private tone(freq: number, duration: number, type: OscillatorType, volume: number, slideTo?: number) {
    const ctx = this.ensure();
    if (!ctx || !this.master) return;
    const now = ctx.currentTime;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, now);
    if (slideTo) osc.frequency.exponentialRampToValueAtTime(Math.max(20, slideTo), now + duration);
    gain.gain.setValueAtTime(volume, now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    osc.connect(gain).connect(this.master);
    osc.start(now);
    osc.stop(now + duration + 0.02);
  }

  private noise(duration: number, volume: number, cutoff = 1800) {
    const ctx = this.ensure();
    if (!ctx || !this.master) return;
    const length = Math.floor(ctx.sampleRate * duration);
    const buffer = ctx.createBuffer(1, length, ctx.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < length; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / length);
    const src = ctx.createBufferSource();
    src.buffer = buffer;
    const filter = ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.value = cutoff;
    const gain = ctx.createGain();
    gain.gain.value = volume;
    src.connect(filter).connect(gain).connect(this.master);
    src.start();
  }

  shoot(kind: 'ar' | 'shotgun' | 'sniper') {
    if (kind === 'ar') {
      this.tone(190, 0.07, 'square', 0.11, 70);
      this.noise(0.07, 0.11, 2600);
    } else if (kind === 'shotgun') {
      this.tone(120, 0.18, 'sawtooth', 0.16, 40);
      this.noise(0.2, 0.2, 1500);
    } else {
      this.tone(260, 0.28, 'sawtooth', 0.16, 44);
      this.noise(0.3, 0.22, 900);
    }
  }

  hit(headshot = false) {
    this.tone(headshot ? 1320 : 880, 0.06, 'sine', 0.1, headshot ? 1760 : 660);
  }

  hurt() {
    this.tone(160, 0.18, 'sawtooth', 0.1, 70);
    this.noise(0.14, 0.08, 700);
  }

  pickup() {
    this.tone(660, 0.08, 'sine', 0.09, 990);
    window.setTimeout(() => this.tone(990, 0.1, 'sine', 0.07, 1320), 55);
  }

  chest() {
    [523, 659, 784, 1047].forEach((f, i) => {
      window.setTimeout(() => this.tone(f, 0.16, 'triangle', 0.1), i * 70);
    });
  }

  build() {
    this.tone(180, 0.07, 'triangle', 0.12, 120);
    this.noise(0.06, 0.08, 1200);
  }

  click() {
    this.tone(900, 0.03, 'sine', 0.045);
  }

  storm() {
    this.tone(70, 0.5, 'sine', 0.08, 55);
  }

  victory() {
    [523, 659, 784, 1047, 1319].forEach((f, i) => {
      window.setTimeout(() => this.tone(f, 0.4, 'triangle', 0.12), i * 120);
    });
  }

  eliminated() {
    [392, 330, 262, 196].forEach((f, i) => {
      window.setTimeout(() => this.tone(f, 0.32, 'sine', 0.11), i * 140);
    });
  }
}
